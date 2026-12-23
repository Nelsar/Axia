---
title: Разработка
parent: Русский
nav_order: 13
lang: ru
description: Архитектура Nelsar.Axia, сборка, тестирование и соглашения, проверяемые тестами.
---

# Разработка

Как организован код, как его собирать и тестировать, а также каким соглашениям должно соответствовать каждое изменение.
Краткая версия для pull request — в [CONTRIBUTING.md](https://github.com/Nelsar/Axia/blob/main/CONTRIBUTING.md).

## Настройка

```bash
dotnet restore
npm --prefix frontend ci
cp Nelsar.Axia.Api/appsettings.json.example Nelsar.Axia.Api/appsettings.json
cp Nelsar.Axia.Api/appsettings.Development.json.example Nelsar.Axia.Api/appsettings.Development.json
docker compose -f deploy/dev/docker-compose.ldap.yml up -d --wait
```

Затем настройте API для работы с локальным каталогом, как описано в разделе [Установка, вариант 3](installation.md#path-3-from-source-against-the-local-test-directory),
и выполните:

```bash
dotnet run --project Nelsar.Axia.Api --launch-profile http     # API на :5063, Swagger на /swagger
npm --prefix frontend run dev                                   # консоль на :5500
```

Файл `.claude/launch.json` описывает dev-сервер консоли для инструментов, которые его читают.

## Архитектура

```
Api ──► Application ──► Domain
 │           ▲
 └──► Infrastructure ──┘        (все используют Contracts)
```

| Проект | Что содержит | От чего может зависеть |
| --- | --- | --- |
| `Nelsar.Axia.Domain` | Сущности (`RoleMapping`, `Provider`, …), объекты-значения (`DistinguishedName`, `Email`, `EncryptedSecret`), каталог разрешений, чистые сервисы (`UserPatternGenerator`) | ничего |
| `Nelsar.Axia.Contracts` | DTO, типы запросов и ответов, интерфейсы модулей (`IUsersModule`, …), исключения, пересекающие границы слоёв | ничего |
| `Nelsar.Axia.Application` | Сценарии использования в виде команд и запросов MediatR, валидаторы, поведения конвейера (pipeline behaviours), вычисление разрешений и ролей, `PrivilegeGuard` | Domain, Contracts |
| `Nelsar.Axia.Infrastructure` | Провайдеры LDAP, `DefaultLdapProviderFactory`, контекст EF Core `AppDbContext` и `AxiaDatabase`, шифрование AES-GCM, выпуск JWT, обработчик фоновых массовых задач | Application, Domain, Contracts |
| `Nelsar.Axia.Migrations.PostgreSql`, `.Sqlite` | Миграции для каждой СУБД; см. [Миграции базы данных](#миграции-базы-данных) | Infrastructure |
| `Nelsar.Axia.Api` | Контроллеры, middleware (идентификатор корреляции, заголовок провайдера, обработчик исключений), CORS, ограничение частоты запросов (rate limiting), настройка Serilog, запуск приложения | все |

Соблюдение этих ограничений проверяет набор тестов `LayerBoundaryTests`.

### Путь запроса

```
HTTP ─► CorrelationIdMiddleware ─► CORS ─► ограничитель частоты ─► JWT-аутентификация ─► ProviderHeaderMiddleware
     ─► контроллер ([Authorize(Policy = permission)]) ─► модуль (IUsersModule …) ─► MediatR
     ─► LoggingBehaviour ─► AuditBehaviour ─► AuthorizationBehaviour ─► ValidationBehaviour
     ─► обработчик ─► PrivilegeGuard (при записи в учётные записи/группы) ─► ILdapService ─► провайдер ─► каталог
```

- **Авторизация** намеренно проверяется дважды: политикой контроллера и в
  `AuthorizationBehaviour` по свойству `IRequirePermission.RequiredPermission` запроса. Основной
  является вторая проверка — она также охватывает запросы, поступающие не по HTTP (поставленные в
  очередь массовые задачи, выполняемые от имени пользователя, который их запустил).
- **Аудит** выполняется до авторизации, поэтому отклонённые попытки также фиксируются. Команды
  подключаются к нему через интерфейс `IAuditedCommand`; специальный тест требует, чтобы его реализовывала каждая команда.
- **Ошибки** представляют собой доменные исключения (`DomainValidationException` → 400, `DomainNotFoundException` →
  404, `DomainConflictException` → 409, `PermissionDeniedException` → 403,
  `DirectoryUnavailableException` → 502, `FeatureNotImplementedException` → 501), которые централизованно
  преобразуются в `GlobalExceptionHandler`. Контроллеры исключения не перехватывают.

### Доступ к каталогу

`ILdapService` (Application) → `ILdapProviderFactory` выбирает провайдер для запроса (по заголовку,
сессии, кэшу) → `StandardLdapProvider` (Novell) или `ActiveDirectoryProvider`
(System.DirectoryServices). Всё, что зависит от конкретного типа каталога, сосредоточено в провайдерах:
фильтры, экранирование, имена атрибутов, способ записи пароля и постраничная выборка (paging).

### Фронтенд

React 19 + TypeScript (strict) + Vite. Логика вынесена в хуки, разметка — в презентационные компоненты,
связывание — в контейнеры. DTO в `src/api/dto.ts` поддерживаются в соответствии с `Nelsar.Axia.Contracts` вручную.
Подробности: [frontend/README.md](https://github.com/Nelsar/Axia/blob/main/frontend/README.md).

## Сборка и тестирование

Что запускает CI:

```bash
dotnet build Nelsar.Axia.sln -warnaserror
dotnet test
npm --prefix frontend run build      # проверка типов + production-сборка
```

Сборка должна проходить без предупреждений. CI также выполняет сквозную проверку быстрого старта в Docker,
запускает CodeQL и завершается ошибкой при наличии зависимостей с известными уязвимостями высокой степени серьёзности.

Тесты (xUnit, ~780), помимо модульных проверок, охватывают:

| Область | Примеры |
| --- | --- |
| Архитектура | `LayerBoundaryTests` |
| Авторизация каждого сценария использования | `PermissionAuthorizationTests`, `UseCaseAuthorizationTests`, `BulkPermissionTests`, `PrivilegeGuardTests` |
| Изоляция каталогов | `MultiDomainIntegrationTests`, `SelectableProvidersTests`, `DefaultLdapProviderFactoryTests` |
| Параметры безопасности | `DeploymentHardeningTests`, `CorsPolicyTests`, `ReverseProxyOptionsTests`, `DirectoryTlsTests`, `JwtSettingsTests` |
| Данные, попадающие в логи | `LogMaskingTests`, `ObservabilityTests`, `SecretAndFilterTests` |
| Поведение HTTP | `*ControllerIntegrationTests` (через `ApiTestFactory`, окружение `Testing`) |
| Переводы | `ResourceMessageTests` |
| Базы данных: выбор провайдера, миграции каждого из них, перенос данных между ними | `DatabaseTests` (SQLite), `PostgreSqlTests` (реальный сервер; пропускается, если не задана переменная `AXIA_TEST_POSTGRES`, что делает CI) |
| Active Directory на живом экземпляре: создание учётных записей и групп средствами AD, вход в систему, парольная политика, защита без `adminCount` | `SambaAdTests` (контроллер домена Samba в `deploy/dev/samba`; пропускается, если не задана переменная `AXIA_TEST_SAMBA`, что делает CI), `ProtectedSecurityIdentifiersTests` |

Чтобы запустить тесты PostgreSQL локально на сервере из `deploy/dev` или любом другом сервере,
где у учётной записи есть права на создание баз данных:

```bash
AXIA_TEST_POSTGRES="Host=localhost;Username=nelsar_axia;Password=nelsar-axia-dev;Database=nelsar_axia" dotnet test --filter PostgreSqlTests
```

А для тестов Samba на контроллере домена из `deploy/dev` (см.
[Локальный тестовый каталог](local-directory.md#samba-ad)) используйте `127.0.0.1` вместо `localhost`,
так как `localhost` может сначала разрешаться в `::1`:

```bash
AXIA_TEST_SAMBA=127.0.0.1:1636 AXIA_TEST_SAMBA_CA=samba-ca.crt dotnet test --filter SambaAdTests
```

Интеграционные тесты читают `Nelsar.Axia.Api/appsettings.json`, если этот файл присутствует. Один из тестов
ожидает, что параметр `Ldap:Server` не задан; см. [Устранение неполадок → Тесты](troubleshooting.md#tests).

Тестов против внешнего рабочего каталога нет; LDAP имитируется на границе провайдера. Для ручного
и исследовательского тестирования предназначен [локальный тестовый каталог](local-directory.md).

### Установщик Windows

Каталог `deploy/windows` собирает MSI-пакет, описанный в разделе [Установщик Windows](installation-windows.md), с помощью
[WiX 5](https://docs.firegiant.com/wix/), который загружает `dotnet build`. Сборка поддерживается только на Windows
и не входит в `Nelsar.Axia.sln`. Из корня репозитория, для `x64` или `arm64`:

```powershell
cd frontend; $env:VITE_API_SAME_ORIGIN = "true"; npm ci; npm run build; cd ..
dotnet publish Nelsar.Axia.Api -c Release -r win-x64 --self-contained -p:AxiaConsoleDist=../frontend/dist -o artifacts/publish/win-x64
dotnet build deploy/windows/Nelsar.Axia.Installer.wixproj -c Release -p:Platform=x64 -p:AxiaPublishDir=artifacts/publish/win-x64 -o artifacts/msi
```

В результате создаётся `artifacts/msi/Nelsar.Axia-<version>-x64.msi` с версией из
`Directory.Build.props`. Сборка прерывается, если не указана платформа, отсутствует каталог публикации
или в нём нет собранной консоли.

Действия пакета на машине проверяет скрипт `deploy/windows/test-install.ps1`, который рабочий процесс
*Installers* запускает для каждого pull request, затрагивающего API или установщик: установка с параметрами,
работа службы от имени `NT SERVICE\NelsarAxia`, доступность консоли и API, ограничение доступа к файлу
настроек для всех остальных, обновление с сохранением ключей и удаление с сохранением данных. Скрипт
устанавливает службу по-настоящему, поэтому запускайте его самостоятельно только на тестовой машине, которую не жалко сбросить.

Файл настроек записывается самим API — командой `Nelsar.Axia.Api init-settings <path>
[Section:Key=value]…`, которую установщик вызывает как custom action — поэтому формат записи проверяется
модульными тестами в `SettingsFileTests`, а не средствами WiX.

## Миграции базы данных

Модель — `AppDbContext` и конфигурации в `Persistence/Configurations` — едина и не зависит от
конкретной СУБД. Миграции же разделены по базам данных, поскольку миграция представляет собой SQL
для конкретного движка: `Nelsar.Axia.Migrations.PostgreSql/Migrations` и
`Nelsar.Axia.Migrations.Sqlite/Migrations`. `AxiaDatabase` выбирает набор миграций, указанный в
`Database:Provider`, и API применяет его при запуске.

Изменение модели требует создания миграции **в каждом** из проектов миграций под одним и тем же именем.
Каждый такой проект является собственным стартовым проектом с `DesignTimeContextFactory`, знающей свою
базу данных, поэтому запущенный экземпляр БД не требуется:

```bash
dotnet tool install -g dotnet-ef        # один раз
dotnet ef migrations add <Name> --project Nelsar.Axia.Migrations.PostgreSql --startup-project Nelsar.Axia.Migrations.PostgreSql
dotnet ef migrations add <Name> --project Nelsar.Axia.Migrations.Sqlite --startup-project Nelsar.Axia.Migrations.Sqlite
```

Тест `EachDatabasesMigrations_DescribeTheModel` падает, если хотя бы один из наборов отстаёт от модели.
Проверяйте сгенерированный код: две миграции будут различаться там, где различаются сами движки.
Миграции данных на чистом SQL нужно писать отдельно для каждой СУБД.

Миграция, меняющая поведение для существующих баз данных (как это сделали `RevokeAccidentalDefaultGrants`
и `AddProviderSecurity`), требует примечания об обновлении в README.

### Добавление другой базы данных

Список поддерживаемых баз данных задан в `DatabaseProvider`. Чтобы добавить новую: подключите её пакет
провайдера EF Core в Infrastructure, добавьте значение в перечисление и ветку в `AxiaDatabase.UseAxiaDatabase`,
создайте проект `Nelsar.Axia.Migrations.<Name>` по образцу двух существующих со своей
`DesignTimeContextFactory`, добавьте на него ссылку из API и копирование в `Dockerfile`, а также создайте
начальную миграцию. Всё, что нужно одному движку и не должно применяться к другим, размещается в
`AppDbContext.OnModelCreating` за проверкой `Database.Is…()`, как это сделано для временной метки аудита
в SQLite и преобразования UTC в PostgreSQL. Команда `copy-database` переносит на неё существующее развёртывание.

## Добавление новых компонентов

### Новый эндпоинт

1. Тип запроса/ответа в `Contracts`, если он пересекает границу слоя.
2. Команда или запрос в `Application/Features/<Area>` с модификатором `internal`, реализующие
   `IRequirePermission` (и `IAuditedCommand` для операций изменения), с валидатором FluentValidation.
3. Метод модуля в `Application/Modules` и действие контроллера с атрибутом
   `[Authorize(Policy = Permissions.X)]`.
4. Тесты авторизации (отказ без входа в систему, отказ при отсутствии разрешения, сообщение об отказе
   не раскрывает имя разрешения) и тесты поведения.
5. Пользовательские тексты в ресурсах `.resx` для всех языков.
6. DTO в `frontend/src/api/dto.ts` и метод в `frontend/src/api/index.ts`.
7. Эта документация: [api.md](api.md) и [features.md](features.md).

### Новое разрешение

Добавьте его в `Domain/Authorization/Permissions.cs` (и в `All`), определите права по умолчанию в
`DbInitializer.DefaultGrants` и учитывайте, что существующие базы данных не получают новые права по умолчанию
автоматически: потребуется миграция или примечание об обновлении. Обновите [access-control.md](access-control.md).

### Новый параметр конфигурации

Класс параметров со свойством `SectionName`, валидация (`IValidateOptions`, `ValidateOnStart`), указывающая
имя ключа и способ исправления, обновление файла `.example` и документация [configuration.md](configuration.md).

### Новый язык

Один файл `frontend/src/lib/i18n/messages.<code>.ts` (типизированный по английскому словарю, поэтому
пропущенный ключ вызовет ошибку `tsc`) и три файла `.resx` (`ApplicationMessages`, `ApiMessages`, `DomainMessages`).

## Соглашения

Соглашения, которые проверяются тестами, перечислены в
[CONTRIBUTING.md](https://github.com/Nelsar/Axia/blob/main/CONTRIBUTING.md#conventions-worth-knowing-before-you-write).
Остальные, кратко:

- Никакого пользовательского текста в коде; никакой логики, сравнивающей переведённый текст.
- Комментарии и сообщения коммитов — на английском языке; в сообщениях коммитов указывается причина изменения.
- Никаких реальных имён хостов, доменов, логинов или паролей где-либо в репозитории, тестах или комментариях.
  Используйте `example.com` / `example.org`.
- CSS: только логические свойства (`margin-inline-start`, а не `margin-left`) для поддержки языков с письмом справа налево.
- Любое изменение поведения сопровождается тестом, который падает без этого изменения.
