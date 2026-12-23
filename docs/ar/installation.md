---
title: "التثبيت"
parent: "العربية"
nav_order: 3
lang: ar
dir: rtl
description: >-
  متطلبات Nelsar.Axia وتبعياته، والطرق الثلاث للحصول على نسخة قيد التشغيل:
  البدء السريع عبر Docker، أو من الشيفرة المصدرية مع دليلك الخاص، أو مع دليل اختبار محلي.
---

# التثبيت

ثلاث طرق للحصول على نسخة قيد التشغيل، من الأسرع إلى الأكثر واقعية:

1. [البدء السريع عبر Docker](#path-1-docker-quick-start): API ووحدة التحكم وOpenLDAP تجريبي، بأمر واحد. للتجربة السريعة.
2. [من الشيفرة المصدرية، مع دليلك الخاص](#path-2-from-source-against-your-directory): يعمل API ووحدة التحكم من شجرة العمل، متجهَين نحو خادم AD أو LDAP متوفر لديك بالفعل.
3. [من الشيفرة المصدرية، مع دليل الاختبار المحلي](#path-3-from-source-against-the-local-test-directory): الطريقة نفسها، ولكن مقابل OpenLDAP مؤقت على نمط AD داخل Docker. لأغراض التطوير.

بيئة الإنتاج لها صفحة منفصلة: [النشر في بيئة الإنتاج](production.md). وعلى Windows يتوفر أيضًا مثبّت MSI يثبّت التطبيق كخدمة بدون Docker: [مثبّت Windows](installation-windows.md).

## المتطلبات

### ما تحتاجه، حسب المسار

| | البدء السريع | من الشيفرة المصدرية | دليل الاختبار المحلي |
| --- | --- | --- | --- |
| Docker Engine مع Compose v2 | **نعم** | — | **نعم** |
| .NET SDK 10 | — | **نعم** | **نعم** |
| Node.js 22 (أو 20.19+) وnpm | — | **نعم** | **نعم** |
| خادم LDAP / AD يمكنك الوصول إليه | — | **نعم** | — (مُرفق) |
| PostgreSQL | — (مُرفق) | **نعم**، أو SQLite، أو المثبّت في `deploy/dev` | — (مُرفق) |
| أدوات عميل OpenLDAP (`ldapsearch`، `ldapadd`) | — | اختياري | اختياري، لتفحّصه |
| Python 3 | — | — | فقط لإعادة توليد بيانات الاختبار |
| `openssl` | — | لتوليد المفاتيح | لتوليد المفاتيح |

الإصدارات التي يُبنى المشروع ويُختبر بها:

| التبعية | الإصدار | ملاحظات |
| --- | --- | --- |
| .NET SDK | 10.0 (10.0.112) | ملف `global.json` غير مثبّت بإصدار محدّد؛ أي حزمة 10.0 SDK تفي بالغرض. |
| ASP.NET Core runtime | 10.0 | لتشغيل نسخة منشورة بدون SDK. |
| Node.js | 22 (يعمل 20.19+) | يتطلب Vite 8 الإصدار 20.19 أو 22.12 وما بعده. يُبنى CI وصورة Docker لوحدة التحكم على Node 22. |
| Docker / Compose | Compose v2 (`docker compose`، وليس `docker-compose`) | |
| صورة OpenLDAP (البدء السريع، التطوير) | `osixia/openldap:1.5.0` | |
| PostgreSQL | 17 (`postgres:17-alpine` في البدء السريع والتطوير وCI) | أي إصدار مدعوم يفي بالغرض. |
| صورة nginx (حاوية وحدة التحكم) | `nginxinc/nginx-unprivileged:1.27-alpine` | |

### نظام التشغيل

- **Linux وmacOS وWindows**: جميعها مناسبة لـ API مع `ProviderType=StandardLdap`.
- **Windows فقط**: `ProviderType=ActiveDirectory`. على أي نظام تشغيل آخر يرفض API البدء بهذا الإعداد. يتعامل `StandardLdap` مع Active Directory بالكفاءة نفسها وهو الخيار الموصى به.

### المكتبات التي يعتمد عليها API

تُستعاد تلقائيًا عبر `dotnet restore`؛ وهي مُدرجة هنا لتعرف ما الذي تشغّله.

| الحزمة | الغرض منها |
| --- | --- |
| `Novell.Directory.Ldap.NETStandard` 3.6 | بروتوكول LDAP لمزوّد `StandardLdap` |
| `System.DirectoryServices` (+ `.AccountManagement`) 10.0 | مزوّد `ActiveDirectory` الخاص بنظام Windows فقط |
| `Npgsql.EntityFrameworkCore.PostgreSQL` 10.0 | قاعدة البيانات، على PostgreSQL |
| `Microsoft.EntityFrameworkCore.Sqlite` 10.0 | قاعدة البيانات، على SQLite |
| `Microsoft.AspNetCore.Authentication.JwtBearer` 10.0 | رموز الحامل (bearer tokens) |
| `MediatR` 12، `FluentValidation` 12 | مسار حالات الاستخدام والتحقق من الصحة |
| `Serilog.AspNetCore` 10، `Serilog.Sinks.Http`، `Serilog.Sinks.Grafana.Loki` | التسجيل المهيكل وشحن السجلات |
| `Swashbuckle.AspNetCore` 6.6 | Swagger UI (في بيئة Development فقط) |

وحدة التحكم: React 19 وTypeScript 7 وVite 8. لا شيء آخر في وقت التشغيل.

### الشبكة

| من | إلى | المنفذ | السبب |
| --- | --- | --- | --- |
| المتصفح | وحدة التحكم | 5500 (التطوير) / 8080 (الحاوية) | واجهة المستخدم |
| المتصفح | API | 5063 (التطوير) | تستدعي وحدة التحكم واجهة API مباشرةً في بيئة التطوير؛ أما في إعداد الحاوية، فيعمل nginx كوكيل لمسار `/api/` بدلًا من ذلك |
| API | الدليل | 636 (LDAPS، الافتراضي)، 389 (StartTLS أو عادي)، 3268/3269 (Global Catalog، للقراءة فقط) | كل عملية |
| API | PostgreSQL | 5432 | حالته الخاصة؛ لا يُستخدم مع SQLite |
| API | Logstash / Loki | حسب الإعدادات | فقط إذا كان شحن السجلات مفعّلًا |

لا يُجري API أي اتصالات صادرة أخرى.

## المسار 1: البدء السريع عبر Docker

لا يحتاج سوى Docker مع Compose v2 ولا شيء آخر.

```bash
git clone https://github.com/Nelsar/Axia.git
cd Axia
docker compose up
```

عند التشغيل الأول تُسحب الصور المنشورة لكلٍ من API ووحدة التحكم من GitHub Container Registry، لمعماريتي amd64 وarm64. أما `docker compose up --build` فيبنيهما من النسخة المحلية بدلًا من ذلك، وهو ما يستغرق بضع دقائق؛ وهو أيضًا ما يحدث عندما لا يكون الإصدار المسمّى في `docker-compose.yml` منشورًا بعد. وعندما يسجّل API عبارة `Now listening on`، افتح <http://localhost:8080>.

كلمة المرور التجريبية لجميع الحسابات هي `Axia-Demo-1`:

| اسم الدخول | الدور |
| --- | --- |
| `admin.demo` | Admin |
| `creator.demo` | UserCreator |
| `editor.demo` | UserEditor |
| `user.demo` | User |

ما يشغّله الأمر `docker compose up` (راجع [`docker-compose.yml`](https://github.com/Nelsar/Axia/blob/main/docker-compose.yml)):

| الخدمة | ما تفعله |
| --- | --- |
| `init` | تعمل قبل الخدمات الأخرى. تُنشئ مرجع تصديق (CA) وشهادة للدليل، ومفتاحي `Jwt__Key` و`Encryption__Key` لواجهة API، وكلمة مرور قاعدة البيانات، داخل وحدات تخزين Docker. لا تُنشئ إلا ما هو مفقود، فتبقى نفسها عبر عمليات إعادة التشغيل. |
| `openldap` | OpenLDAP بالمحتوى التجريبي من [`deploy/quickstart/bootstrap.ldif`](https://github.com/Nelsar/Axia/blob/main/deploy/quickstart/bootstrap.ldif)، عبر LDAPS فقط، وغير منشور على المضيف. |
| `postgres` | PostgreSQL 17، قاعدة بيانات API، في وحدة التخزين `db-data`. غير منشور على المضيف. |
| `api` | واجهة API: `ghcr.io/nelsar/axia-api`، أو شجرة العمل عند استخدام `--build`. تصل إلى الدليل عبر LDAPS وتتحقق من شهادته. |
| `console` | `ghcr.io/nelsar/axia-console`: خادم nginx يقدّم وحدة التحكم المبنية على `127.0.0.1:8080`، ويمرّر `/api/` بالوكالة إلى API. الخدمة الوحيدة المنشورة. |

يمكن تغيير المنفذ عبر `CONSOLE_PORT=9090 docker compose up`، وإصدار الصور عبر `AXIA_VERSION=x.y.z docker compose up`.

الأمر `docker compose down` يوقفها؛ والأمر `docker compose down -v` يحذف أيضًا الدليل وشهاداته والمفاتيح وقاعدة البيانات.

البدء السريع المُعدّ في الإصدار 0.2 أو أقدم كان يحفظ قاعدة بياناته في SQLite، داخل وحدة التخزين `api-data`، التي لم تعد مستخدمة؛ فتبدأ النسخة الجديدة فارغة. يوضّح قسم [الانتقال إلى قاعدة بيانات أخرى](operations.md#moving-to-another-database) كيفية نقل قاعدة البيانات القديمة معك.

لا يمكن الوصول إلى دليل البدء السريع إلا من داخل Docker. لتشغيل API من الشيفرة المصدرية مقابل دليل على جهازك، استخدم المسار 3.

## المسار 2: من الشيفرة المصدرية، مع دليلك الخاص

### 1. الحصول على الشيفرة واستعادة التبعيات

```bash
git clone https://github.com/Nelsar/Axia.git
cd Axia
dotnet restore
npm --prefix frontend ci
```

### 2. إنشاء ملفات الإعدادات

يقرأ API الملف `Nelsar.Axia.Api/appsettings.json`، وفي بيئة Development يقرأ `appsettings.Development.json` فوقه. ولا يوجد أي منهما في المستودع لأن كليهما يحتوي على أسرار. ابدأ من ملفي الأمثلة:

```bash
cp Nelsar.Axia.Api/appsettings.json.example Nelsar.Axia.Api/appsettings.json
cp Nelsar.Axia.Api/appsettings.Development.json.example Nelsar.Axia.Api/appsettings.Development.json
```

### 3. توليد المفتاحين

```bash
openssl rand -base64 48   # Jwt:Key: مفتاح توقيع الرموز، 32 بايت على الأقل
openssl rand -base64 32   # Encryption:Key: مفتاح AES لكلمات مرور الربط المخزّنة
```

ضع الأول تحت `Jwt:Key` والثاني تحت `Encryption:Key`. يرفض API البدء إذا كان أي منهما مفقودًا أو قصيرًا جدًا أو غير سليم التنسيق أو لا يزال يحمل القيمة النموذجية من ملف المثال.

> احتفظ بمفتاح `Encryption:Key` بمجرد دخوله قيد الاستخدام. فكلمات مرور الربط الخاصة بالأدلة المخزّنة في قاعدة البيانات تُشفَّر به؛ وأي مفتاح مختلف يجعل كل واحدة منها غير قابلة للقراءة حتى يُعاد إدخالها.

### 4. توفير قاعدة بيانات له

يشير ملف المثال الخاص ببيئة Development إلى PostgreSQL الموجود في `deploy/dev`، والذي لا يحتاج إلا إلى Docker:

```bash
docker compose -f deploy/dev/docker-compose.ldap.yml up -d --wait postgres
```

لخادم خاص بك، اضبط `ConnectionStrings:DefaultConnection` في `appsettings.Development.json` عليه. وللتشغيل بدون خادم قاعدة بيانات على الإطلاق، استخدم SQLite:

```jsonc
"Database": { "Provider": "Sqlite" },
"ConnectionStrings": { "DefaultConnection": "Data Source=nelsar-axia-dev.db" }
```

يُنشئ API جداوله عند التشغيل الأول. راجع [الإعدادات](configuration.md#database-and-connectionstrings).

### 5. توجيهه نحو دليلك

عدّل قسم `Ldap`. لـ Active Directory عبر LDAPS:

```jsonc
"Ldap": {
  "Server": "dc01.corp.example.com",        // يجب أن يطابق اسمًا في شهادة وحدة تحكم النطاق (DC)
  "Security": "Ldaps",                       // الافتراضي؛ المنفذ 636
  "BaseDn": "DC=corp,DC=example,DC=com",
  "AdminUsername": "svc-axia@corp.example.com",
  "AdminPassword": "…",
  "ProviderType": "StandardLdap"
}
```

لـ OpenLDAP مع StartTLS على المنفذ 389:

```jsonc
"Ldap": {
  "Server": "ldap.example.org",
  "Security": "StartTls",
  "BaseDn": "dc=example,dc=org",
  "AdminUsername": "cn=axia,ou=services,dc=example,dc=org",
  "AdminPassword": "…"
}
```

إذا كانت شهادة الدليل صادرة عن مرجع تصديق داخلي لا يثق به الجهاز، فأضف `"TrustedCaCertificatePath": "/path/to/ca.pem"`. لا يمكن تعطيل التحقق من الشهادة.

كل إعداد مشروح في [مرجع الإعدادات](configuration.md#ldap). وما يحتاج حساب الربط إلى الإذن بفعله مذكور في [الإنتاج ← حساب الربط](production.md#the-bind-account).

### 6. تحديد المسؤولين

لن يبدأ API حتى يتم تعيين مجموعة دليل واحدة على الأقل، مسماة باسمها المميّز الكامل (DN)، إلى دور Admin:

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

دور `Admin` فقط هو المطلوب. استخدم الاسم المميّز (DN) الفعلي للمجموعة؛ يتحقق API من التنسيق، وليس من وجود المجموعة. الاسم المميّز الخاطئ يبدأ العمل بصورة طبيعية ولا يترك لأحد صلاحية إدارته. راجع [استكشاف الأخطاء وإصلاحها](troubleshooting.md#no-role-mapping-grants-the-admin-role).

في OpenLDAP، أدرج أيضًا المجموعات التي يدير أعضاؤها الدليل نفسه، بحيث لا يتمكن من تعديلها إلا Admin في التطبيق (يميز AD هذه المجموعات تلقائيًا):

```jsonc
"DirectoryProtection": { "ProtectedGroups": [ "cn=axia-admins,ou=groups,dc=example,dc=org" ] }
```

### 7. تشغيل API

```bash
dotnet run --project Nelsar.Axia.Api --launch-profile http
```

يضبط ملف التعريف `http` المتغير `ASPNETCORE_ENVIRONMENT=Development` ويستمع على <http://localhost:5063>. عند التشغيل الأول يُنشئ API جداوله في قاعدة البيانات، ويطبّق الترحيلات ويزرع القيم الافتراضية. تتوفر Swagger UI على <http://localhost:5063/swagger> في بيئة Development.

يعمل ملف تعريف التشغيل `https` كبيئة **Production**: فهو لا يحمّل `appsettings.Development.json` ولا يقدّم Swagger.

### 8. تشغيل وحدة التحكم

```bash
npm --prefix frontend run dev
```

افتح <http://localhost:5500>. تستدعي وحدة التحكم واجهة API على `http://localhost:5063` افتراضيًا؛ وتحتوي شاشة تسجيل الدخول على حقل **عنوان API** لتغييره. يسمح API للمتصفحات على أي منفذ استرجاع (loopback) بالاتصال دون إعدادات. ولا يوجد هذا الحقل إلا في خادم التطوير: إذ تستدعي وحدة التحكم في صورة Docker واجهة API دائمًا على أصلها نفسه.

### 9. تسجيل الدخول

سجّل الدخول بحساب من دليلك: اسم دخول (`uid`، `sAMAccountName`)، أو `userPrincipalName`، أو عنوان بريد إلكتروني، حسب `Ldap:UserSearchFilter`. يحصل أعضاء المجموعة المعيّنة إلى Admin على دور Admin. ويحصل الجميع على `User` إلى أن تُضاف تعيينات أخرى.

## المسار 3: من الشيفرة المصدرية، مع دليل الاختبار المحلي

يحتوي [`deploy/dev`](https://github.com/Nelsar/Axia/tree/main/deploy/dev) على OpenLDAP لأغراض التطوير: منشور على `127.0.0.1:389` عبر LDAP عادي، مع حسابات البدء السريع التجريبية بالإضافة إلى نطاق على نمط Active Directory يضم نحو 1,500 حساب و2,000 جهاز كمبيوتر و110 مجموعات — وPostgreSQL على `127.0.0.1:5432` لحالة API الخاصة. يصف [دليل الاختبار المحلي](local-directory.md) ما بداخله.

1. الخطوات 1–3 من المسار 2 (الشيفرة، ملفات الإعدادات، المفاتيح).
2. شغّل الدليل، وقاعدة البيانات بجانبه:

   ```bash
   docker compose -f deploy/dev/docker-compose.ldap.yml up -d --wait
   ```

   على Linux، إذا لم يكن مستخدمك ضمن مجموعة `docker`، فاسبقه بـ `sudo`. يُحمّل التشغيل الأول جميع البيانات ويستغرق نحو 40 ثانية؛ ويعود `--wait` عند اكتماله.

3. في `appsettings.Development.json`، وجّه API نحوه:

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

   `Security: None` هو LDAP عادي. وهو مقبول هنا فقط لأن الدليل على الجهاز نفسه؛ ويسجّل API تحذيرًا بشأنه عند كل اتصال.

4. الخطوتان 7–8 من المسار 2. سجّل الدخول باستخدام `admin.demo` / `Axia-Demo-1`.

## التحقق من أنه يعمل

- يتم تحميل `http://localhost:5063/swagger` (في بيئة Development فقط).
- يستجيب `POST /api/v1/auth/login` مع حساب دليل بالرمز `200` ومعه رمز مميّز (token):

  ```bash
  curl -s -X POST http://localhost:5063/api/v1/auth/login \
       -H 'Content-Type: application/json' \
       -d '{"email":"admin.demo","password":"Axia-Demo-1"}'
  ```

  يُسمّى الحقل `email` ولكنه يقبل أي اسم دخول يطابق مرشّح البحث.
- تعرض لوحة تحكم وحدة التحكم الاسم المسجّل دخوله والدور.

إذا توقف API عند بدء التشغيل، فسيُسمّي آخر سطر سجل الإعداد المتسبب في الخطأ. راجع [استكشاف الأخطاء وإصلاحها](troubleshooting.md).
