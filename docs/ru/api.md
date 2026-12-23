---
title: REST API
parent: Русский
nav_order: 10
lang: ru
description: >-
  REST API Nelsar.Axia для Active Directory и LDAP: аутентификация, заголовки, пагинация,
  ошибки и описание всех эндпоинтов.
---

# REST API

Все эндпоинты расположены под `/api/v1`. Запросы и ответы используют формат JSON с именами свойств в camelCase.
В среде Development описание OpenAPI и Swagger UI доступны по пути `/swagger`; они генерируются из
кода, поэтому всегда ему соответствуют.

## Соглашения

### Аутентификация

Выполните вход, затем передавайте токен как bearer-токен:

```bash
TOKEN=$(curl -s -X POST http://localhost:5063/api/v1/auth/login \
  -H 'Content-Type: application/json' \
  -d '{"email":"admin.demo","password":"Axia-Demo-1"}' | jq -r .token)

curl -s http://localhost:5063/api/v1/users/search?filter=petrov \
  -H "Authorization: Bearer $TOKEN"
```

Срок действия токенов определяется параметром `Jwt:ExpiresInMinutes` (60). Обновление токена не предусмотрено; при ответе `401` выполните вход повторно.

### Заголовки

| Заголовок | Направление | Назначение |
| --- | --- | --- |
| `Authorization: Bearer <token>` | запрос | Каждый эндпоинт, кроме входа, регистрации и `providers/selectable`. |
| `X-LDAP-Provider-Id: <id>` | запрос | Выбор каталога. При входе: где проверять пароль. В дальнейшем: необязателен и должен совпадать с каталогом, для которого был выдан токен. |
| `Accept-Language: ru` | запрос | Язык сообщений в ответах: `en`, `ru`, `kk`, `de`, `es`, `fr`, `zh`, `ar`, `he`. |
| `X-Correlation-ID` | запрос и ответ | Идентификатор запроса. Возвращается в каждом ответе; если вы передали свой (короткий, буквенно-цифровой), используется он. Указывайте его при сообщении о проблеме; каждая строка лога по запросу содержит этот идентификатор. |
| `Cache-Control: no-store`, `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy: no-referrer`, `Content-Security-Policy: default-src 'none'; frame-ancestors 'none'` | ответ | В каждом ответе, включая ошибки и отказы: ничто из ответов API не должно кэшироваться, анализироваться через MIME-sniffing, встраиваться во фреймы или рендериться. Заголовок `Server` отсутствует. |
| `Retry-After` | ответ | При `429` и `503`: количество секунд до момента, когда запрос будет принят. |

### Пагинация

Эндпоинты списков для групп, подразделений, компьютеров, поиска пользователей и журнала аудита принимают:

| Параметр запроса | По умолчанию | |
| --- | --- | --- |
| `filter` | — | Произвольный текст; см. описание каждого эндпоинта |
| `pageSize` | `50` | 1–200; значения вне этого диапазона возвращают `400` |
| `pageToken` | — | Из `pageToken` предыдущей страницы |

и возвращают:

```json
{
  "items": [ … ],
  "pageSize": 200,
  "pageToken": "MjAw",
  "hasMore": true,
  "isComplete": true
}
```

- Продолжайте запрашивать с переданным `pageToken`, пока `hasMore` не станет `false`.
- Токен непрозрачен (сейчас это смещение). Добавление или удаление записей между страницами может сместить результаты.
- `isComplete: false` означает, что каталог прервал чтение на полпути (ограничение сервера или
  разрыв соединения): элементы подлинные, но выборка не охватывает весь каталог.

`GET /api/v1/users` — исключение: возвращается весь каталог целиком, `{ "items": [...], "isComplete": true }`.

### Идентификаторы

У пользователей, групп, подразделений и компьютеров есть GUID `id`, вычисляемый из записи, а не хранимый. Он меняется
при переименовании или перемещении записи; устаревший идентификатор возвращает `404`.

### Ошибки

Ошибки содержат тело JSON с человекочитаемым полем `message` на языке запроса:

```json
{ "message": "The directory rejected the creation of the entry." }
```

Ошибки привязки модели (отсутствует обязательное поле, неверный тип) используют вместо этого стандартный формат
validation problem details из ASP.NET Core (`errors` по каждому полю).

| Статус | Значение |
| --- | --- |
| `400` | Некорректные входные данные: ошибка валидации, некорректный DN или адрес, неизвестный идентификатор каталога, пустой пакет. |
| `401` | Пользователь не вошёл в систему, токен истёк или недействителен, либо неверный пароль при входе. |
| `403` | Вход выполнен, но недостаточно прав или целевой объект защищён. Не уточняет, какого именно разрешения не хватает. |
| `404` | Запись не найдена (или идентификатор устарел после переименования). |
| `409` | Конфликт с состоянием каталога: запись уже существует, подразделение не пустое, адрес уже используется. |
| `429` | Превышено ограничение частоты запросов. Заголовок `Retry-After` указывает, когда окно откроется снова. |
| `501` | Не поддерживается этим провайдером (группы в `ActiveDirectory`). |
| `502` | Каталог: недоступен, неверно настроен или отклонил операцию. |
| `503` | Очередь массовых заданий заполнена. Ничего не поставлено в очередь; `Retry-After` указывает, когда отправить запрос снова. |
| `500` | Всё остальное; сообщение носит общий характер, а подробности находятся в логе по идентификатору корреляции. |

Сообщения никогда не упоминают учётную запись; они также записываются в лог.

## Эндпоинты

Разрешение в скобках. *anon* = токен не требуется.

### Аутентификация

| Метод | Путь | | |
| --- | --- | --- | --- |
| POST | `/auth/login` | anon, с ограничением частоты запросов | Вход в систему. |
| POST | `/auth/register` | anon, с ограничением частоты запросов; отключён, если не задано `Auth:AllowSelfRegistration` | Создание учётной записи. |
| GET | `/me/permissions` | выполнен вход | Разрешения вызывающего пользователя. |

`POST /auth/login`

```json
// запрос
{ "email": "admin.demo", "password": "Axia-Demo-1" }

// 200
{
  "token": "eyJ…",
  "user": {
    "id": "e90883d9-…", "email": "admin.demo@example.org", "username": "admin.demo",
    "name": "Aigerim Admin", "role": "Admin",
    "dn": "uid=admin.demo,ou=people,dc=example,dc=org",
    "groups": [ "cn=axia-admins,ou=groups,dc=example,dc=org" ]
  },
  "permissions": [ "users.read", "users.list", … ]
}
```

`email` принимает любой логин. `401` при неверном логине или пароле, без уточнения, что именно неверно.

`POST /auth/register`: `{ "email", "name", "password" }` → `201` с объектом пользователя.

### Пользователи

| Метод | Путь | Разрешение | |
| --- | --- | --- | --- |
| GET | `/users` | `users.list` | Все пользователи; `{ items, isComplete }` |
| GET | `/users/search` | `users.read` | Постранично; `filter` ищет по mail, именам, uid, sAMAccountName, UPN |
| GET | `/users/{id}` | `users.read` | Один пользователь |
| GET | `/users/{id}/attributes` | `users.read` | `{ id, dn, attributes: [{ name, values, isBinary, isRedacted }] }` |
| POST | `/users` | `users.create` | `{ email, name, password }` → `201` |
| PUT | `/users/{id}` | `users.update` | `{ name, email?, password? }` → `200` |
| DELETE | `/users/{id}` | `users.delete` | `204` |
| POST | `/users/bulk/sync` | `users.bulk` (+ create/update) | Массив строк → `207` с результатами по каждой строке |
| POST | `/users/bulk` | `users.bulk` (+ create/update) | Массив строк → `202 { jobId }` |
| GET | `/users/bulk/status/{jobId}` | `users.bulk` | Состояние задания; `404`, если неизвестно (или утеряно при перезапуске) |
| POST | `/users/generate` | `users.generate` | Генератор логинов |

Пользователь:

```json
{ "id": "…", "email": "…", "username": "…", "name": "…", "role": "User", "dn": "…", "groups": [ "…" ] }
```

Строка массовой операции: `{ "operation": "create" | "update", "email", "name", "password"?, "newEmail"? }`.
Ответ массовой операции:

```json
{
  "jobId": "…", "state": "completed",
  "completedCount": 2, "failedCount": 1, "errorMessage": null,
  "items": [ { "email": "…", "status": "completed" | "failed", "message": "…", "user": { … } } ]
}
```

Запрос генератора: `{ pattern?, rawText?, regexPattern?, usernameTemplate?, transliterate, checkConflicts, maxItems }`.
Ответ: `{ items: [...], count, details?: [{ value, exists }] }`. См.
[Возможности → Генератор логинов](features.md#генератор-логинов).

### Группы

| Метод | Путь | Разрешение | |
| --- | --- | --- | --- |
| GET | `/groups` | `groups.read` | Постранично; `filter` по имени, DN, описанию |
| GET | `/groups/{id}` | `groups.read` | |
| POST | `/groups` | `groups.manage` | `{ name, parentDistinguishedName, description, memberDistinguishedNames: [...] }` → `201` |
| PUT | `/groups/{id}` | `groups.manage` | Любые из `{ name, parentDistinguishedName, description, memberDistinguishedNames }`; пропущенные поля не меняются; при передаче участников список заменяется целиком |
| DELETE | `/groups/{id}` | `groups.manage` | `204` |

```json
{ "id": "…", "name": "axia-admins", "distinguishedName": "cn=axia-admins,ou=groups,dc=example,dc=org",
  "parentDistinguishedName": "ou=groups,dc=example,dc=org", "description": "…", "members": [ "…" ] }
```

### Организационные подразделения

| Метод | Путь | Разрешение | |
| --- | --- | --- | --- |
| GET | `/organizational-units` | `orgunits.read` | Постранично; `filter` по имени, DN, описанию |
| GET | `/organizational-units/{id}` | `orgunits.read` | |
| POST | `/organizational-units` | `orgunits.manage` | `{ name, parentDistinguishedName, description }` → `201` |
| PUT | `/organizational-units/{id}` | `orgunits.manage` | Любые из тех же полей; изменение имени или родителя переименовывает или перемещает подразделение |
| DELETE | `/organizational-units/{id}` | `orgunits.manage` | `204`; `409`, если не пустое |

### Компьютеры

| Метод | Путь | Разрешение | |
| --- | --- | --- | --- |
| GET | `/computers` | `computers.read` | Постранично; `filter` по имени, DN, описанию, DNS-имени, ОС |
| GET | `/computers/{id}` | `computers.read` | |
| POST | `/computers` | `computers.manage` | `{ name, parentDistinguishedName, description, dnsHostName }` → `201` |
| PUT | `/computers/{id}` | `computers.manage` | Любые из `{ name, parentDistinguishedName, description, dnsHostName, enabled }` |
| DELETE | `/computers/{id}` | `computers.manage` | `204`; отзывает доверие присоединённого к домену компьютера |

```json
{ "id": "…", "name": "ALA-WS-00001", "distinguishedName": "…", "parentDistinguishedName": "…",
  "description": "…", "dnsHostName": "ala-ws-00001.example.org",
  "operatingSystem": "Windows 11 Enterprise", "operatingSystemVersion": "10.0 (22631)", "enabled": true }
```

`enabled` имеет значение `null` для записей без атрибута `userAccountControl` (RFC 4519 `device`).

### Каталоги

| Метод | Путь | Разрешение | |
| --- | --- | --- | --- |
| GET | `/providers/selectable` | anon, с ограничением частоты запросов | `[{ id, name }]` активных каталогов |
| GET | `/providers` | `providers.manage` | Все |
| GET | `/providers/{id}` | `providers.manage` | |
| POST | `/providers` | `providers.manage` | → `201` |
| PUT | `/providers/{id}` | `providers.manage` | |
| DELETE | `/providers/{id}` | `providers.manage` | `204` |

Тело создания/обновления:

```json
{
  "name": "Corp AD", "host": "dc01.corp.example.com", "port": 636, "security": "Ldaps",
  "providerType": "StandardLdap", "isActive": true, "failoverHosts": "dc02.corp.example.com,dc03.corp.example.com",
  "baseDn": "DC=corp,DC=example,DC=com", "adminUsername": "svc-axia@corp.example.com",
  "adminPassword": "…",
  "userSearchFilter": "(&(objectClass=person)(|(uid={0})(sAMAccountName={0})(userPrincipalName={0})(mail={0})))",
  "userSearchPageSize": 500
}
```

`adminPassword` предназначен только для записи и никогда не возвращается. При обновлении не передавайте его, чтобы сохранить сохранённый пароль,
за исключением случаев, когда меняются host, port или failover-хосты — тогда пароль требуется указать заново.

### Сопоставления ролей и роли

| Метод | Путь | Разрешение | |
| --- | --- | --- | --- |
| GET | `/role-mappings` | `roles.manage` | `[{ id, providerId, groupName, roleName, priority, identifiesGroupByNameOnly }]` |
| GET | `/role-mappings/{id}` | `roles.manage` | |
| POST | `/role-mappings` | `roles.manage` | `{ providerId?, groupName (DN), roleName, priority }` → `201` |
| PUT | `/role-mappings/{id}` | `roles.manage` | то же тело |
| DELETE | `/role-mappings/{id}` | `roles.manage` | `204` |
| GET | `/roles` | `roles.manage` | `{ permissions: [...all], roles: [{ roleName, permissions, isEditable }] }` |
| PUT | `/roles/{roleName}/permissions` | `roles.manage` | `{ permissions: [...] }`: заменяет набор разрешений роли |

### Ограничения частоты запросов

| Метод | Путь | Разрешение | |
| --- | --- | --- | --- |
| GET | `/rate-limit-settings` | `ratelimits.manage` | `[{ id, policyName, permitLimit, windowSeconds, queueLimit, enabled }]` |
| GET | `/rate-limit-settings/{policyName}` | `ratelimits.manage` | |
| PUT | `/rate-limit-settings/{policyName}` | `ratelimits.manage` | `{ permitLimit ≥ 1, windowSeconds ≥ 1, queueLimit ≥ 0, enabled }` |

### Аудит

| Метод | Путь | Разрешение | |
| --- | --- | --- | --- |
| GET | `/audit-events` | `audit.read` | Постранично, сначала новые: `{ id, eventType, objectId, objectDn, actor, action, success, details, timestamp }` |

## Примеры скриптов

Постранично получить все компьютеры:

```bash
token=""; while :; do
  page=$(curl -s -H "Authorization: Bearer $TOKEN" \
    "http://localhost:5063/api/v1/computers?pageSize=200${token:+&pageToken=$token}")
  echo "$page" | jq -r '.items[].name'
  [ "$(echo "$page" | jq -r .hasMore)" = "true" ] || break
  token=$(echo "$page" | jq -r .pageToken)
done
```

Поставить в очередь пакет массовой операции и дождаться завершения:

```bash
job=$(curl -s -X POST http://localhost:5063/api/v1/users/bulk \
  -H "Authorization: Bearer $TOKEN" -H 'Content-Type: application/json' \
  -d @batch.json | jq -r .jobId)

until state=$(curl -s -H "Authorization: Bearer $TOKEN" \
        http://localhost:5063/api/v1/users/bulk/status/$job | jq -r .state);
      [ "$state" = completed ] || [ "$state" = failed ]; do sleep 2; done
```

Отключить компьютер:

```bash
curl -s -X PUT http://localhost:5063/api/v1/computers/$ID \
  -H "Authorization: Bearer $TOKEN" -H 'Content-Type: application/json' \
  -d '{"enabled": false}'
```
