---
title: REST API
parent: Қазақша
nav_order: 10
lang: kk
description: "Active Directory және LDAP үшін Nelsar.Axia REST API: аутентификация, тақырыптар, беттеу, қателер және барлық соңғы нүктелер."
---

# REST API

Барлық соңғы нүктелер `/api/v1` астында орналасқан. Сұраулар мен жауаптар camelCase сипат атаулары бар JSON пішімінде болады.
Development ортасында OpenAPI сипаттамасы мен Swagger UI `/swagger` мекенжайында қолжетімді; олар кодтан генерацияланатындықтан, әрқашан оған сәйкес келеді.

## Келісімдер

### Аутентификация

Жүйеге кіріп, токенді bearer-токен ретінде жіберіңіз:

```bash
TOKEN=$(curl -s -X POST http://localhost:5063/api/v1/auth/login \
  -H 'Content-Type: application/json' \
  -d '{"email":"admin.demo","password":"Axia-Demo-1"}' | jq -r .token)

curl -s http://localhost:5063/api/v1/users/search?filter=petrov \
  -H "Authorization: Bearer $TOKEN"
```

Токендер `Jwt:ExpiresInMinutes` (60 минут) бойы жарамды. Токенді жаңарту қарастырылмаған; `401` коды қайтқанда жүйеге қайта кіріңіз.

### Тақырыптар

| Тақырып | Бағыты | Мақсаты |
| --- | --- | --- |
| `Authorization: Bearer <token>` | сұрау | Кіру, тіркелу және `providers/selectable` нүктелерінен басқа барлық соңғы нүктелер. |
| `X-LDAP-Provider-Id: <id>` | сұрау | Қай каталог қолданылатынын көрсетеді. Кіру кезінде: құпиясөз қайда тексеріледі. Кейін: міндетті емес, бірақ токен берілген каталогқа сәйкес болуы тиіс. |
| `Accept-Language: ru` | сұрау | Жауаптардағы хабарламалар тілі: `en`, `ru`, `kk`, `de`, `es`, `fr`, `zh`, `ar`, `he`. |
| `X-Correlation-ID` | сұрау және жауап | Сұрау идентификаторы. Әр жауапта қайтарылады; егер сіз өзіңіздікін (қысқа, әріптік-сандық) жіберсеңіз, сол пайдаланылады. Мәселе туралы хабарлағанда оны көрсетіңіз; сұраудың әрбір журнал жолында ол сақталады. |
| `Cache-Control: no-store`, `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy: no-referrer`, `Content-Security-Policy: default-src 'none'; frame-ancestors 'none'` | жауап | Қателер мен бас тартуларды қоса алғанда, әрбір жауапта болады: API қайтаратын ештеңе кэштелмеуі, типі анықталмауы (sniff), фреймге салынбауы немесе көрсетілмеуі тиіс. `Server` тақырыбы жіберілмейді. |
| `Retry-After` | жауап | `429` және `503` жауаптарында: сұрау қайта қабылданғанға дейінгі секунд саны. |

### Беттеу

Топтар, бөлімшелер, компьютерлер, пайдаланушыларды іздеу және аудит журналы тізімінің соңғы нүктелері келесі параметрлерді қабылдайды:

| Сұрау параметрі | Әдепкі | |
| --- | --- | --- |
| `filter` | — | Еркін мәтін; әр соңғы нүктені қараңыз |
| `pageSize` | `50` | 1–200; осы ауқымнан тыс мәндер үшін `400` қайтарылады |
| `pageToken` | — | Алдыңғы беттің `pageToken` мәнінен алынады |

және келесідей жауап қайтарады:

```json
{
  "items": [ … ],
  "pageSize": 200,
  "pageToken": "MjAw",
  "hasMore": true,
  "isComplete": true
}
```

- Қайтарылған `pageToken` арқылы `hasMore` мәні `false` болғанша сұрауларды жалғастырыңыз.
- Токеннің ішкі құрылымы жабық (қазіргі уақытта бұл ығысу). Беттер арасында жазбалар қосылса немесе жойылса, нәтижелер ығысуы мүмкін.
- `isComplete: false` мәні каталогтың оқуды орта жолдан тоқтатқанын білдіреді (сервер шектеуі немесе үзілген байланыс): элементтер нақты, бірақ жиынтық бүкіл каталогты қамтымайды.

`GET /api/v1/users` — ерекше жағдай: бүкіл каталог бірден қайтарылады, `{ "items": [...], "isComplete": true }`.

### Идентификаторлар

Пайдаланушыларда, топтарда, бөлімшелерде және компьютерлерде сақталмайтын, жазбадан туындалатын GUID `id` болады. Жазбаның аты өзгертілгенде немесе ол басқа орынға жылжытылғанда бұл идентификатор өзгереді; ескірген id үшін `404` қайтарылады.

### Қателер

Қателерде сұрау тілінде жазылған, адам оқуға болатын `message` өрісі бар JSON денесі болады:

```json
{ "message": "The directory rejected the creation of the entry." }
```

Модельді байланыстыру қателерінде (міндетті өрістің болмауы, қате тип) оның орнына ASP.NET Core стандартты валидация мәліметтері (әр өріс бойынша `errors`) қолданылады.

| Күй | Мағынасы |
| --- | --- |
| `400` | Жарамсыз кіріс деректері: валидация қатесі, қате пішімделген DN немесе мекенжай, белгісіз каталог id, бос пакет. |
| `401` | Жүйеге кірмеген, токен мерзімі өткен немесе жарамсыз, не кіру кезінде құпиясөз қате. |
| `403` | Жүйеге кірген, бірақ рұқсат жеткіліксіз немесе нысан қорғалған. Қай рұқсаттың жетіспейтіні көрсетілмейді. |
| `404` | Мұндай жазба жоқ (немесе атын өзгерткеннен кейін id ескірген). |
| `409` | Каталог күйімен қайшылық: жазба бұрыннан бар, бөлімше бос емес, мекенжай бос емес. |
| `429` | Сұрау жиілігінің шегі. `Retry-After` терезенің қашан қайта ашылатынын көрсетеді. |
| `501` | Бұл провайдерде қолдау көрсетілмейді (`ActiveDirectory` провайдеріндегі топтар). |
| `502` | Каталог: қолжетімсіз, қате конфигурацияланған немесе операциядан бас тартты. |
| `503` | Жаппай тапсырмалар кезегі толы. Ештеңе кезекке қойылмады; `Retry-After` сұрауды қашан қайта жіберу керектігін көрсетеді. |
| `500` | Басқа кез келген қате; хабарлама жалпы сипатта болады, ал егжей-тегжейі корреляция идентификаторы бойынша журналда сақталады. |

Хабарламаларда ешқашан тіркелгі атауы көрсетілмейді; олар да журналға жазылады.

## Соңғы нүктелер

Рұқсат жақшада көрсетілген. *anon* = токен қажет емес.

### Аутентификация

| Әдіс | Жол | | |
| --- | --- | --- | --- |
| POST | `/auth/login` | anon, жиілігі шектелген | Жүйеге кіру. |
| POST | `/auth/register` | anon, жиілігі шектелген; `Auth:AllowSelfRegistration` қосылмаса өшірулі | Тіркелгі жасау. |
| GET | `/me/permissions` | жүйеге кірген | Сұрау жіберушінің рұқсаттары. |

`POST /auth/login`

```json
// сұрау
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

`email` кез келген логинді қабылдайды. Логин немесе құпиясөз қате болса, қайсысы екенін көрсетпей `401` қайтарады.

`POST /auth/register`: `{ "email", "name", "password" }` → пайдаланушы деректерімен `201`.

### Пайдаланушылар

| Әдіс | Жол | Рұқсат | |
| --- | --- | --- | --- |
| GET | `/users` | `users.list` | Барлық пайдаланушылар; `{ items, isComplete }` |
| GET | `/users/search` | `users.read` | Беттелген; `filter` пошта, аты-жөні, uid, sAMAccountName, UPN өрістері бойынша іздейді |
| GET | `/users/{id}` | `users.read` | Бір пайдаланушы |
| GET | `/users/{id}/attributes` | `users.read` | `{ id, dn, attributes: [{ name, values, isBinary, isRedacted }] }` |
| POST | `/users` | `users.create` | `{ email, name, password }` → `201` |
| PUT | `/users/{id}` | `users.update` | `{ name, email?, password? }` → `200` |
| DELETE | `/users/{id}` | `users.delete` | `204` |
| POST | `/users/bulk/sync` | `users.bulk` (+ create/update) | Жолдар массиві → әр жол бойынша нәтижелері бар `207` |
| POST | `/users/bulk` | `users.bulk` (+ create/update) | Жолдар массиві → `202 { jobId }` |
| GET | `/users/bulk/status/{jobId}` | `users.bulk` | Тапсырма күйі; белгісіз болса (немесе қайта іске қосылғанда жоғалса) `404` |
| POST | `/users/generate` | `users.generate` | Логин генераторы |

Пайдаланушы:

```json
{ "id": "…", "email": "…", "username": "…", "name": "…", "role": "User", "dn": "…", "groups": [ "…" ] }
```

Жаппай операция жолы: `{ "operation": "create" | "update", "email", "name", "password"?, "newEmail"? }`.
Жаппай операция жауабы:

```json
{
  "jobId": "…", "state": "completed",
  "completedCount": 2, "failedCount": 1, "errorMessage": null,
  "items": [ { "email": "…", "status": "completed" | "failed", "message": "…", "user": { … } } ]
}
```

Генератор сұрауы: `{ pattern?, rawText?, regexPattern?, usernameTemplate?, transliterate, checkConflicts, maxItems }`.
Жауап: `{ items: [...], count, details?: [{ value, exists }] }`. Толығырақ:
[Мүмкіндіктер → Логин генераторы](features.md#логин-генераторы).

### Топтар

| Әдіс | Жол | Рұқсат | |
| --- | --- | --- | --- |
| GET | `/groups` | `groups.read` | Беттелген; `filter` атауы, DN, сипаттамасы бойынша |
| GET | `/groups/{id}` | `groups.read` | |
| POST | `/groups` | `groups.manage` | `{ name, parentDistinguishedName, description, memberDistinguishedNames: [...] }` → `201` |
| PUT | `/groups/{id}` | `groups.manage` | `{ name, parentDistinguishedName, description, memberDistinguishedNames }` өрістерінің кез келгені; өткізіп жіберілген өрістер өзгеріссіз қалады; мүшелер берілген жағдайда толықтай ауыстырылады |
| DELETE | `/groups/{id}` | `groups.manage` | `204` |

```json
{ "id": "…", "name": "axia-admins", "distinguishedName": "cn=axia-admins,ou=groups,dc=example,dc=org",
  "parentDistinguishedName": "ou=groups,dc=example,dc=org", "description": "…", "members": [ "…" ] }
```

### Ұйымдық бөлімшелер

| Әдіс | Жол | Рұқсат | |
| --- | --- | --- | --- |
| GET | `/organizational-units` | `orgunits.read` | Беттелген; `filter` атауы, DN, сипаттамасы бойынша |
| GET | `/organizational-units/{id}` | `orgunits.read` | |
| POST | `/organizational-units` | `orgunits.manage` | `{ name, parentDistinguishedName, description }` → `201` |
| PUT | `/organizational-units/{id}` | `orgunits.manage` | Сол өрістердің кез келгені; атауын немесе ата-аналық бөлімшені өзгерту атын өзгертеді/басқа орынға жылжытады |
| DELETE | `/organizational-units/{id}` | `orgunits.manage` | `204`; бос болмаса `409` |

### Компьютерлер

| Әдіс | Жол | Рұқсат | |
| --- | --- | --- | --- |
| GET | `/computers` | `computers.read` | Беттелген; `filter` атауы, DN, сипаттамасы, DNS атауы, ОЖ бойынша |
| GET | `/computers/{id}` | `computers.read` | |
| POST | `/computers` | `computers.manage` | `{ name, parentDistinguishedName, description, dnsHostName }` → `201` |
| PUT | `/computers/{id}` | `computers.manage` | `{ name, parentDistinguishedName, description, dnsHostName, enabled }` өрістерінің кез келгені |
| DELETE | `/computers/{id}` | `computers.manage` | `204`; доменге қосылған машинаның сенімін жояды |

```json
{ "id": "…", "name": "ALA-WS-00001", "distinguishedName": "…", "parentDistinguishedName": "…",
  "description": "…", "dnsHostName": "ala-ws-00001.example.org",
  "operatingSystem": "Windows 11 Enterprise", "operatingSystemVersion": "10.0 (22631)", "enabled": true }
```

`userAccountControl` атрибуты жоқ жазбалар (RFC 4519 `device`) үшін `enabled` мәні `null` болады.

### Каталогтар

| Әдіс | Жол | Рұқсат | |
| --- | --- | --- | --- |
| GET | `/providers/selectable` | anon, жиілігі шектелген | Белсенді каталогтардың `[{ id, name }]` тізімі |
| GET | `/providers` | `providers.manage` | Барлығы |
| GET | `/providers/{id}` | `providers.manage` | |
| POST | `/providers` | `providers.manage` | → `201` |
| PUT | `/providers/{id}` | `providers.manage` | |
| DELETE | `/providers/{id}` | `providers.manage` | `204` |

Жасау/жаңарту сұрауының денесі:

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

`adminPassword` тек жазуға арналған және ешқашан қайтарылмайды. Жаңарту кезінде сақталған құпиясөзді қалдыру үшін оны өткізіп жіберіңіз, бірақ хост, порт немесе резервтік хосттар өзгертілгенде оны көрсету міндетті.

### Рөл сәйкестендірулері және рөлдер

| Әдіс | Жол | Рұқсат | |
| --- | --- | --- | --- |
| GET | `/role-mappings` | `roles.manage` | `[{ id, providerId, groupName, roleName, priority, identifiesGroupByNameOnly }]` |
| GET | `/role-mappings/{id}` | `roles.manage` | |
| POST | `/role-mappings` | `roles.manage` | `{ providerId?, groupName (DN), roleName, priority }` → `201` |
| PUT | `/role-mappings/{id}` | `roles.manage` | сол дене |
| DELETE | `/role-mappings/{id}` | `roles.manage` | `204` |
| GET | `/roles` | `roles.manage` | `{ permissions: [...all], roles: [{ roleName, permissions, isEditable }] }` |
| PUT | `/roles/{roleName}/permissions` | `roles.manage` | `{ permissions: [...] }`: рөлдің рұқсаттар жиынтығын ауыстырады |

### Сұрау жиілігінің шектері

| Әдіс | Жол | Рұқсат | |
| --- | --- | --- | --- |
| GET | `/rate-limit-settings` | `ratelimits.manage` | `[{ id, policyName, permitLimit, windowSeconds, queueLimit, enabled }]` |
| GET | `/rate-limit-settings/{policyName}` | `ratelimits.manage` | |
| PUT | `/rate-limit-settings/{policyName}` | `ratelimits.manage` | `{ permitLimit ≥ 1, windowSeconds ≥ 1, queueLimit ≥ 0, enabled }` |

### Аудит

| Әдіс | Жол | Рұқсат | |
| --- | --- | --- | --- |
| GET | `/audit-events` | `audit.read` | Беттелген, ең жаңалары алдымен: `{ id, eventType, objectId, objectDn, actor, action, success, details, timestamp }` |

## Скриптинг мысалдары

Барлық компьютерлерді бет бойынша алу:

```bash
token=""; while :; do
  page=$(curl -s -H "Authorization: Bearer $TOKEN" \
    "http://localhost:5063/api/v1/computers?pageSize=200${token:+&pageToken=$token}")
  echo "$page" | jq -r '.items[].name'
  [ "$(echo "$page" | jq -r .hasMore)" = "true" ] || break
  token=$(echo "$page" | jq -r .pageToken)
done
```

Жаппай пакетті кезекке қою және оның аяқталуын күту:

```bash
job=$(curl -s -X POST http://localhost:5063/api/v1/users/bulk \
  -H "Authorization: Bearer $TOKEN" -H 'Content-Type: application/json' \
  -d @batch.json | jq -r .jobId)

until state=$(curl -s -H "Authorization: Bearer $TOKEN" \
        http://localhost:5063/api/v1/users/bulk/status/$job | jq -r .state);
      [ "$state" = completed ] || [ "$state" = failed ]; do sleep 2; done
```

Компьютерді өшіру:

```bash
curl -s -X PUT http://localhost:5063/api/v1/computers/$ID \
  -H "Authorization: Bearer $TOKEN" -H 'Content-Type: application/json' \
  -d '{"enabled": false}'
```
