---
title: Установка
parent: Русский
nav_order: 3
lang: ru
description: >-
  Требования и зависимости Nelsar.Axia, а также три способа развернуть рабочий экземпляр:
  быстрый старт в Docker, запуск из исходного кода с вашим каталогом или с локальным
  тестовым каталогом.
---

# Установка

Три способа запустить рабочий экземпляр — от самого быстрого к наиболее приближенному к реальной среде:

1. [Быстрый старт в Docker](#способ-1-быстрый-старт-в-docker): API, консоль и демонстрационный OpenLDAP одной
   командой. Для ознакомления.
2. [Из исходного кода, с вашим каталогом](#способ-2-из-исходного-кода-с-вашим-каталогом): API и
   консоль запускаются из рабочего дерева и подключаются к уже имеющемуся у вас серверу AD или LDAP.
3. [Из исходного кода, с локальным тестовым каталогом](#способ-3-из-исходного-кода-с-локальным-тестовым-каталогом):
   то же самое, но с временным OpenLDAP в Docker, имитирующим структуру AD. Для разработки.

Развёртыванию в продакшене посвящена отдельная страница: [Развёртывание в продакшене](production.md). Для Windows также
есть MSI-установщик, который устанавливает приложение как службу без Docker: [Установщик Windows](installation-windows.md).

## Требования

### Что понадобится для каждого способа

| | Быстрый старт | Из исходного кода | Локальный тестовый каталог |
| --- | --- | --- | --- |
| Docker Engine с Compose v2 | **да** | — | **да** |
| .NET SDK 10 | — | **да** | **да** |
| Node.js 22 (или 20.19+) и npm | — | **да** | **да** |
| Доступный сервер LDAP / AD | — | **да** | — (включён) |
| PostgreSQL | — (включён) | **да**, либо SQLite, либо экземпляр из `deploy/dev` | — (включён) |
| Клиентские утилиты OpenLDAP (`ldapsearch`, `ldapadd`) | — | опционально | опционально, для проверки запросов |
| Python 3 | — | — | только для повторной генерации тестовых данных |
| `openssl` | — | для генерации ключей | для генерации ключей |

Версии, с которыми проект собирается и тестируется:

| Зависимость | Версия | Примечания |
| --- | --- | --- |
| .NET SDK | 10.0 (10.0.112) | `global.json` не закреплён; подойдёт любой SDK 10.0. |
| Среда выполнения ASP.NET Core | 10.0 | Для запуска опубликованной сборки без SDK. |
| Node.js | 22 (подходит 20.19+) | Для Vite 8 требуется версия 20.19 или 22.12 и выше. В CI и Docker-образе консоли используется Node 22. |
| Docker / Compose | Compose v2 (`docker compose`, не `docker-compose`) | |
| Образ OpenLDAP (быстрый старт, dev) | `osixia/openldap:1.5.0` | |
| PostgreSQL | 17 (`postgres:17-alpine` в быстром старте, dev и CI) | Подойдёт любая поддерживаемая версия. |
| Образ nginx (контейнер консоли) | `nginxinc/nginx-unprivileged:1.27-alpine` | |

### Операционная система

- **Linux, macOS, Windows**: подходят все, если API использует `ProviderType=StandardLdap`.
- **Только Windows**: `ProviderType=ActiveDirectory`. На любой другой ОС API с этим параметром
  не запустится. `StandardLdap` так же хорошо работает с Active Directory и является рекомендуемым вариантом.

### Библиотеки, от которых зависит API

Восстанавливаются автоматически командой `dotnet restore`; перечислены здесь, чтобы вы знали, что именно запускаете.

| Пакет | Назначение |
| --- | --- |
| `Novell.Directory.Ldap.NETStandard` 3.6 | работа с LDAP для провайдера `StandardLdap` |
| `System.DirectoryServices` (+ `.AccountManagement`) 10.0 | провайдер `ActiveDirectory` (только для Windows) |
| `Npgsql.EntityFrameworkCore.PostgreSQL` 10.0 | база данных на PostgreSQL |
| `Microsoft.EntityFrameworkCore.Sqlite` 10.0 | база данных на SQLite |
| `Microsoft.AspNetCore.Authentication.JwtBearer` 10.0 | bearer-токены |
| `MediatR` 12, `FluentValidation` 12 | конвейер сценариев использования и валидация |
| `Serilog.AspNetCore` 10, `Serilog.Sinks.Http`, `Serilog.Sinks.Grafana.Loki` | структурированное логирование и отправка логов |
| `Swashbuckle.AspNetCore` 6.6 | Swagger UI (только для Development) |

Консоль: React 19, TypeScript 7, Vite 8. В среде выполнения больше ничего не требуется.

### Сеть

| Откуда | Куда | Порт | Назначение |
| --- | --- | --- | --- |
| Браузер | консоль | 5500 (dev) / 8080 (контейнер) | пользовательский интерфейс |
| Браузер | API | 5063 (dev) | при разработке консоль обращается к API напрямую; в контейнерной конфигурации запросы к `/api/` проксирует nginx |
| API | каталог | 636 (LDAPS, по умолчанию), 389 (StartTLS или без шифрования), 3268/3269 (Global Catalog, только чтение) | все операции с каталогом |
| API | PostgreSQL | 5432 | собственное состояние API; не используется с SQLite |
| API | Logstash / Loki | по конфигурации | только если включена отправка логов |

Других исходящих подключений API не выполняет.

## Способ 1: быстрый старт в Docker

Потребуется только Docker с Compose v2 и больше ничего.

```bash
git clone https://github.com/Nelsar/Axia.git
cd Axia
docker compose up
```

При первом запуске загружаются опубликованные образы API и консоли из GitHub Container
Registry для архитектуры amd64 и arm64. Команда `docker compose up --build` вместо этого собирает их
из локальной копии репозитория, что занимает несколько минут; то же самое происходит, если версия,
указанная в `docker-compose.yml`, ещё не опубликована. Когда API выведет в лог `Now listening on`, откройте <http://localhost:8080>.

Пароль для всех демо-аккаунтов — `Axia-Demo-1`:

| Логин | Роль |
| --- | --- |
| `admin.demo` | Admin |
| `creator.demo` | UserCreator |
| `editor.demo` | UserEditor |
| `user.demo` | User |

Что запускает `docker compose up` (см.
[`docker-compose.yml`](https://github.com/Nelsar/Axia/blob/main/docker-compose.yml)):

| Сервис | Что делает |
| --- | --- |
| `init` | Запускается перед остальными сервисами. Генерирует CA и сертификат для каталога, ключи API `Jwt__Key` и `Encryption__Key`, а также пароль базы данных, сохраняя их в томах Docker. Создаёт только отсутствующие данные, поэтому между перезапусками они сохраняются. |
| `openldap` | OpenLDAP с демонстрационным содержимым из [`deploy/quickstart/bootstrap.ldif`](https://github.com/Nelsar/Axia/blob/main/deploy/quickstart/bootstrap.ldif), только по LDAPS, порты на хост не пробрасываются. |
| `postgres` | PostgreSQL 17, база данных API в томе `db-data`. Порты на хост не пробрасываются. |
| `api` | API: `ghcr.io/nelsar/axia-api` или сборка из рабочего дерева при `--build`. Подключается к каталогу по LDAPS и проверяет его сертификат. |
| `console` | `ghcr.io/nelsar/axia-console`: nginx раздаёт собранную консоль на `127.0.0.1:8080` и проксирует `/api/` на API. Единственный сервис с проброшенным портом. |

Порт можно изменить с помощью `CONSOLE_PORT=9090 docker compose up`, а версию образов — с помощью
`AXIA_VERSION=x.y.z docker compose up`.

`docker compose down` останавливает сервисы; `docker compose down -v` также удаляет каталог, его
сертификаты, ключи и базу данных.

Быстрый старт версии 0.2 или более ранней хранил базу данных в SQLite, в томе `api-data`, который
больше не используется; новая установка запускается с пустой базой. О том, как перенести старые данные,
рассказано в разделе [Переход на другую базу данных](operations.md#moving-to-another-database).

Каталог из быстрого старта доступен только внутри Docker. Чтобы запустить API из исходного кода
с каталогом на вашей машине, используйте способ 3.

## Способ 2: из исходного кода, с вашим каталогом

### 1. Получите код и восстановите зависимости

```bash
git clone https://github.com/Nelsar/Axia.git
cd Axia
dotnet restore
npm --prefix frontend ci
```

### 2. Создайте файлы конфигурации

API считывает `Nelsar.Axia.Api/appsettings.json`, а в режиме Development поверх него —
`appsettings.Development.json`. Ни один из этих файлов не хранится в репозитории, так как оба содержат
секреты. Начните с примеров:

```bash
cp Nelsar.Axia.Api/appsettings.json.example Nelsar.Axia.Api/appsettings.json
cp Nelsar.Axia.Api/appsettings.Development.json.example Nelsar.Axia.Api/appsettings.Development.json
```

### 3. Сгенерируйте два ключа

```bash
openssl rand -base64 48   # Jwt:Key: ключ для подписи токенов, не менее 32 байт
openssl rand -base64 32   # Encryption:Key: AES-ключ для хранения паролей привязки
```

Укажите первый ключ в `Jwt:Key`, а второй — в `Encryption:Key`. API откажется запускаться,
если хотя бы один из них отсутствует, слишком короткий, некорректного формата или всё ещё содержит заглушку из файла примера.

> Сохраните `Encryption:Key` после начала использования. Им шифруются пароли привязки каталогов,
> хранящиеся в базе данных; при смене ключа все они станут нечитаемыми, пока не будут введены
> заново.

### 4. Подключите базу данных

Файл примера для Development указывает на PostgreSQL из `deploy/dev`, для запуска которого нужен только Docker:

```bash
docker compose -f deploy/dev/docker-compose.ldap.yml up -d --wait postgres
```

Чтобы использовать собственный сервер БД, укажите строку подключения к нему в `ConnectionStrings:DefaultConnection` в
`appsettings.Development.json`. Для запуска вообще без сервера баз данных используйте SQLite:

```jsonc
"Database": { "Provider": "Sqlite" },
"ConnectionStrings": { "DefaultConnection": "Data Source=nelsar-axia-dev.db" }
```

API создаст таблицы при первом запуске. Подробнее см. в разделе
[Конфигурация](configuration.md#database-and-connectionstrings).

### 5. Укажите подключение к вашему каталогу

Отредактируйте секцию `Ldap`. Для Active Directory по LDAPS:

```jsonc
"Ldap": {
  "Server": "dc01.corp.example.com",        // должен совпадать с именем в сертификате контроллера домена
  "Security": "Ldaps",                       // по умолчанию; порт 636
  "BaseDn": "DC=corp,DC=example,DC=com",
  "AdminUsername": "svc-axia@corp.example.com",
  "AdminPassword": "…",
  "ProviderType": "StandardLdap"
}
```

Для OpenLDAP с StartTLS на порту 389:

```jsonc
"Ldap": {
  "Server": "ldap.example.org",
  "Security": "StartTls",
  "BaseDn": "dc=example,dc=org",
  "AdminUsername": "cn=axia,ou=services,dc=example,dc=org",
  "AdminPassword": "…"
}
```

Если сертификат каталога выдан внутренним удостоверяющим центром, которому машина не доверяет, добавьте
`"TrustedCaCertificatePath": "/path/to/ca.pem"`. Проверку сертификата отключить нельзя.

Все параметры описаны в [Справочнике по конфигурации](configuration.md#ldap). Требуемые права для учётной записи
привязки приведены в разделе [Продакшен → Учётная запись привязки](production.md#the-bind-account).

### 6. Укажите администраторов

API не запустится, пока хотя бы одна группа каталога, заданная полным DN, не будет сопоставлена с ролью
Admin:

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

Обязательной является только роль `Admin`. Указывайте реальный DN группы: API проверяет синтаксис, а не
существование группы. При неверном DN приложение запустится, но никто не сможет им управлять. См.
[Устранение неполадок](troubleshooting.md#no-role-mapping-grants-the-admin-role).

В OpenLDAP также перечислите группы, участники которых администрируют сам каталог, чтобы изменять их мог
только администратор приложения (AD помечает такие группы автоматически):

```jsonc
"DirectoryProtection": { "ProtectedGroups": [ "cn=axia-admins,ou=groups,dc=example,dc=org" ] }
```

### 7. Запустите API

```bash
dotnet run --project Nelsar.Axia.Api --launch-profile http
```

Профиль `http` задаёт `ASPNETCORE_ENVIRONMENT=Development` и слушает порт
<http://localhost:5063>. При первом запуске API создаёт таблицы в базе данных, применяет
миграции и заполняет значения по умолчанию. В режиме Development интерфейс Swagger UI доступен по адресу <http://localhost:5063/swagger>.

Профиль запуска `https` работает в режиме **Production**: он не загружает `appsettings.Development.json`
и не предоставляет Swagger.

### 8. Запустите консоль

```bash
npm --prefix frontend run dev
```

Откройте <http://localhost:5500>. По умолчанию консоль обращается к API по адресу `http://localhost:5063`; на
экране входа есть поле **Адрес API**, чтобы его изменить. API принимает запросы от браузеров на любом локальном
порту без дополнительной настройки. Это поле есть только на сервере разработки: консоль в Docker-образе
всегда обращается к API по своему же origin.

### 9. Войдите в систему

Войдите с учётной записью из вашего каталога: используйте логин (`uid`, `sAMAccountName`),
`userPrincipalName` или адрес электронной почты, в зависимости от настройки `Ldap:UserSearchFilter`. Участники
группы, сопоставленной с Admin, получают роль Admin. Все остальные получают роль `User`, пока не будут
добавлены дополнительные сопоставления.

## Способ 3: из исходного кода, с локальным тестовым каталогом

В [`deploy/dev`](https://github.com/Nelsar/Axia/tree/main/deploy/dev) находится OpenLDAP для
разработки: он опубликован на `127.0.0.1:389` без шифрования (plain LDAP), содержит демо-аккаунты из быстрого старта, а также
домен со структурой Active Directory примерно на 1 500 учётных записей, 2 000 компьютеров и 110 групп — и
PostgreSQL на `127.0.0.1:5432` для собственного состояния API. Подробнее о его содержимом см. в разделе [Локальный тестовый каталог](local-directory.md).

1. Выполните шаги 1–3 способа 2 (код, файлы конфигурации, ключи).
2. Запустите каталог и базу данных рядом с ним:

   ```bash
   docker compose -f deploy/dev/docker-compose.ldap.yml up -d --wait
   ```

   В Linux, если ваш пользователь не входит в группу `docker`, добавьте перед командой `sudo`. При первом запуске
   загружаются все данные, что занимает около 40 секунд; `--wait` завершится, когда всё будет готово.

3. В `appsettings.Development.json` настройте подключение API к этому каталогу:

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

   `Security: None` — это обычный LDAP без шифрования. Здесь это допустимо только потому, что каталог запущен на
   той же машине; при каждом подключении API записывает в лог предупреждение об этом.

4. Выполните шаги 7–8 способа 2. Войдите с учётными данными `admin.demo` / `Axia-Demo-1`.

## Проверка работоспособности

- Адрес `http://localhost:5063/swagger` открывается (только в режиме Development).
- Запрос `POST /api/v1/auth/login` с учётной записью каталога возвращает `200` и токен:

  ```bash
  curl -s -X POST http://localhost:5063/api/v1/auth/login \
       -H 'Content-Type: application/json' \
       -d '{"email":"admin.demo","password":"Axia-Demo-1"}'
  ```

  Поле называется `email`, но принимает любой логин, подходящий под фильтр поиска.
- На панели управления (dashboard) консоли отображаются имя и роль вошедшего пользователя.

Если API завершает работу при запуске, последняя строка лога указывает на проблемный параметр. См.
[Устранение неполадок](troubleshooting.md).
