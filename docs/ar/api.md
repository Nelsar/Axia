---
title: "واجهة REST API"
parent: "العربية"
nav_order: 10
lang: ar
dir: rtl
description: >-
  واجهة REST API في Nelsar.Axia لـ Active Directory وLDAP: المصادقة، والترويسات، وترقيم الصفحات، والأخطاء، وكل نقطة نهاية.
---

# واجهة REST API

تقع جميع نقاط النهاية تحت `/api/v1`. الطلبات والاستجابات بصيغة JSON مع أسماء خصائص بنمط camelCase.
في بيئة التطوير، يتوفر وصف OpenAPI وواجهة Swagger UI على المسار `/swagger`؛ وهي مولّدة من الشيفرة البرمجية، لذا فهي تطابقها دائمًا.

## الاصطلاحات

### المصادقة

سجّل الدخول، ثم أرسل الرمز المميّز بصفته bearer token:

```bash
TOKEN=$(curl -s -X POST http://localhost:5063/api/v1/auth/login \
  -H 'Content-Type: application/json' \
  -d '{"email":"admin.demo","password":"Axia-Demo-1"}' | jq -r .token)

curl -s http://localhost:5063/api/v1/users/search?filter=petrov \
  -H "Authorization: Bearer $TOKEN"
```

تستمر صلاحية الرموز المميّزة لمدة `Jwt:ExpiresInMinutes` (60 دقيقة). لا توجد آلية تجديد؛ سجّل الدخول مجددًا عند ظهور `401`.

### الترويسات

| الترويسة | الاتجاه | الغرض |
| --- | --- | --- |
| `Authorization: Bearer <token>` | طلب | كل نقطة نهاية باستثناء تسجيل الدخول، والتسجيل الذاتي، و`providers/selectable`. |
| `X-LDAP-Provider-Id: <id>` | طلب | أي دليل. عند تسجيل الدخول: أين يتم التحقق من كلمة المرور. بعد ذلك: اختياري، ويجب أن يطابق الدليل الذي صدر الرمز المميّز له. |
| `Accept-Language: ru` | طلب | لغة الرسائل في الاستجابات: `en`، `ru`، `kk`، `de`، `es`، `fr`، `zh`، `ar`، `he`. |
| `X-Correlation-ID` | طلب واستجابة | معرّف الطلب. يُعاد إرساله في كل استجابة؛ وإذا أرسلت معرّفًا (قصيرًا، أبجديًا رقميًا)، فسيُستخدم. أرفقه عند الإبلاغ عن مشكلة؛ فكل سطر سجل خاص بالطلب يحمله. |
| `Cache-Control: no-store`، `X-Content-Type-Options: nosniff`، `X-Frame-Options: DENY`، `Referrer-Policy: no-referrer`، `Content-Security-Policy: default-src 'none'; frame-ancestors 'none'` | استجابة | في كل استجابة، بما في ذلك الأخطاء وحالات الرفض: لا يُسمح بتخزين أي شيء يجيب به API مؤقتًا أو استنتاجه أو تأطيره أو عرضه. لا توجد ترويسة `Server`. |
| `Retry-After` | استجابة | عند `429` و`503`: عدد الثواني حتى يتم قبول الطلب. |

### ترقيم الصفحات

تقبل نقاط نهاية القوائم للمجموعات والوحدات التنظيمية وأجهزة الكمبيوتر والبحث عن المستخدمين وسجل التدقيق ما يلي:

| معامل الاستعلام | القيمة الافتراضية | |
| --- | --- | --- |
| `filter` | — | نص حر؛ راجع كل نقطة نهاية |
| `pageSize` | `50` | 1–200؛ خارج هذا النطاق يُرجع `400` |
| `pageToken` | — | من قيمة `pageToken` في الصفحة السابقة |

وتُجيب بـ:

```json
{
  "items": [ … ],
  "pageSize": 200,
  "pageToken": "MjAw",
  "hasMore": true,
  "isComplete": true
}
```

- واصل إرسال الطلبات باستخدام `pageToken` المُرجَع حتى تصبح `hasMore` مساوية لـ `false`.
- الرمز المميّز مبهم (وهو حاليًا إزاحة). قد تؤدي الإدخالات المضافة أو المحذوفة بين الصفحات إلى إزاحة النتائج.
- تعني `isComplete: false` أن الدليل أوقف القراءة الأساسية في منتصف الطريق (بسبب حدّ من الخادم أو انقطاع الاتصال): العناصر حقيقية، لكن المجموعة لا تمثل الدليل بأكمله.

نقطة النهاية `GET /api/v1/users` هي الاستثناء: الدليل بأكمله دفعة واحدة، `{ "items": [...], "isComplete": true }`.

### المعرّفات

يمتلك المستخدمون والمجموعات والوحدات التنظيمية وأجهزة الكمبيوتر معرّف GUID باسم `id` يُشتق من الإدخال ولا يُخزَّن. يتغيّر هذا المعرّف عند إعادة تسمية الإدخال أو نقله؛ ويُرجع المعرّف القديم `404`.

### الأخطاء

تحمل الأخطاء جسم JSON يحتوي على حقل `message` مقروء بشريًا، بلغة الطلب:

```json
{ "message": "The directory rejected the creation of the entry." }
```

أما إخفاقات ربط النموذج (نقص حقل مطلوب، أو نوع غير صحيح) فتستخدم تفاصيل مشكلة التحقق القياسية في ASP.NET Core (`errors` لكل حقل) بدلًا من ذلك.

| الحالة | المعنى |
| --- | --- |
| `400` | إدخال غير صالح: فشل التحقق، أو DN أو عنوان غير سليم الصيغة، أو معرّف دليل غير معروف، أو دفعة فارغة. |
| `401` | غير مسجّل الدخول، أو انتهت صلاحية الرمز المميّز أو كان غير صالح، أو كلمة مرور خاطئة عند تسجيل الدخول. |
| `403` | مسجّل الدخول، لكنه يفتقر إلى الصلاحية، أو أن الهدف محمي. لا يذكر أي صلاحية هي المفقودة. |
| `404` | لا يوجد مثل هذا الإدخال (أو أن المعرّف أصبح قديمًا بعد إعادة التسمية). |
| `409` | تعارض مع حالة الدليل: موجود مسبقًا، أو الوحدة غير فارغة، أو العنوان قيد الاستخدام. |
| `429` | تجاوز حد المعدل. يوضح `Retry-After` متى تُفتح النافذة مجددًا. |
| `501` | غير مدعوم من هذا الموفّر (المجموعات على `ActiveDirectory`). |
| `502` | الدليل: تعذّر الوصول إليه، أو تهيئته غير صحيحة، أو رفض العملية. |
| `503` | قائمة انتظار المهام المجمعة ممتلئة. لم يُضف شيء إلى قائمة الانتظار؛ يوضح `Retry-After` متى تعيد إرساله. |
| `500` | أي شيء آخر؛ الرسالة عامة والتفاصيل موجودة في السجل تحت معرّف الارتباط. |

لا تذكر الرسائل اسم أي حساب أبدًا؛ ويتم تسجيلها في السجل أيضًا.

## نقاط النهاية

الصلاحية بين قوسين. *anon* = لا يلزم رمز مميّز.

### المصادقة

| الطريقة | المسار | | |
| --- | --- | --- | --- |
| POST | `/auth/login` | anon، خاضع لحد المعدل | تسجيل الدخول. |
| POST | `/auth/register` | anon، خاضع لحد المعدل؛ معطّل ما لم يُفعَّل `Auth:AllowSelfRegistration` | إنشاء حساب. |
| GET | `/me/permissions` | مسجّل الدخول | صلاحيات المُستدعي. |

`POST /auth/login`

```json
// الطلب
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

يقبل الحقل `email` أي اسم دخول. يُرجع `401` عند خطأ اسم الدخول أو كلمة المرور، دون تحديد أيهما.

`POST /auth/register`: `{ "email", "name", "password" }` ← `201` مع بيانات المستخدم.

### المستخدمون

| الطريقة | المسار | الصلاحية | |
| --- | --- | --- | --- |
| GET | `/users` | `users.list` | الجميع؛ `{ items, isComplete }` |
| GET | `/users/search` | `users.read` | مرقّم بالصفحات؛ يُطابَق `filter` مع البريد، والأسماء، و`uid`، و`sAMAccountName`، و`UPN` |
| GET | `/users/{id}` | `users.read` | مستخدم واحد |
| GET | `/users/{id}/attributes` | `users.read` | `{ id, dn, attributes: [{ name, values, isBinary, isRedacted }] }` |
| POST | `/users` | `users.create` | `{ email, name, password }` ← `201` |
| PUT | `/users/{id}` | `users.update` | `{ name, email?, password? }` ← `200` |
| DELETE | `/users/{id}` | `users.delete` | `204` |
| POST | `/users/bulk/sync` | `users.bulk` (+ إنشاء/تحديث) | مصفوفة صفوف ← `207` مع نتائج لكل صف |
| POST | `/users/bulk` | `users.bulk` (+ إنشاء/تحديث) | مصفوفة صفوف ← `202 { jobId }` |
| GET | `/users/bulk/status/{jobId}` | `users.bulk` | حالة المهمة؛ `404` إذا كانت غير معروفة (أو فُقدت بسبب إعادة التشغيل) |
| POST | `/users/generate` | `users.generate` | مولّد أسماء الدخول |

المستخدم:

```json
{ "id": "…", "email": "…", "username": "…", "name": "…", "role": "User", "dn": "…", "groups": [ "…" ] }
```

صف العملية المجمعة: `{ "operation": "create" | "update", "email", "name", "password"?, "newEmail"? }`.
استجابة العملية المجمعة:

```json
{
  "jobId": "…", "state": "completed",
  "completedCount": 2, "failedCount": 1, "errorMessage": null,
  "items": [ { "email": "…", "status": "completed" | "failed", "message": "…", "user": { … } } ]
}
```

طلب المولّد: `{ pattern?, rawText?, regexPattern?, usernameTemplate?, transliterate, checkConflicts, maxItems }`.
الاستجابة: `{ items: [...], count, details?: [{ value, exists }] }`. راجع
[الميزات ← مولّد أسماء الدخول](features.md#login-generator).

### المجموعات

| الطريقة | المسار | الصلاحية | |
| --- | --- | --- | --- |
| GET | `/groups` | `groups.read` | مرقّم بالصفحات؛ `filter` على الاسم، وDN، والوصف |
| GET | `/groups/{id}` | `groups.read` | |
| POST | `/groups` | `groups.manage` | `{ name, parentDistinguishedName, description, memberDistinguishedNames: [...] }` ← `201` |
| PUT | `/groups/{id}` | `groups.manage` | أي من `{ name, parentDistinguishedName, description, memberDistinguishedNames }`؛ الحقول المحذوفة تبقى دون تغيير؛ يُستبدل الأعضاء بالكامل عند تمريرهم |
| DELETE | `/groups/{id}` | `groups.manage` | `204` |

```json
{ "id": "…", "name": "axia-admins", "distinguishedName": "cn=axia-admins,ou=groups,dc=example,dc=org",
  "parentDistinguishedName": "ou=groups,dc=example,dc=org", "description": "…", "members": [ "…" ] }
```

### الوحدات التنظيمية

| الطريقة | المسار | الصلاحية | |
| --- | --- | --- | --- |
| GET | `/organizational-units` | `orgunits.read` | مرقّم بالصفحات؛ `filter` على الاسم، وDN، والوصف |
| GET | `/organizational-units/{id}` | `orgunits.read` | |
| POST | `/organizational-units` | `orgunits.manage` | `{ name, parentDistinguishedName, description }` ← `201` |
| PUT | `/organizational-units/{id}` | `orgunits.manage` | أي من الحقول نفسها؛ تغيير الاسم أو الأصل يعيد التسمية أو ينقل الوحدة |
| DELETE | `/organizational-units/{id}` | `orgunits.manage` | `204`؛ `409` إذا لم تكن فارغة |

### أجهزة الكمبيوتر

| الطريقة | المسار | الصلاحية | |
| --- | --- | --- | --- |
| GET | `/computers` | `computers.read` | مرقّم بالصفحات؛ `filter` على الاسم، وDN، والوصف، واسم DNS، ونظام التشغيل |
| GET | `/computers/{id}` | `computers.read` | |
| POST | `/computers` | `computers.manage` | `{ name, parentDistinguishedName, description, dnsHostName }` ← `201` |
| PUT | `/computers/{id}` | `computers.manage` | أي من `{ name, parentDistinguishedName, description, dnsHostName, enabled }` |
| DELETE | `/computers/{id}` | `computers.manage` | `204`؛ يلغي ثقة الجهاز المنضم |

```json
{ "id": "…", "name": "ALA-WS-00001", "distinguishedName": "…", "parentDistinguishedName": "…",
  "description": "…", "dnsHostName": "ala-ws-00001.example.org",
  "operatingSystem": "Windows 11 Enterprise", "operatingSystemVersion": "10.0 (22631)", "enabled": true }
```

تكون قيمة `enabled` مساوية لـ `null` للإدخالات التي لا تحتوي على `userAccountControl` (كائن `device` وفق RFC 4519).

### الأدلة

| الطريقة | المسار | الصلاحية | |
| --- | --- | --- | --- |
| GET | `/providers/selectable` | anon، خاضع لحد المعدل | `[{ id, name }]` للأدلة النشطة |
| GET | `/providers` | `providers.manage` | الكل |
| GET | `/providers/{id}` | `providers.manage` | |
| POST | `/providers` | `providers.manage` | ← `201` |
| PUT | `/providers/{id}` | `providers.manage` | |
| DELETE | `/providers/{id}` | `providers.manage` | `204` |

جسم الإنشاء/التحديث:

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

الحقل `adminPassword` للكتابة فقط ولا يُرجَع أبدًا. عند التحديث، احذفه للإبقاء على كلمة المرور المخزّنة، باستثناء أن تغيير المضيف أو المنفذ أو مضيفي تجاوز الفشل يتطلبه.

### تعيينات الأدوار والأدوار

| الطريقة | المسار | الصلاحية | |
| --- | --- | --- | --- |
| GET | `/role-mappings` | `roles.manage` | `[{ id, providerId, groupName, roleName, priority, identifiesGroupByNameOnly }]` |
| GET | `/role-mappings/{id}` | `roles.manage` | |
| POST | `/role-mappings` | `roles.manage` | `{ providerId?, groupName (DN), roleName, priority }` ← `201` |
| PUT | `/role-mappings/{id}` | `roles.manage` | الجسم نفسه |
| DELETE | `/role-mappings/{id}` | `roles.manage` | `204` |
| GET | `/roles` | `roles.manage` | `{ permissions: [...all], roles: [{ roleName, permissions, isEditable }] }` |
| PUT | `/roles/{roleName}/permissions` | `roles.manage` | `{ permissions: [...] }`: يستبدل مجموعة صلاحيات الدور |

### حدود المعدل

| الطريقة | المسار | الصلاحية | |
| --- | --- | --- | --- |
| GET | `/rate-limit-settings` | `ratelimits.manage` | `[{ id, policyName, permitLimit, windowSeconds, queueLimit, enabled }]` |
| GET | `/rate-limit-settings/{policyName}` | `ratelimits.manage` | |
| PUT | `/rate-limit-settings/{policyName}` | `ratelimits.manage` | `{ permitLimit ≥ 1, windowSeconds ≥ 1, queueLimit ≥ 0, enabled }` |

### التدقيق

| الطريقة | المسار | الصلاحية | |
| --- | --- | --- | --- |
| GET | `/audit-events` | `audit.read` | مرقّم بالصفحات، الأحدث أولًا: `{ id, eventType, objectId, objectDn, actor, action, success, details, timestamp }` |

## أمثلة على البرمجة النصية

التنقل عبر صفحات كل جهاز كمبيوتر:

```bash
token=""; while :; do
  page=$(curl -s -H "Authorization: Bearer $TOKEN" \
    "http://localhost:5063/api/v1/computers?pageSize=200${token:+&pageToken=$token}")
  echo "$page" | jq -r '.items[].name'
  [ "$(echo "$page" | jq -r .hasMore)" = "true" ] || break
  token=$(echo "$page" | jq -r .pageToken)
done
```

إضافة دفعة مجمعة إلى قائمة الانتظار والانتظار حتى تكتمل:

```bash
job=$(curl -s -X POST http://localhost:5063/api/v1/users/bulk \
  -H "Authorization: Bearer $TOKEN" -H 'Content-Type: application/json' \
  -d @batch.json | jq -r .jobId)

until state=$(curl -s -H "Authorization: Bearer $TOKEN" \
        http://localhost:5063/api/v1/users/bulk/status/$job | jq -r .state);
      [ "$state" = completed ] || [ "$state" = failed ]; do sleep 2; done
```

تعطيل جهاز كمبيوتر:

```bash
curl -s -X PUT http://localhost:5063/api/v1/computers/$ID \
  -H "Authorization: Bearer $TOKEN" -H 'Content-Type: application/json' \
  -d '{"enabled": false}'
```
