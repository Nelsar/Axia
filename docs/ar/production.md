---
title: "النشر في بيئة الإنتاج"
parent: "العربية"
nav_order: 5
lang: ar
dir: rtl
description: >-
  نشر Nelsar.Axia للمستخدمين الفعليين: صورة الحاوية، والأسرار، والوكيل العكسي وTLS،
  وحساب الربط، وحفظ البيانات، والترقيات، وقائمة التحقق.
---

# النشر في بيئة الإنتاج

كيفية تشغيل Nelsar.Axia للمستخدمين الفعليين. اقرأ
[SECURITY.md](https://github.com/Nelsar/Axia/blob/main/SECURITY.md)، وخاصةً القيود
المعروفة، أولًا: تحتفظ هذه النسخة ببيانات اعتماد يمكنها تعديل دليلك.

## بنية النشر

```
            HTTPS                         HTTP (private)                LDAPS
 browser ─────────► reverse proxy ──┬──► console (nginx, static) 
                    (TLS, :443)     └──► API (:8080) ──────────────────────────► directory
                                              │
                                              ├──► PostgreSQL (TLS)
                                              └──  /app/logs
```

- **نسخة API واحدة.** تُحتفظ المهام المجمعة، وعدادات حدود المعدل، وعدادات محاولات تسجيل الدخول الفاشلة
  داخل العملية، لذا فإن تشغيل نسخة ثانية سيؤدي إلى احتفاظ كل نسخة بعدّاداتها الخاصة. شغّل نسخة واحدة
  مع سياسة إعادة التشغيل بدلًا من النسخ المتماثلة. لم تعد قاعدة البيانات هي ما يحول دون تشغيل أكثر من نسخة.
- **PostgreSQL** لحالة API الخاصة. لا يزال SQLite يعمل مع نسخة واحدة صغيرة؛ راجع
  [الإعدادات](configuration.md#database-and-connectionstrings).
- **وحدة التحكم وAPI على أصل واحد** (`https://axia.example.com/` و`…/api/`)، حتى لا يحتاج المتصفح
  إلى CORS. هذه هي الطريقة التي بُني بها خادم nginx في البدء السريع، وهي الأبسط والأكثر ضمانًا.
- **إنهاء TLS عند الوكيل العكسي**، مع HTTP عادي في الشبكة الداخلية، وإدراج عنوان الوكيل في `ReverseProxy:KnownProxies`.
- **LDAPS إلى الدليل**، مع التحقق من شهادته.

## الصور

ينشر كل إصدار كلتا الصورتين إلى GitHub Container Registry، للمعماريتين `linux/amd64`
و`linux/arm64`، مبنيّتين من وسم الإصدار. تتوفر أحدث نسخة على
[صفحة الإصدارات](https://github.com/Nelsar/Axia/releases).

```bash
docker pull ghcr.io/nelsar/axia-api:x.y.z
docker pull ghcr.io/nelsar/axia-console:x.y.z
```

الصور نفسها متاحة على Docker Hub باسم `nelsar/axia-api` و`nelsar/axia-console`، وبالوسوم
نفسها؛ أيّ من السجلّين يفي بالغرض.

| الوسم | يشير إلى |
| --- | --- |
| `x.y.z` | ذلك الإصدار دائمًا. ثبّت هذا الوسم — أو الملخص (digest) — في بيئة الإنتاج. |
| `x.y` | أحدث إصدار تصحيحي من `x.y`. |
| `latest` | أحدث إصدار. |

عند التثبيت، تحدث الترقية عندما تقرر ذلك، وبعد قراءة
[سجل التغييرات](https://github.com/Nelsar/Axia/blob/main/CHANGELOG.md): قبل الإصدار 1.0 قد يتطلب
إصدار فرعي إجراءً عند الترقية، ويوضّح بندُه ما المطلوب. تحمل كل صورة مصدر بنائها وقائمة
SBOM؛ ويعرض الأمر `docker buildx imagetools inspect ghcr.io/nelsar/axia-api:x.y.z` هذه التفاصيل.

لبنائهما بنفسك بدلًا من ذلك، من commit راجعته — كلا ملفي Dockerfile موجودان في
المستودع:

```bash
docker build -t nelsar-axia-api:$(git rev-parse --short HEAD) .
docker build -t nelsar-axia-console:$(git rev-parse --short HEAD) frontend
```

| الصورة | الأساس | المنفذ | ملاحظات |
| --- | --- | --- | --- |
| API | `mcr.microsoft.com/dotnet/aspnet:10.0` | `8080` | القيمة الافتراضية لـ `ASPNETCORE_ENVIRONMENT` هي Production. لا يوجد `appsettings.json` بالداخل؛ اضبط الإعدادات عبر متغيرات البيئة أو ملف مُركّب. |
| وحدة التحكم | `nginxinc/nginx-unprivileged:1.27-alpine` | `8080` | مبنية باستخدام `VITE_API_SAME_ORIGIN=true`: تستدعي API على نفس أصلها. يقوم ملف [`nginx.conf`](https://github.com/Nelsar/Axia/blob/main/frontend/nginx.conf) الخاص بها بتمرير `/api/` إلى `http://api:8080` — لذا يجب أن يستجيب API على شبكة وحدة التحكم للاسم `api`، أو يجب تركيب ملف `nginx.conf` خاص بك فوق `/etc/nginx/conf.d/default.conf` — كما يرسل ترويسة `Content-Security-Policy` لا تسمح بأي شيء سوى أصلها نفسه (لا سكربتات مضمّنة، ولا سكربتات أو أنماط أو خطوط أو API من مصدر آخر)، بالإضافة إلى `X-Frame-Options: DENY` و`X-Content-Type-Options` و`Referrer-Policy` و`Cross-Origin-Opener-Policy` و`Permissions-Policy` و`Strict-Transport-Security` (تسري بمجرد إنهاء TLS أمامها). |

إذا كانت وحدة التحكم تُقدَّم من أصل مختلف عن API، فابنِها بدون
`VITE_API_SAME_ORIGIN` (تكون القيمة الافتراضية عندئذ `http://localhost:5063`، ويمكن تغييرها في شاشة
تسجيل الدخول) وأدرِج أصلها في `Cors:AllowedOrigins`.

## الإعدادات

الحد الأدنى من بيئة الإنتاج لـ API:

```bash
ASPNETCORE_ENVIRONMENT=Production

# الأسرار: من مخزن الأسرار لديك، وليس من ملف داخل الصورة أبدًا
Jwt__Key=…                      # openssl rand -base64 48
Encryption__Key=…               # openssl rand -base64 32; احتفظ به، انظر أدناه
Ldap__AdminPassword=…
ConnectionStrings__DefaultConnection="Host=db.internal;Database=nelsar_axia;Username=nelsar_axia;Password=…;SSL Mode=VerifyFull"

Database__Provider=PostgreSql

Ldap__Server=dc01.corp.example.com
Ldap__BaseDn=DC=corp,DC=example,DC=com
Ldap__AdminUsername=svc-axia@corp.example.com
# Ldap__Security=Ldaps          (الافتراضي)
Ldap__TrustedCaCertificatePath=/run/secrets/corp-ca.pem   # إذا لم يكن المرجع المصدق (CA) في مخزن الثقة الخاص بالصورة

RoleMappings__GroupDns__Admin=CN=Axia-Admins,OU=Groups,DC=corp,DC=example,DC=com
RoleMappings__GroupDns__UserEditor=CN=Axia-Helpdesk,OU=Groups,DC=corp,DC=example,DC=com

Observability__File__Path=/app/logs/axia-.json

ReverseProxy__KnownProxies__0=10.0.0.7
Jwt__Issuer=axia.example.com
Jwt__Audience=axia.example.com
```

كل التفاصيل موجودة في [مرجع الإعدادات](configuration.md).

### الأسرار

| السر | ملاحظات |
| --- | --- |
| `Jwt:Key` | أي شخص يملكه يمكنه إصدار رمز مميز (token) لأي حساب. تدويره يُخرج الجميع من الجلسة، وهو أمر غير ضار. |
| `Encryption:Key` | يشفر كلمات مرور الربط الخاصة بالأدلة المخزنة في قاعدة البيانات. **فقدانه أو تغييره يجعل كل كلمة مرور ربط مخزنة غير قابلة للقراءة**؛ وعندها يجب إدخال كلمة مرور كل دليل مرة أخرى. احتفظ بنسخة احتياطية منه مع قاعدة البيانات. |
| `Ldap:AdminPassword` | حساب الربط. انظر أدناه. |
| كلمة مرور قاعدة البيانات، في `ConnectionStrings:DefaultConnection` | من يملكها يستطيع إعادة كتابة تعيينات الأدوار والصلاحيات، وسجل التدقيق. |
| كلمات مرور الربط للأدلة الأخرى | تُدخل عبر API/وحدة التحكم؛ وتُخزَّن مشفرة. |

استخدم آلية الأسرار في منصتك (أسرار Docker/Kubernetes، أو وكيل vault يكتب متغيرات
البيئة). يوضح البدء السريع إحدى الطرق: تكتب حاوية `init` المفاتيح في وحدة تخزين، ويقوم
نقطة الدخول (entrypoint) بتحميلها قبيل البدء مباشرة، فلا تظهر أبدًا في `docker inspect`.

يرفض API البدء إذا كان المفتاح مفقودًا أو قصيرًا أو قيمة افتراضية مؤقتة.

### حفظ البيانات

| المكان | ما يحتويه | إذا فُقد |
| --- | --- | --- |
| قاعدة البيانات | الأدلة، تعيينات الأدوار، صلاحيات الأدوار، حدود المعدل، سجل التدقيق | تعود الإعدادات إلى القيم الافتراضية من الإعدادات؛ **ويُفقد سجل التدقيق** |
| `/app/logs` داخل الحاوية (عبر `Observability:File:Path`) | سجلات JSON المتداولة | تُفقد السجلات (ما لم تُشحن لجهة خارجية) |

انسخ قاعدة البيانات احتياطيًا كما توضح صفحة [العمليات](operations.md#backup-and-restore). ركّب مجلد
السجلات كوحدة تخزين؛ إذ لا تصرّح الصورة به. وعند استخدام SQLite، يحتاج ملف قاعدة البيانات إلى وحدة تخزين
أيضًا — والمجلد `/data` مخصص له.

يعمل API كمستخدم غير ذي امتيازات في صور .NET، بالمعرّف uid **1654**، وليس بصلاحية root. تبدأ وحدة
التخزين المسماة على أي من المسارين مملوكة له. أما المجلد على المضيف، أو وحدة التخزين التي أنشأها إصدار كان
يعمل بصلاحية root، فيجب نقل ملكيتها إليه أولًا:

```bash
sudo chown -R 1654 /srv/nelsar-axia/data /srv/nelsar-axia/logs
```

تقوم حاوية `init` في البدء السريع بذلك لوحدات التخزين الخاصة بها عند كل تشغيل.

## الوكيل العكسي وTLS

يعمل أي وكيل عكسي. القواعد هي:

1. أنهِ TLS عند الوكيل؛ واترك `Https:RedirectToHttps` معطلًا.
2. أرسل `X-Forwarded-For` و`X-Forwarded-Proto`، وأدرِج عنوان الوكيل في
   `ReverseProxy:KnownProxies` (أو شبكته في `KnownNetworks`). وإلا فسيتشارك جميع المستخدمين دلو
   حد معدل واحد وسيسجل سجل التدقيق عنوان الوكيل.
3. وجّه `/api/` إلى API وكل ما عدا ذلك إلى وحدة التحكم (أو قدّم الملفات الثابتة لوحدة التحكم
   مباشرة).

إعداد nginx أمام كلتا الحاويتين:

```nginx
server {
    listen 443 ssl http2;
    server_name axia.example.com;
    ssl_certificate     /etc/ssl/axia.crt;
    ssl_certificate_key /etc/ssl/axia.key;

    location /api/ {
        proxy_pass http://axia-api:8080;
        proxy_set_header Host $host;
        proxy_set_header X-Forwarded-For $proxy_add_x_forwarded_for;
        proxy_set_header X-Forwarded-Proto $scheme;
    }
    location / {
        proxy_pass http://axia-console:8080;
    }
}
```

يرسل API ترويسة HSTS خارج بيئة Development. ويكون Swagger معطلًا خارج بيئة Development.

إذا كان لا بد أن يحتفظ API نفسه بالشهادة (بدون وكيل)، فاضبط Kestrel
(`ASPNETCORE_URLS=https://+:8443` وشهادة) وفعّل `Https:RedirectToHttps=true`.

## حساب الربط

تُنفَّذ كل عملية باستخدام `Ldap:AdminUsername`. صلاحياته في الدليل هي السقف الأعلى
لما يستطيع التطبيق فعله، لجميع من يستخدمونه، لذا امنحه **ما تحتاجه النسخة
فقط**. لا تستخدم أبدًا Domain Admin ولا root DN في OpenLDAP.

### Active Directory

حساب خدمة مخصص (مثل `svc-axia`)، غير تفاعلي، بكلمة مرور عشوائية طويلة. فوّض الصلاحيات
على الوحدات التنظيمية (OUs) التي يديرها التطبيق (*Delegate Control* في ADUC، أو `dsacls`)، واختر فقط ما
تستخدمه:

| الميزة | التفويض على الوحدات التنظيمية المُدارة |
| --- | --- |
| قراءة أي شيء | قراءة *Authenticated Users* الافتراضية كافية |
| تعديل المستخدمين | كتابة `displayName` و`mail` على كائنات المستخدمين |
| إعادة تعيين كلمات المرور | *Reset Password* على كائنات المستخدمين |
| إنشاء / حذف المستخدمين | إنشاء/حذف كائنات *User* (و*inetOrgPerson*) |
| المجموعات | كتابة `member` و`description`؛ إنشاء/حذف كائنات *Group* |
| الوحدات التنظيمية | إنشاء/حذف كائنات *organizationalUnit* |
| أجهزة الكمبيوتر | إنشاء/حذف كائنات *Computer*؛ كتابة `userAccountControl` و`description` و`dNSHostName` |
| نقل الإدخالات | الحذف في الوحدة التنظيمية المصدر والإنشاء في الوحدة التنظيمية الهدف |

تخضع الحسابات المحمية (`adminCount=1`) لـ AdminSDHolder، الذي يتجاوز التفويض؛ يرفض
التطبيق المساس بها ما لم يمتلك المستدعي جميع الصلاحيات هنا، وحتى حينها يحتاج
حساب الربط إلى حقوق صريحة عليها.

يجب أن يتمكن الحساب من قراءة root DSE (وهو يستطيع ذلك افتراضيًا): يقرؤه التطبيق
لاختيار طريقة تعيين كلمات المرور.

### OpenLDAP

إدخال مخصص، مثل `cn=axia,ou=services,dc=example,dc=org`، وقوائم ACL تمنحه حق الكتابة
حيث يلزم فقط، على سبيل المثال:

```
olcAccess: to dn.subtree="ou=people,dc=example,dc=org"
  by dn.exact="cn=axia,ou=services,dc=example,dc=org" write
  by self read
  by users read
  by * none
olcAccess: to dn.subtree="ou=groups,dc=example,dc=org"
  by dn.exact="cn=axia,ou=services,dc=example,dc=org" write
  by users read
  by * none
```

بالإضافة إلى صلاحية `auth` على `userPassword` لعمليات الربط المجهولة (تسجيل الدخول) والعملية الموسعة
لتعديل كلمة المرور Password Modify (مفعّلة افتراضيًا). انتبه لحد الحجم في الخادم لهذا الحساب
(`olcLimits: dn.exact="cn=axia,…" size.prtotal=unlimited`) إذا كان دليلك يحتوي على إدخالات أكثر من
الحد المسموح به.

أضف المجموعات التي تجعل الشخص مسؤولًا إلى `DirectoryProtection:ProtectedGroups`.

## تشغيل أكثر من دليل

أضف الأدلة عبر وحدة التحكم (*LDAP providers*) أو عبر `POST /api/v1/providers`. لكل دليل
حساب ربط وكلمة مرور خاصة به (تُخزَّن مشفرة)، وإعداد الأمان الخاص به. استخدم LDAPS لجميع
الأدلة. يمكن حصر تعيينات الأدوار في دليل واحد. راجع [الأدلة](directories.md#several-directories).

## الترقية

1. اقرأ ملاحظات الترقية في [README](https://github.com/Nelsar/Axia#readme) لأي تغييرات
   بين نسختك والنسخة الجديدة. تتطلب بعض الترقيات إعدادًا قبل أن يبدأ الإصدار الجديد
   في العمل (على سبيل المثال `RoleMappings:GroupDns:Admin`).
2. **انسخ قاعدة البيانات احتياطيًا** (راجع [العمليات](operations.md#backup-and-restore)).
3. انشر الصورة الجديدة. تُطبَّق الترحيلات تلقائيًا عند بدء التشغيل، تحت قفل، قبل أن يبدأ
   API في استقبال الطلبات.
4. راقب سجل بدء التشغيل. عند الرفض، يذكر السجل الإعداد المطلوب تغييره.

لا يوجد مسار للرجوع إلى إصدار أقدم لقاعدة البيانات سوى استعادة النسخة الاحتياطية.

## قائمة التحقق

قبل السماح للمستخدمين بالدخول:

- [ ] مبني من commit تمت مراجعته؛ واجتاز `dotnet test`.
- [ ] `ASPNETCORE_ENVIRONMENT=Production` (Swagger معطل، HSTS مفعّل).
- [ ] تم توليد `Jwt:Key` و`Encryption:Key` وتخزينهما كأسرار، وأُخذت نسخة احتياطية من `Encryption:Key`.
- [ ] يحدد `Jwt:Issuer`/`Audience` هذا النشر؛ و`Jwt:ExpiresInMinutes` أقصر ما يمكن تحمله.
- [ ] يستخدم كل دليل `Ldaps` أو `StartTls`، مع شهادات يجري التحقق منها.
- [ ] حساب الربط مخصص وبأقل الامتيازات اللازمة، وليس Domain Admin أو root DN.
- [ ] يحدد `RoleMappings:GroupDns:Admin` مجموعة حقيقية صغيرة، عبر DN.
- [ ] في OpenLDAP، يسرد `DirectoryProtection:ProtectedGroups` مجموعات المسؤولين.
- [ ] `Auth:AllowSelfRegistration` مضبوط على `false`.
- [ ] `Cors` فارغ (نفس الأصل) أو يسرد أصل وحدة التحكم بالضبط؛ و`AllowAnyOrigin` مضبوط على `false`.
- [ ] إنهاء TLS عند الوكيل العكسي؛ و`ReverseProxy:KnownProxies` يحدده.
- [ ] `Database:Provider` هو `PostgreSql`، عبر TLS (`SSL Mode=VerifyFull`) عندما يكون الخادم
      على مضيف آخر؛ والنسخ الاحتياطية لقاعدة البيانات مجدولة، مع حفظ `Encryption:Key` معها.
- [ ] مجلد السجلات مربوط كوحدة تخزين.
- [ ] تصل السجلات إلى مكان يتابعه أحدهم (ملف + شاحن سجلات).
- [ ] تمت مراجعة حدود المعدل (`/api/v1/rate-limit-settings`).
- [ ] تمت قراءة وقبول قائمة *not in scope* في README والقيود المعروفة في SECURITY.md:
      لا إبطال للرموز المميزة (token revocation)، ولا فحص لإبطال شهادات الدليل، ونسخة واحدة فقط.
