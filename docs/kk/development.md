---
title: Әзірлеу
parent: Қазақша
nav_order: 13
lang: kk
description: Nelsar.Axia архитектурасы, құрастыру, тестілеу және тесттер тексеретін келісімдер.
---

# Әзірлеу

Кодтың қалай ұйымдастырылғаны, оны қалай құрастырып, тестілеу керектігі және өзгерістер сақтауы
тиіс келісімдер.
[CONTRIBUTING.md](https://github.com/Nelsar/Axia/blob/main/CONTRIBUTING.md) — pull request-терге
арналған қысқаша нұсқасы.

## Баптау

```bash
dotnet restore
npm --prefix frontend ci
cp Nelsar.Axia.Api/appsettings.json.example Nelsar.Axia.Api/appsettings.json
cp Nelsar.Axia.Api/appsettings.Development.json.example Nelsar.Axia.Api/appsettings.Development.json
docker compose -f deploy/dev/docker-compose.ldap.yml up -d --wait
```

Содан кейін [Орнату, 3-тәсіл](installation.md#path-3-from-source-against-the-local-test-directory) бөліміндегідей API-ді жергілікті каталог үшін баптап,
іске қосыңыз:

```bash
dotnet run --project Nelsar.Axia.Api --launch-profile http     # API :5063 портында, Swagger /swagger мекенжайында
npm --prefix frontend run dev                                   # консоль :5500 портында
```

`.claude/launch.json` файлы оны оқитын құралдар үшін консольдің әзірлеу серверін сипаттайды.

## Архитектура

```
Api ──► Application ──► Domain
 │           ▲
 └──► Infrastructure ──┘        (барлығы Contracts пайдаланады)
```

| Жоба | Құрамы | Тәуелді бола алады |
| --- | --- | --- |
| `Nelsar.Axia.Domain` | Нысандар (`RoleMapping`, `Provider`, …), мән-объектілер (`DistinguishedName`, `Email`, `EncryptedSecret`), рұқсаттар каталогы, таза сервистер (`UserPatternGenerator`) | ештеңеге |
| `Nelsar.Axia.Contracts` | DTO-лар, сұрау/жауап типтері, модуль интерфейстері (`IUsersModule`, …), қабаттар арасында өтетін ерекше жағдайлар | ештеңеге |
| `Nelsar.Axia.Application` | MediatR командалары мен сұранымдары түріндегі пайдалану сценарийлері, валидаторлар, конвейер мінез-құлықтары (pipeline behaviours), рұқсаттар мен рөлдерді анықтау, `PrivilegeGuard` | Domain, Contracts |
| `Nelsar.Axia.Infrastructure` | LDAP провайдерлері, `DefaultLdapProviderFactory`, EF Core `AppDbContext` және `AxiaDatabase`, AES-GCM шифрлауы, JWT шығару, жаппай тапсырмалар орындаушысы | Application, Domain, Contracts |
| `Nelsar.Axia.Migrations.PostgreSql`, `.Sqlite` | Әрбір дерекқордың миграциялары; [Дерекқор миграциялары](#дерекқор-миграциялары) бөлімін қараңыз | Infrastructure |
| `Nelsar.Axia.Api` | Контроллерлер, middleware (корреляция идентификаторы, провайдер тақырыбы, ерекше жағдайларды өңдегіш), CORS, сұрау жиілігін шектеу, Serilog баптауы, іске қосу | барлығына |

Бұл шекараларды `LayerBoundaryTests` тексереді.

### Сұраудың өту жолы

```
HTTP ─► CorrelationIdMiddleware ─► CORS ─► жиілік шектегіші ─► JWT auth ─► ProviderHeaderMiddleware
     ─► контроллер ([Authorize(Policy = permission)]) ─► модуль (IUsersModule …) ─► MediatR
     ─► LoggingBehaviour ─► AuditBehaviour ─► AuthorizationBehaviour ─► ValidationBehaviour
     ─► өңдегіш ─► PrivilegeGuard (тіркелгілерге/топтарға жазу кезінде) ─► ILdapService ─► провайдер ─► каталог
```

- **Авторизация** әдейі екі рет тексеріледі: контроллер саясаты арқылы және сұраудың
  `IRequirePermission.RequiredPermission` сипаты бойынша `AuthorizationBehaviour` арқылы. Негізгісі —
  екіншісі; ол HTTP арқылы келмейтін сұрауларды да (кезекке қойылған жаппай тапсырмаларды, оларды
  кезекке қойған пайдаланушы атынан орындалатын) қамтиды.
- **Аудит** авторизациядан тыс орналасқан, сондықтан бас тартылған әрекеттер де тіркеледі. Командалар
  аудитке `IAuditedCommand` арқылы қосылады; тест әрбір команданың мұны орындауын талап етеді.
- **Қателер** — `GlobalExceptionHandler` арқылы орталықтандырылған түрде түрлендірілетін домендік
  ерекше жағдайлар (`DomainValidationException` → 400, `DomainNotFoundException` → 404,
  `DomainConflictException` → 409, `PermissionDeniedException` → 403,
  `DirectoryUnavailableException` → 502, `FeatureNotImplementedException` → 501). Контроллерлер
  оларды ұстамайды.

### Каталогқа қолжетімділік

`ILdapService` (Application) → `ILdapProviderFactory` сұрау үшін провайдерді таңдайды (тақырып,
сеанс, кэш) → `StandardLdapProvider` (Novell) немесе `ActiveDirectoryProvider`
(System.DirectoryServices). Каталогқа тән барлық ерекшеліктер провайдерлерде орналасқан: сүзгілер,
экрандау, атрибут атаулары, құпиясөзді жазу режимі, беттеу.

### Фронтенд

React 19 + TypeScript (strict) + Vite. Логика хуктарда, белгілеу презентациялық компоненттерде,
байланыстыру контейнерлерде орналасқан. `src/api/dto.ts` ішіндегі DTO-лар `Nelsar.Axia.Contracts`
типтерін қолмен қайталайды. Толығырақ: [frontend/README.md](https://github.com/Nelsar/Axia/blob/main/frontend/README.md).

## Құрастыру және тестілеу

CI іске қосатын командалар:

```bash
dotnet build Nelsar.Axia.sln -warnaserror
dotnet test
npm --prefix frontend run build      # типтерді тексеру + production құрастыру
```

Құрастыру ешбір ескертусіз өтуі тиіс. Сондай-ақ CI Docker-дегі жылдам іске қосуды басынан аяғына
дейін, CodeQL тексерісін орындайды және белгілі жоғары қауіпті осалдықтары бар тәуелділіктер
табылса, сәтсіз аяқталады.

Тесттер (xUnit, ~780) модульдік тесттерден бөлек мыналарды қамтиды:

| Бағыт | Мысалдар |
| --- | --- |
| Архитектура | `LayerBoundaryTests` |
| Әрбір пайдалану сценарийін авторизациялау | `PermissionAuthorizationTests`, `UseCaseAuthorizationTests`, `BulkPermissionTests`, `PrivilegeGuardTests` |
| Каталогтарды оқшаулау | `MultiDomainIntegrationTests`, `SelectableProvidersTests`, `DefaultLdapProviderFactoryTests` |
| Қауіпсіздік параметрлері | `DeploymentHardeningTests`, `CorsPolicyTests`, `ReverseProxyOptionsTests`, `DirectoryTlsTests`, `JwtSettingsTests` |
| Журналдарға не түсетіні | `LogMaskingTests`, `ObservabilityTests`, `SecretAndFilterTests` |
| HTTP мінез-құлқы | `*ControllerIntegrationTests` (`ApiTestFactory` арқылы, ортасы `Testing`) |
| Аудармалар | `ResourceMessageTests` |
| Дерекқорлар: провайдер баптауы, әрқайсысының миграциялары, олардың арасында көшу | `DatabaseTests` (SQLite), `PostgreSqlTests` (нақты сервер; `AXIA_TEST_POSTGRES` оны көрсетпесе өткізіп жіберіледі, CI оны көрсетеді) |
| Active Directory нақты серверге қарсы: AD-ның өз ережелерімен құрылған тіркелгілер мен топтар, кіру, құпиясөз саясаты, `adminCount`-сыз қорғау | `SambaAdTests` (`deploy/dev/samba` ішіндегі Samba DC; `AXIA_TEST_SAMBA` оны көрсетпесе өткізіп жіберіледі, CI оны көрсетеді), `ProtectedSecurityIdentifiersTests` |

PostgreSQL тесттерін жергілікті түрде `deploy/dev` ішіндегі серверге немесе тіркелгі дерекқор
жасай алатын кез келген басқа серверге қарсы іске қосу үшін:

```bash
AXIA_TEST_POSTGRES="Host=localhost;Username=nelsar_axia;Password=nelsar-axia-dev;Database=nelsar_axia" dotnet test --filter PostgreSqlTests
```

Ал Samba тесттерін `deploy/dev` ішіндегі домен контроллеріне қарсы ([Жергілікті тестілік каталог](local-directory.md#samba-ad)
бөлімін қараңыз) алдымен `::1` мекенжайына ажыратылуы мүмкін `localhost` орнына `127.0.0.1` арқылы
іске қосу үшін:

```bash
AXIA_TEST_SAMBA=127.0.0.1:1636 AXIA_TEST_SAMBA_CA=samba-ca.crt dotnet test --filter SambaAdTests
```

Интеграциялық тесттер бар болса, `Nelsar.Axia.Api/appsettings.json` файлын оқиды. Бір тест
`Ldap:Server` параметрінің орнатылмағанын күтеді; [Ақаулықтарды жою → Тесттер](troubleshooting.md#tests)
бөлімін қараңыз.

Нақты каталогқа қарсы тесттер жоқ; LDAP провайдер шекарасында имитацияланады. Қолмен және
зерттеушілік тестілеу үшін [жергілікті тестілік каталог](local-directory.md) қолданылады.

### Windows орнатқышы

`deploy/windows` [Windows орнатқышы](installation-windows.md) бөлімінде сипатталған MSI бумасын
`dotnet build` жүктейтін [WiX 5](https://docs.firegiant.com/wix/) көмегімен құрастырады. Тек Windows
жүйесінде жұмыс істейді және `Nelsar.Axia.sln` құрамына кірмейді. Репозиторий түбірінен `x64` немесе
`arm64` үшін:

```powershell
cd frontend; $env:VITE_API_SAME_ORIGIN = "true"; npm ci; npm run build; cd ..
dotnet publish Nelsar.Axia.Api -c Release -r win-x64 --self-contained -p:AxiaConsoleDist=../frontend/dist -o artifacts/publish/win-x64
dotnet build deploy/windows/Nelsar.Axia.Installer.wixproj -c Release -p:Platform=x64 -p:AxiaPublishDir=artifacts/publish/win-x64 -o artifacts/msi
```

Нәтижесі — нұсқасы `Directory.Build.props` файлынан алынатын `artifacts/msi/Nelsar.Axia-<version>-x64.msi`.
Егер платформа, жарияланған файлдар немесе ондағы консоль болмаса, құрастыру тоқтайды.

Буманың машинада не істейтінін `deploy/windows/test-install.ps1` тексереді, оны API-ге немесе
орнатқышқа тиетін әрбір pull request кезінде *Installers* жұмыс процесі іске қосады: параметрлермен
орнату, `NT SERVICE\NelsarAxia` ретінде іске қосылған қызмет, консоль мен API-дің жауап беруі,
параметрлер файлының басқа барлығынан жабық болуы, кілттерді сақтай отырып жаңарту, деректерді
сақтай отырып жою. Ол қызметті нақты орнатады, сондықтан оны өзіңіз тек тастауға болатын машинада
ғана іске қосыңыз.

Параметрлер файлын API-дің өзі жазады — бума реттелетін әрекет (custom action) ретінде орындайтын
`Nelsar.Axia.Api init-settings <path> [Section:Key=value]…` командасы — сондықтан оның не жазатыны
WiX-те емес, `SettingsFileTests` ішінде модульдік тесттермен тексеріледі.

## Дерекқор миграциялары

Модель — `AppDbContext` және `Persistence/Configurations` астындағы конфигурациялар — ортақ және
қай дерекқорда жұмыс істеп тұрғанын білмейді. Миграциялар әр дерекқор үшін бөлек, өйткені миграция —
бір қозғалтқышқа арналған SQL: `Nelsar.Axia.Migrations.PostgreSql/Migrations` және
`Nelsar.Axia.Migrations.Sqlite/Migrations`. `AxiaDatabase` `Database:Provider` көрсеткен жиынтықты
таңдайды, ал API оны іске қосылғанда қолданады.

Модельге енгізілген өзгеріс **әрқайсысында** бірдей атаумен миграцияны талап етеді. Әрбір жоба өз
дерекқорын білетін `DesignTimeContextFactory` бар жеке іске қосу жобасы болып табылады, сондықтан
ештеңені іске қосу қажет емес:

```bash
dotnet tool install -g dotnet-ef        # бір рет
dotnet ef migrations add <Name> --project Nelsar.Axia.Migrations.PostgreSql --startup-project Nelsar.Axia.Migrations.PostgreSql
dotnet ef migrations add <Name> --project Nelsar.Axia.Migrations.Sqlite --startup-project Nelsar.Axia.Migrations.Sqlite
```

Жиынтықтардың бірі модельден артта қалғанда `EachDatabasesMigrations_DescribeTheModel` сәтсіз
аяқталады. Генерацияланған кодты оқып шығыңыз: қозғалтқыштар ерекшеленетін жерде екеуі де
ерекшеленеді. SQL түрінде жазылған деректер миграциялары әрқайсысы үшін бөлек жазылуы тиіс.

Бар дерекқорлардың мінез-құлқын өзгертетін миграция (`RevokeAccidentalDefaultGrants` және
`AddProviderSecurity` сияқты) README файлында жаңарту туралы ескертуді қажет етеді.

### Басқа дерекқор

`DatabaseProvider` дерекқорлар тізімін қамтиды. Жаңасын қосу үшін: Infrastructure жобасына оның
EF Core провайдер бумасын, enum-ға мән және `AxiaDatabase.UseAxiaDatabase` ішіне сәйкес тармақты,
басқа екеуі сияқты өзінің `DesignTimeContextFactory` бар API сілтеме жасайтын және `Dockerfile`
ішінде көшірілетін `Nelsar.Axia.Migrations.<Name>` жобасын, сондай-ақ бастапқы миграцияны қосыңыз.
Бір қозғалтқышқа қажет, бірақ екіншісінде болмауы тиіс кез келген нәрсе `AppDbContext.OnModelCreating`
ішінде, SQLite аудит уақыт белгісі мен PostgreSQL UTC түрлендіруі сияқты `Database.Is…()` артына
орналастырылады. `copy-database` командасы бар орналастыруды соған көшіреді.

## Жаңа элементтер қосу

### Соңғы нүкте (endpoint)

1. Шекарадан өтетін болса, `Contracts` ішіндегі сұрау/жауап типі.
2. `Application/Features/<Area>` ішінде `internal` команда немесе сұраным, `IRequirePermission`
   интерфейсін (және өзгеріс үшін `IAuditedCommand`) іске асыратын, FluentValidation валидаторымен
   бірге.
3. `Application/Modules` ішінде модуль әдісі және `[Authorize(Policy = Permissions.X)]` атрибуты
   бар контроллер әрекеті.
4. Авторизация тесттері (жүйеден шыққан кезде бас тарту, рұқсатсыз бас тарту, бас тарту хабарында
   рұқсат атауын атамау) және мінез-құлық тесттері.
5. Барлық тілдердегі `.resx` ресурстарында пайдаланушыға көрінетін мәтін.
6. `frontend/src/api/dto.ts` ішіндегі DTO және `frontend/src/api/index.ts` ішіндегі әдіс.
7. Осы құжаттама: [api.md](api.md) және [features.md](features.md).

### Рұқсат

Оны `Domain/Authorization/Permissions.cs` файлына (және `All` тізіміне) қосыңыз,
`DbInitializer.DefaultGrants` ішінде әдепкі берілетін құқықтарды анықтаңыз және бар дерекқорлар
жаңа әдепкі құқықтарды автоматты түрде алмайтынын есте сақтаңыз: ол үшін миграция немесе жаңарту
туралы ескерту қажет. [access-control.md](access-control.md) файлын жаңартыңыз.

### Параметр

`SectionName` сипаты бар опциялар класы, кілт пен түзету жолын көрсететін валидация
(`IValidateOptions`, `ValidateOnStart`), `.example` файлы және [configuration.md](configuration.md).

### Тіл

Бір `frontend/src/lib/i18n/messages.<code>.ts` файлы (ағылшын тіліне қатысты типтелген, сондықтан
жетіспейтін кілт `tsc` қатесіне әкеледі) және үш `.resx` файлы (`ApplicationMessages`,
`ApiMessages`, `DomainMessages`).

## Келісімдер

Тесттер тексеретін келісімдер
[CONTRIBUTING.md](https://github.com/Nelsar/Axia/blob/main/CONTRIBUTING.md#conventions-worth-knowing-before-you-write)
файлында келтірілген. Қалғандары қысқаша:

- Кодта пайдаланушыға көрінетін мәтін болмауы тиіс; аударылған мәтінді салыстыратын логика болмауы
  тиіс.
- Түсініктемелер мен коммит хабарламалары ағылшын тілінде жазылады; коммит хабарламалары не үшін
  екенін түсіндіреді.
- Репозиторийдің ешбір жерінде, тесттерде немесе түсініктемелерде нақты хост атаулары, домендер,
  логиндер немесе құпиясөздер болмауы тиіс. `example.com` / `example.org` пайдаланыңыз.
- CSS: оңнан солға қарай жазылатын тілдер үшін тек логикалық қасиеттер (`margin-left` емес,
  `margin-inline-start`).
- Мінез-құлықтағы кез келген өзгеріс онсыз сәтсіз аяқталатын тестпен бірге жүреді.
