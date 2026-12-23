---
title: "REST API"
parent: "עברית"
nav_order: 10
lang: he
dir: rtl
description: >-
  ממשק ה-REST API של Nelsar.Axia עבור Active Directory ו-LDAP: אימות, כותרות, דפדוף (paging),
  שגיאות וכל נקודת קצה.
---

# REST API

כל נקודות הקצה (endpoints) נמצאות תחת `/api/v1`. הבקשות והתגובות הן בפורמט JSON עם שמות מאפיינים ב-camelCase.
בסביבת Development, תיאור ה-OpenAPI וממשק ה-Swagger UI נמצאים בנתיב `/swagger`; הם נוצרים ישירות
מהקוד, כך שהם תמיד תואמים לו.

## מוסכמות

### אימות

התחברו, ולאחר מכן שלחו את האסימון (token) כ-bearer token:

```bash
TOKEN=$(curl -s -X POST http://localhost:5063/api/v1/auth/login \
  -H 'Content-Type: application/json' \
  -d '{"email":"admin.demo","password":"Axia-Demo-1"}' | jq -r .token)

curl -s http://localhost:5063/api/v1/users/search?filter=petrov \
  -H "Authorization: Bearer $TOKEN"
```

תוקף האסימונים הוא `Jwt:ExpiresInMinutes` (60). אין מנגנון רענון (refresh); בעת קבלת `401` יש להתחבר מחדש.

### כותרות (Headers)

| כותרת | כיוון | מטרה |
| --- | --- | --- |
| `Authorization: Bearer <token>` | בקשה | כל נקודת קצה למעט התחברות, הרשמה ו-`providers/selectable`. |
| `X-LDAP-Provider-Id: <id>` | בקשה | איזו ספרייה. בהתחברות: היכן לבדוק את הסיסמה. לאחר מכן: אופציונלי, וחייב להתאים לספרייה שעבורה הונפק האסימון. |
| `Accept-Language: ru` | בקשה | שפת ההודעות בתגובות: `en`, `ru`, `kk`, `de`, `es`, `fr`, `zh`, `ar`, `he`. |
| `X-Correlation-ID` | בקשה ותגובה | מזהה בקשה. מוחזר בכל תגובה; אם תשלחו מזהה (קצר, אלפאנומרי), המערכת תשתמש בו. ציינו אותו בעת דיווח על תקלה; כל שורת לוג של הבקשה נושאת אותו. |
| `Cache-Control: no-store`, `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy: no-referrer`, `Content-Security-Policy: default-src 'none'; frame-ancestors 'none'` | תגובה | בכל תגובה, כולל שגיאות וסירובים: דבר ממה שה-API מחזיר אינו מיועד לשמירה במטמון (cache), לזיהוי תוכן (sniffing), להצגה במסגרת (frame) או לרינדור. אין כותרת `Server`. |
| `Retry-After` | תגובה | ב-`429` וב-`503`: מספר השניות עד שהבקשה תתקבל. |

### דפדוף (Paging)

נקודות הקצה של רשימות עבור קבוצות, יחידות ארגוניות, מחשבים, חיפוש משתמשים ויומן הביקורת מקבלות:

| פרמטר שאילתה | ברירת מחדל | |
| --- | --- | --- |
| `filter` | — | טקסט חופשי; ראו פירוט בכל נקודת קצה |
| `pageSize` | `50` | 1–200; ערך מחוץ לטווח זה מחזיר `400` |
| `pageToken` | — | מתוך `pageToken` של העמוד הקודם |

ומחזירות:

```json
{
  "items": [ … ],
  "pageSize": 200,
  "pageToken": "MjAw",
  "hasMore": true,
  "isComplete": true
}
```

- המשיכו לשלוח בקשות עם ה-`pageToken` שהוחזר עד ש-`hasMore` יהיה `false`.
- האסימון הוא אטום (opaque — כיום היסט/offset). רשומות שמתווספות או נמחקות בין עמודים עלולות להזיז תוצאות.
- `isComplete: false` פירושו שהספרייה עצרה את הקריאה הפנימית באמצע (מגבלת שרת או
  חיבור שנותק): הפריטים אמיתיים, אך הקבוצה אינה הספרייה כולה.

`GET /api/v1/users` הוא היוצא מן הכלל: מחזיר את כל הספרייה בבת אחת, `{ "items": [...], "isComplete": true }`.

### מזהים (IDs)

למשתמשים, לקבוצות, ליחידות ארגוניות ולמחשבים יש `id` מסוג GUID הנגזר מהרשומה, ואינו נשמר במסד. הוא משתנה
כאשר הרשומה משנה שם או מועברת; מזהה מיושן יקבל `404`.

### שגיאות

שגיאות נושאות גוף JSON עם שדה `message` קריא לאדם, בשפת הבקשה:

```json
{ "message": "The directory rejected the creation of the entry." }
```

כשלי קישור מודל (model-binding — שדה נדרש חסר, סוג שגוי) משתמשים במקום זאת במבנה הסטנדרטי של ASP.NET Core
לפירוט בעיות אימות (`errors` לכל שדה).

| קוד מצב | משמעות |
| --- | --- |
| `400` | קלט לא תקין: שגיאת אימות (validation), DN או כתובת פגומים, מזהה ספרייה לא ידוע, אצווה (batch) ריקה. |
| `401` | לא מחובר, אסימון שפג תוקפו או אינו תקין, או סיסמה שגויה בהתחברות. |
| `403` | מחובר, אך חסרה ההרשאה המתאימה, או שהיעד מוגן. אינו מציין איזו הרשאה חסרה. |
| `404` | אין רשומה כזו (או שהמזהה התיישן לאחר שינוי שם). |
| `409` | התנגשות עם מצב הספרייה: כבר קיים, יחידה ארגונית שאינה ריקה, כתובת בשימוש. |
| `429` | הגבלת קצב (rate limit). הכותרת `Retry-After` מציינת מתי החלון ייפתח מחדש. |
| `501` | לא נתמך על ידי ספק זה (קבוצות על גבי `ActiveDirectory`). |
| `502` | הספרייה: לא זמינה, מוגדרת באופן שגוי, או שסירבה לפעולה. |
| `503` | תור עבודות האצווה (bulk job queue) מלא. דבר לא הוכנס לתור; `Retry-After` מציין מתי לשלוח שוב. |
| `500` | כל דבר אחר; ההודעה כללית והפירוט נמצא בלוג תחת מזהה המתאם (correlation id). |

ההודעות לעולם אינן מציינות שם של חשבון; הן נרשמות גם בלוג.

## נקודות קצה (Endpoints)

הרשאה בסוגריים. *anon* = אין צורך באסימון.

### אימות (Auth)

| שיטה | נתיב | | |
| --- | --- | --- | --- |
| POST | `/auth/login` | anon, מוגבל קצב | התחברות. |
| POST | `/auth/register` | anon, מוגבל קצב; כבוי אלא אם `Auth:AllowSelfRegistration` מופעל | יצירת חשבון. |
| GET | `/me/permissions` | מחובר | ההרשאות של המשתמש הקורא. |

`POST /auth/login`

```json
// בקשה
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

`email` מקבל כל שם התחברות (login). מוחזר `401` על שם התחברות או סיסמה שגויים, מבלי לציין איזה מהם.

`POST /auth/register`: `{ "email", "name", "password" }` → `201` עם פרטי המשתמש.

### משתמשים

| שיטה | נתיב | הרשאה | |
| --- | --- | --- | --- |
| GET | `/users` | `users.list` | כולם; `{ items, isComplete }` |
| GET | `/users/search` | `users.read` | מדופדף; `filter` מותאם מול mail, שמות, uid, sAMAccountName, UPN |
| GET | `/users/{id}` | `users.read` | משתמש אחד |
| GET | `/users/{id}/attributes` | `users.read` | `{ id, dn, attributes: [{ name, values, isBinary, isRedacted }] }` |
| POST | `/users` | `users.create` | `{ email, name, password }` → `201` |
| PUT | `/users/{id}` | `users.update` | `{ name, email?, password? }` → `200` |
| DELETE | `/users/{id}` | `users.delete` | `204` |
| POST | `/users/bulk/sync` | `users.bulk` (+ create/update) | מערך שורות → `207` עם תוצאות לכל שורה |
| POST | `/users/bulk` | `users.bulk` (+ create/update) | מערך שורות → `202 { jobId }` |
| GET | `/users/bulk/status/{jobId}` | `users.bulk` | מצב העבודה; `404` אם לא ידוע (או אבד עקב הפעלה מחדש) |
| POST | `/users/generate` | `users.generate` | מחולל שמות משתמש |

משתמש:

```json
{ "id": "…", "email": "…", "username": "…", "name": "…", "role": "User", "dn": "…", "groups": [ "…" ] }
```

שורת אצווה (Bulk row): `{ "operation": "create" | "update", "email", "name", "password"?, "newEmail"? }`.
תגובת אצווה (Bulk response):

```json
{
  "jobId": "…", "state": "completed",
  "completedCount": 2, "failedCount": 1, "errorMessage": null,
  "items": [ { "email": "…", "status": "completed" | "failed", "message": "…", "user": { … } } ]
}
```

בקשת מחולל: `{ pattern?, rawText?, regexPattern?, usernameTemplate?, transliterate, checkConflicts, maxItems }`.
תגובה: `{ items: [...], count, details?: [{ value, exists }] }`. ראו
[תכונות ← מחולל שמות המשתמש](features.md#login-generator).

### קבוצות

| שיטה | נתיב | הרשאה | |
| --- | --- | --- | --- |
| GET | `/groups` | `groups.read` | מדופדף; `filter` לפי שם, DN, תיאור |
| GET | `/groups/{id}` | `groups.read` | |
| POST | `/groups` | `groups.manage` | `{ name, parentDistinguishedName, description, memberDistinguishedNames: [...] }` → `201` |
| PUT | `/groups/{id}` | `groups.manage` | כל שילוב של `{ name, parentDistinguishedName, description, memberDistinguishedNames }`; שדות שהושמטו אינם משתנים; רשימת החברים מוחלפת במלואה כאשר היא מסופקת |
| DELETE | `/groups/{id}` | `groups.manage` | `204` |

```json
{ "id": "…", "name": "axia-admins", "distinguishedName": "cn=axia-admins,ou=groups,dc=example,dc=org",
  "parentDistinguishedName": "ou=groups,dc=example,dc=org", "description": "…", "members": [ "…" ] }
```

### יחידות ארגוניות

| שיטה | נתיב | הרשאה | |
| --- | --- | --- | --- |
| GET | `/organizational-units` | `orgunits.read` | מדופדף; `filter` לפי שם, DN, תיאור |
| GET | `/organizational-units/{id}` | `orgunits.read` | |
| POST | `/organizational-units` | `orgunits.manage` | `{ name, parentDistinguishedName, description }` → `201` |
| PUT | `/organizational-units/{id}` | `orgunits.manage` | כל שילוב של אותם שדות; שינוי שם או הורה משנה שם/מעביר מיקום |
| DELETE | `/organizational-units/{id}` | `orgunits.manage` | `204`; `409` אם אינה ריקה |

### מחשבים

| שיטה | נתיב | הרשאה | |
| --- | --- | --- | --- |
| GET | `/computers` | `computers.read` | מדופדף; `filter` לפי שם, DN, תיאור, שם DNS, מערכת הפעלה |
| GET | `/computers/{id}` | `computers.read` | |
| POST | `/computers` | `computers.manage` | `{ name, parentDistinguishedName, description, dnsHostName }` → `201` |
| PUT | `/computers/{id}` | `computers.manage` | כל שילוב של `{ name, parentDistinguishedName, description, dnsHostName, enabled }` |
| DELETE | `/computers/{id}` | `computers.manage` | `204`; מבטל את האמון (trust) של מכונה מצורפת לדומיין |

```json
{ "id": "…", "name": "ALA-WS-00001", "distinguishedName": "…", "parentDistinguishedName": "…",
  "description": "…", "dnsHostName": "ala-ws-00001.example.org",
  "operatingSystem": "Windows 11 Enterprise", "operatingSystemVersion": "10.0 (22631)", "enabled": true }
```

`enabled` הוא `null` עבור רשומות שאין להן `userAccountControl` (RFC 4519 `device`).

### ספריות

| שיטה | נתיב | הרשאה | |
| --- | --- | --- | --- |
| GET | `/providers/selectable` | anon, מוגבל קצב | `[{ id, name }]` של ספריות פעילות |
| GET | `/providers` | `providers.manage` | הכול |
| GET | `/providers/{id}` | `providers.manage` | |
| POST | `/providers` | `providers.manage` | → `201` |
| PUT | `/providers/{id}` | `providers.manage` | |
| DELETE | `/providers/{id}` | `providers.manage` | `204` |

גוף בקשה ליצירה/עדכון:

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

`adminPassword` מיועד לכתיבה בלבד ואינו מוחזר לעולם. בעדכון, השמיטו אותו כדי לשמור על הסיסמה השמורה,
למעט במקרה של שינוי host, port או שרתי failover שדורש לציין אותו מחדש.

### מיפויי תפקידים ותפקידים

| שיטה | נתיב | הרשאה | |
| --- | --- | --- | --- |
| GET | `/role-mappings` | `roles.manage` | `[{ id, providerId, groupName, roleName, priority, identifiesGroupByNameOnly }]` |
| GET | `/role-mappings/{id}` | `roles.manage` | |
| POST | `/role-mappings` | `roles.manage` | `{ providerId?, groupName (DN), roleName, priority }` → `201` |
| PUT | `/role-mappings/{id}` | `roles.manage` | אותו גוף בקשה |
| DELETE | `/role-mappings/{id}` | `roles.manage` | `204` |
| GET | `/roles` | `roles.manage` | `{ permissions: [...all], roles: [{ roleName, permissions, isEditable }] }` |
| PUT | `/roles/{roleName}/permissions` | `roles.manage` | `{ permissions: [...] }`: מחליף את קבוצת ההרשאות של התפקיד |

### הגבלות קצב (Rate limits)

| שיטה | נתיב | הרשאה | |
| --- | --- | --- | --- |
| GET | `/rate-limit-settings` | `ratelimits.manage` | `[{ id, policyName, permitLimit, windowSeconds, queueLimit, enabled }]` |
| GET | `/rate-limit-settings/{policyName}` | `ratelimits.manage` | |
| PUT | `/rate-limit-settings/{policyName}` | `ratelimits.manage` | `{ permitLimit ≥ 1, windowSeconds ≥ 1, queueLimit ≥ 0, enabled }` |

### ביקורת (Audit)

| שיטה | נתיב | הרשאה | |
| --- | --- | --- | --- |
| GET | `/audit-events` | `audit.read` | מדופדף, מהחדש לישן: `{ id, eventType, objectId, objectDn, actor, action, success, details, timestamp }` |

## דוגמאות לסקריפטים

דפדוף בין כל המחשבים:

```bash
token=""; while :; do
  page=$(curl -s -H "Authorization: Bearer $TOKEN" \
    "http://localhost:5063/api/v1/computers?pageSize=200${token:+&pageToken=$token}")
  echo "$page" | jq -r '.items[].name'
  [ "$(echo "$page" | jq -r .hasMore)" = "true" ] || break
  token=$(echo "$page" | jq -r .pageToken)
done
```

הכנסת אצווה (bulk batch) לתור והמתנה לסיומה:

```bash
job=$(curl -s -X POST http://localhost:5063/api/v1/users/bulk \
  -H "Authorization: Bearer $TOKEN" -H 'Content-Type: application/json' \
  -d @batch.json | jq -r .jobId)

until state=$(curl -s -H "Authorization: Bearer $TOKEN" \
        http://localhost:5063/api/v1/users/bulk/status/$job | jq -r .state);
      [ "$state" = completed ] || [ "$state" = failed ]; do sleep 2; done
```

השבתת מחשב:

```bash
curl -s -X PUT http://localhost:5063/api/v1/computers/$ID \
  -H "Authorization: Bearer $TOKEN" -H 'Content-Type: application/json' \
  -d '{"enabled": false}'
```
