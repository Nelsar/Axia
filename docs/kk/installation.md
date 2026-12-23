---
title: Орнату
parent: Қазақша
nav_order: 3
lang: kk
description: >-
  Nelsar.Axia талаптары мен тәуелділіктері және жұмыс істейтін дананы іске қосудың үш тәсілі:
  Docker арқылы жылдам іске қосу, бастапқы кодтан өз каталогыңызбен немесе жергілікті тестілік
  каталогпен.
---

# Орнату

Ең жылдам тәсілден нақты ортаға ең жақын тәсілге дейін жұмыс істейтін дананы іске қосудың үш жолы:

1. [Docker арқылы жылдам іске қосу](#1-тәсіл-docker-арқылы-жылдам-іске-қосу): API, консоль және
   демонстрациялық OpenLDAP, бір командамен. Танысу үшін.
2. [Бастапқы кодтан, өз каталогыңызбен](#2-тәсіл-бастапқы-кодтан-өз-каталогыңызбен): API мен
   консоль жұмыс ағашынан іске қосылып, өзіңізде бар AD немесе LDAP серверіне қосылады.
3. [Бастапқы кодтан, жергілікті тестілік каталогпен](#3-тәсіл-бастапқы-кодтан-жергілікті-тестілік-каталогпен):
   дәл солай, тек Docker-дегі AD құрылымына ұқсас уақытша OpenLDAP серверіне қосылады. Әзірлеу үшін.

Өндірістік ортаға орналастыру бөлек бетте сипатталған: [Өндірістік орналастыру](production.md).
Windows жүйесінде оны Docker-сіз қызмет ретінде орнататын MSI орнатқышы да бар:
[Windows орнатқышы](installation-windows.md).

## Талаптар

### Әр тәсілге не қажет

| | Жылдам іске қосу | Бастапқы кодтан | Жергілікті тестілік каталог |
| --- | --- | --- | --- |
| Compose v2 бар Docker Engine | **иә** | — | **иә** |
| .NET SDK 10 | — | **иә** | **иә** |
| Node.js 22 (немесе 20.19+) және npm | — | **иә** | **иә** |
| Қолжетімді LDAP / AD сервері | — | **иә** | — (берілген) |
| PostgreSQL | — (берілген) | **иә**, не SQLite, не `deploy/dev` ішіндегі сервер | — (берілген) |
| OpenLDAP клиенттік құралдары (`ldapsearch`, `ldapadd`) | — | міндетті емес | міндетті емес, тексеру үшін |
| Python 3 | — | — | тек тестілік деректерді қайта жасау үшін |
| `openssl` | — | кілттерді жасау үшін | кілттерді жасау үшін |

Жоба құрастырылатын және тестіленетін нұсқалар:

| Тәуелділік | Нұсқа | Ескертпелер |
| --- | --- | --- |
| .NET SDK | 10.0 (10.0.112) | `global.json` бекітілмеген; кез келген 10.0 SDK жарайды. |
| ASP.NET Core орындау ортасы | 10.0 | SDK-сыз жарияланған жинақты іске қосу үшін. |
| Node.js | 22 (20.19+ жарайды) | Vite 8 үшін 20.19 немесе 22.12 және одан жоғары нұсқа қажет. CI және консольдің Docker бейнесі Node 22 негізінде жиналады. |
| Docker / Compose | Compose v2 (`docker compose`, `docker-compose` емес) | |
| OpenLDAP бейнесі (жылдам іске қосу, dev) | `osixia/openldap:1.5.0` | |
| PostgreSQL | 17 (жылдам іске қосуда, dev және CI ортасында `postgres:17-alpine`) | Қолдау көрсетілетін кез келген нұсқа жарайды. |
| nginx бейнесі (консоль контейнері) | `nginxinc/nginx-unprivileged:1.27-alpine` | |

### Операциялық жүйе

- **Linux, macOS, Windows**: `ProviderType=StandardLdap` параметрімен API үшін бәрі жарамды.
- **Тек Windows**: `ProviderType=ActiveDirectory`. Басқа кез келген ОЖ-да API бұл параметрмен іске
  қосылудан бас тартады. `StandardLdap` Active Directory-мен де дәл солай жұмыс істейді және
  ұсынылатын таңдау болып табылады.

### API тәуелді кітапханалар

`dotnet restore` арқылы автоматты түрде қалпына келтіріледі; нені іске қосып жатқаныңызды білуіңіз
үшін тізімделген.

| Пакет | Мақсаты |
| --- | --- |
| `Novell.Directory.Ldap.NETStandard` 3.6 | `StandardLdap` провайдері үшін LDAP |
| `System.DirectoryServices` (+ `.AccountManagement`) 10.0 | тек Windows-қа арналған `ActiveDirectory` провайдері |
| `Npgsql.EntityFrameworkCore.PostgreSQL` 10.0 | PostgreSQL жүйесіндегі дерекқор |
| `Microsoft.EntityFrameworkCore.Sqlite` 10.0 | SQLite жүйесіндегі дерекқор |
| `Microsoft.AspNetCore.Authentication.JwtBearer` 10.0 | bearer токендері |
| `MediatR` 12, `FluentValidation` 12 | сценарийлер (use-case) конвейері және валидация |
| `Serilog.AspNetCore` 10, `Serilog.Sinks.Http`, `Serilog.Sinks.Grafana.Loki` | құрылымдық журналдау және жөнелту |
| `Swashbuckle.AspNetCore` 6.6 | Swagger UI (тек Development ортасында) |

Консоль: React 19, TypeScript 7, Vite 8. Орындау уақытында басқа ештеңе жоқ.

### Желі

| Қайдан | Қайда | Порт | Себебі |
| --- | --- | --- | --- |
| Шолғыш | консоль | 5500 (dev) / 8080 (контейнер) | пайдаланушы интерфейсі (UI) |
| Шолғыш | API | 5063 (dev) | әзірлеу кезінде консоль API-ге тікелей сұрау жібереді; контейнерлік орнатуда оның орнына nginx `/api/` жолын проксилейді |
| API | каталог | 636 (LDAPS, әдепкі), 389 (StartTLS немесе шифрланбаған), 3268/3269 (Global Catalog, тек оқу) | әрбір операция |
| API | PostgreSQL | 5432 | өз күйін сақтау; SQLite кезінде қолданылмайды |
| API | Logstash / Loki | бапталғандай | тек журналдарды жөнелту қосулы болса ғана |

API басқа ешқандай шығыс қосылымдар орнатпайды.

## 1-тәсіл: Docker арқылы жылдам іске қосу

Compose v2 бар Docker қажет, басқа ештеңе керек емес.

```bash
git clone https://github.com/Nelsar/Axia.git
cd Axia
docker compose up
```

Алғашқы іске қосу кезінде amd64 және arm64 архитектураларына арналған API мен консольдің
жарияланған бейнелері GitHub Container Registry-ден жүктеледі. Оның орнына
`docker compose up --build` командасы оларды тексерілген кодтан жинайды, бұл бірнеше минут алады;
`docker-compose.yml` файлында көрсетілген нұсқа әлі жарияланбаған кезде де дәл осылай болады. API
журналға `Now listening on` хабарламасын шығарғанда, <http://localhost:8080> мекенжайын ашыңыз.

Әрбір демо-құпиясөз — `Axia-Demo-1`:

| Логин | Рөл |
| --- | --- |
| `admin.demo` | Admin |
| `creator.demo` | UserCreator |
| `editor.demo` | UserEditor |
| `user.demo` | User |

`docker compose up` нені іске қосады
([`docker-compose.yml`](https://github.com/Nelsar/Axia/blob/main/docker-compose.yml) файлын қараңыз):

| Қызмет | Не істейді |
| --- | --- |
| `init` | Басқалардан бұрын іске қосылады. Каталогқа арналған CA мен сертификатты, API-дің `Jwt__Key` және `Encryption__Key` кілттерін, сондай-ақ дерекқор құпиясөзін Docker томдарына (volume) жасайды. Тек жетіспейтіндерін ғана жасайтындықтан, олар қайта іске қосулар арасында өзгеріссіз сақталады. |
| `openldap` | [`deploy/quickstart/bootstrap.ldif`](https://github.com/Nelsar/Axia/blob/main/deploy/quickstart/bootstrap.ldif) файлындағы демо-мазмұны бар OpenLDAP, тек LDAPS арқылы, хостқа жарияланбайды. |
| `postgres` | PostgreSQL 17, API дерекқоры, `db-data` томында орналасқан. Хостқа жарияланбайды. |
| `api` | API: `ghcr.io/nelsar/axia-api` бейнесі немесе `--build` кезінде жұмыс ағашынан жиналған нұсқа. Каталогқа LDAPS арқылы қосылып, оның сертификатын тексереді. |
| `console` | `ghcr.io/nelsar/axia-console`: жиналған консольді `127.0.0.1:8080` мекенжайында тарататын және `/api/` сұрауларын API-ге проксилейтін nginx. Сыртқа жарияланатын жалғыз қызмет. |

Портты `CONSOLE_PORT=9090 docker compose up` арқылы, ал бейнелер нұсқасын
`AXIA_VERSION=x.y.z docker compose up` арқылы өзгертуге болады.

`docker compose down` оны тоқтатады; `docker compose down -v` сонымен қатар каталогты, оның
сертификаттарын, кілттерді және дерекқорды жояды.

0.2 немесе одан ерте нұсқада орнатылған жылдам іске қосу дерекқорын SQLite жүйесінде, енді
қолданылмайтын `api-data` томында сақтаған; жаңасы бос күйде басталады. Ескі дерекқорды көшіру
жолы [Басқа дерекқорға көшу](operations.md#moving-to-another-database) бөлімінде көрсетілген.

Жылдам іске қосудағы каталог тек Docker ішінен қолжетімді. API-ді бастапқы кодтан өз
машинаңыздағы каталогпен іске қосу үшін 3-тәсілді қолданыңыз.

## 2-тәсіл: Бастапқы кодтан, өз каталогыңызбен

### 1. Кодты алу және тәуелділіктерді қалпына келтіру

```bash
git clone https://github.com/Nelsar/Axia.git
cd Axia
dotnet restore
npm --prefix frontend ci
```

### 2. Конфигурация файлдарын жасау

API `Nelsar.Axia.Api/appsettings.json` файлын және Development ортасында оның үстінен
`appsettings.Development.json` файлын оқиды. Екеуі де құпия деректерді сақтайтындықтан
репозиторийде жоқ. Үлгі файлдардан бастаңыз:

```bash
cp Nelsar.Axia.Api/appsettings.json.example Nelsar.Axia.Api/appsettings.json
cp Nelsar.Axia.Api/appsettings.Development.json.example Nelsar.Axia.Api/appsettings.Development.json
```

### 3. Екі кілтті жасау

```bash
openssl rand -base64 48   # Jwt:Key: токенге қол қою кілті, кемінде 32 байт
openssl rand -base64 32   # Encryption:Key: сақталған байланыстыру құпиясөздеріне арналған AES кілті
```

Біріншісін `Jwt:Key`, екіншісін `Encryption:Key` ішіне қойыңыз. Екеуінің бірі жоқ, тым қысқа,
пішімі бұрыс немесе үлгі файлдағы толтырғыш (placeholder) мән күйінде қалған болса, API іске
қосылудан бас тартады.

> Қолданысқа енгеннен кейін `Encryption:Key` кілтін сақтап қойыңыз. Дерекқорда сақталған
> каталогтардың байланыстыру құпиясөздері осы кілтпен шифрланады; басқа кілт олардың әрқайсысын
> қайта енгізгенге дейін оқылмайтын етеді.

### 4. Дерекқорды қосу

Development үлгісі `deploy/dev` ішіндегі PostgreSQL-ге бағытталған, оған тек Docker жеткілікті:

```bash
docker compose -f deploy/dev/docker-compose.ldap.yml up -d --wait postgres
```

Өз серверіңізді пайдалану үшін `appsettings.Development.json` файлында
`ConnectionStrings:DefaultConnection` параметрін соған орнатыңыз. Дерекқор серверінсіз іске
қосу үшін SQLite қолданыңыз:

```jsonc
"Database": { "Provider": "Sqlite" },
"ConnectionStrings": { "DefaultConnection": "Data Source=nelsar-axia-dev.db" }
```

API кестелерін алғашқы іске қосылғанда жасайды.
[Конфигурация](configuration.md#database-and-connectionstrings) бөлімін қараңыз.

### 5. Каталогқа бағыттау

`Ldap` бөлімін өңдеңіз. LDAPS арқылы Active Directory үшін:

```jsonc
"Ldap": {
  "Server": "dc01.corp.example.com",        // DC сертификатындағы атаумен сәйкес келуі тиіс
  "Security": "Ldaps",                       // әдепкі мән; 636-порт
  "BaseDn": "DC=corp,DC=example,DC=com",
  "AdminUsername": "svc-axia@corp.example.com",
  "AdminPassword": "…",
  "ProviderType": "StandardLdap"
}
```

389-портта StartTLS қолданатын OpenLDAP үшін:

```jsonc
"Ldap": {
  "Server": "ldap.example.org",
  "Security": "StartTls",
  "BaseDn": "dc=example,dc=org",
  "AdminUsername": "cn=axia,ou=services,dc=example,dc=org",
  "AdminPassword": "…"
}
```

Егер каталогтың сертификатын машина сенім артпайтын ішкі CA берген болса,
`"TrustedCaCertificatePath": "/path/to/ca.pem"` параметрін қосыңыз. Сертификатты тексеруді
өшіру мүмкін емес.

Әрбір параметр [Конфигурация анықтамалығында](configuration.md#ldap) сипатталған. Байланыстыру
тіркелгісіне не істеуге рұқсат етілуі керектігі
[Өндірістік орналастыру → Байланыстыру тіркелгісі](production.md#байланыстыру-тіркелгісі)
бөлімінде келтірілген.

### 6. Әкімшілердің кім екенін көрсету

Толық DN атауымен көрсетілген қандай да бір каталог тобы Admin рөліне сәйкестендірілмейінше, API
іске қосылмайды:

```jsonc
"RoleMappings": {
  "GroupDns": {
    "Admin":       "CN=Axia-Admins,OU=Groups,DC=corp,DC=example,DC=com",
    "UserCreator": "CN=Axia-Creators,OU=Groups,DC=corp,DC=example,DC=com",
    "UserEditor":  "CN=Axia-Editors,OU=Groups,DC=corp,DC=example,DC=com",
    "UserDeleter": "CN=Axia-Deleters,OU=Groups,DC=corp,DC=example,DC=com"
  }
}
```

Тек `Admin` ғана міндетті. Топтың нақты DN мәнін қолданыңыз; API топтың бар-жоғын емес, тек
пішімін тексереді. Қате DN жазылса да API қалыпты іске қосылады, бірақ ешкім әкімшілік ете
алмайды. [Ақаулықтарды жою](troubleshooting.md#no-role-mapping-grants-the-admin-role) бөлімін
қараңыз.

OpenLDAP жүйесінде тек қосымшаның Admin рөлі бар пайдаланушысы ғана өзгерте алатындай етіп,
мүшелері каталогтың өзін әкімшілік ететін топтарды да тізімдеңіз (AD мұны өзі белгілейді):

```jsonc
"DirectoryProtection": { "ProtectedGroups": [ "cn=axia-admins,ou=groups,dc=example,dc=org" ] }
```

### 7. API-ді іске қосу

```bash
dotnet run --project Nelsar.Axia.Api --launch-profile http
```

`http` профилі `ASPNETCORE_ENVIRONMENT=Development` мәнін орнатып, <http://localhost:5063>
мекенжайын тыңдайды. Алғаш рет іске қосылғанда API дерекқорда кестелерін жасайды, миграцияларды
қолданады және әдепкі мәндерді толтырады. Development ортасында Swagger UI
<http://localhost:5063/swagger> мекенжайында қолжетімді.

`https` іске қосу профилі **Production** ретінде жұмыс істейді: ол
`appsettings.Development.json` файлын жүктемейді және Swagger қызметін көрсетпейді.

### 8. Консольді іске қосу

```bash
npm --prefix frontend run dev
```

<http://localhost:5500> мекенжайын ашыңыз. Консоль әдепкі бойынша `http://localhost:5063`
мекенжайындағы API-ге сұрау жібереді; кіру экранында оны өзгертуге арналған **API мекенжайы**
өрісі бар. API кез келген loopback портындағы шолғыштарды еш баптаусыз қабылдайды. Бұл өріс тек
әзірлеу серверінде ғана бар: Docker бейнесіндегі консоль API-ге әрқашан өз негізінен (origin)
сұрау жібереді.

### 9. Жүйеге кіру

Каталогыңыздағы тіркелгімен кіріңіз: `Ldap:UserSearchFilter` параметріне байланысты логин
(`uid`, `sAMAccountName`), `userPrincipalName` немесе электрондық пошта мекенжайы арқылы. Admin
рөліне сәйкестендірілген топтың мүшелері Admin рөлін алады. Қосымша сәйкестіктер қосылғанға дейін
басқалардың барлығы `User` рөлін алады.

## 3-тәсіл: Бастапқы кодтан, жергілікті тестілік каталогпен

[`deploy/dev`](https://github.com/Nelsar/Axia/tree/main/deploy/dev) қалтасында әзірлеуге арналған
OpenLDAP орналасқан: `127.0.0.1:389` мекенжайында шифрланбаған LDAP арқылы жарияланған,
жылдам іске қосудағы демо-тіркелгілерді және шамамен 1 500 тіркелгісі, 2 000 компьютері мен 110
тобы бар Active Directory үлгісіндегі доменді қамтиды — сондай-ақ API-дің өз күйін сақтау үшін
`127.0.0.1:5432` мекенжайында PostgreSQL бар. Оның ішіндегісі
[Жергілікті тестілік каталог](local-directory.md) бөлімінде сипатталған.

1. 2-тәсілдің 1–3 қадамдары (код, конфигурация файлдары, кілттер).
2. Каталогты және оның жанындағы дерекқорды іске қосыңыз:

   ```bash
   docker compose -f deploy/dev/docker-compose.ldap.yml up -d --wait
   ```

   Linux жүйесінде пайдаланушыңыз `docker` тобында болмаса, команданың алдына `sudo` қосыңыз.
   Алғашқы іске қосу барлық деректерді жүктейді және шамамен 40 секунд алады; `--wait` жалаушасы
   жұмыс аяқталғанда басқаруды қайтарады.

3. `appsettings.Development.json` файлында API-ді оған бағыттаңыз:

   ```jsonc
   "Ldap": {
     "Server": "localhost",
     "Port": 389,
     "Security": "None",
     "BaseDn": "dc=example,dc=org",
     "AdminUsername": "cn=admin,dc=example,dc=org",
     "AdminPassword": "adminpassword",
     "UserSearchFilter": "(&(objectClass=person)(|(uid={0})(sAMAccountName={0})(userPrincipalName={0})(mail={0})))",
     "ProviderType": "StandardLdap"
   },
   "RoleMappings": {
     "GroupDns": {
       "Admin":       "cn=axia-admins,ou=groups,dc=example,dc=org",
       "UserCreator": "cn=axia-creators,ou=groups,dc=example,dc=org",
       "UserEditor":  "cn=axia-editors,ou=groups,dc=example,dc=org",
       "UserDeleter": "cn=axia-deleters,ou=groups,dc=example,dc=org"
     }
   },
   "DirectoryProtection": {
     "ProtectedGroups": [ "cn=axia-admins,ou=groups,dc=example,dc=org" ]
   }
   ```

   `Security: None` — шифрланбаған LDAP. Бұл тек каталог сол машинада орналасқандықтан ғана
   қолданылады; API әрбір қосылу кезінде бұл туралы ескерту жазады.

4. 2-тәсілдің 7–8 қадамдары. `admin.demo` / `Axia-Demo-1` арқылы кіріңіз.

## Жұмысын тексеру

- `http://localhost:5063/swagger` ашылады (тек Development ортасында).
- Каталог тіркелгісімен жіберілген `POST /api/v1/auth/login` сұрауы токені бар `200` жауабын
  қайтарады:

  ```bash
  curl -s -X POST http://localhost:5063/api/v1/auth/login \
       -H 'Content-Type: application/json' \
       -d '{"email":"admin.demo","password":"Axia-Demo-1"}'
  ```

  Өріс `email` деп аталғанымен, іздеу сүзгісіне сәйкес келетін кез келген логинді қабылдайды.
- Консольдің басқару тақтасы кірген пайдаланушының аты мен рөлін көрсетеді.

Егер API іске қосылу кезінде тоқтап қалса, журналдың соңғы жолында ақаулы параметрдің атауы
көрсетіледі. [Ақаулықтарды жою](troubleshooting.md) бөлімін қараңыз.
