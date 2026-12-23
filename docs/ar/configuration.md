---
title: "مرجع الإعدادات"
parent: "العربية"
nav_order: 6
lang: ar
dir: rtl
description: >-
  كل إعداد في Nelsar.Axia، وقيمته الافتراضية، وما يرفض API بدء التشغيل به.
---

# مرجع الإعدادات

كل إعداد يقرؤه API، وقيمته الافتراضية، وما يرفضه عند بدء التشغيل.

## كيف تُقرأ الإعدادات

تكوين ASP.NET Core القياسي، بهذا الترتيب، حيث تغلب المصادر اللاحقة ما يسبقها:

1. `Nelsar.Axia.Api/appsettings.json`
2. `Nelsar.Axia.Api/appsettings.{Environment}.json`، مثل `appsettings.Development.json`
3. الملف المحدّد عبر `--SettingsFile <path>`، عند بدء تشغيل API به
4. متغيرات البيئة
5. معاملات سطر الأوامر

لا يوجد أيٌّ من ملفَّي JSON في المستودع؛ انسخهما من ملفَّي `.example` المجاورَين لهما. تقبل الملفات
تعليقات `//`.

**`--SettingsFile`** يُبقي الإعدادات خارج مجلد الملفات التنفيذية، وهو ما تحتاجه النسخة المثبّتة:
يشغّل [مثبّت Windows](installation-windows.md) خدمته باستخدام
`--SettingsFile "%ProgramData%\Nelsar.Axia\appsettings.json"`. تسمية ملف غير موجود توقف بدء
التشغيل. ينشئ الأمر `Nelsar.Axia.Api init-settings <path> [Section:Key=value]…` ملفًا جديدًا —
بمفاتيح جديدة لكلٍ من `Jwt:Key` و`Encryption:Key`، وSQLite، وقاعدة البيانات والسجلات بجانب الملف،
والمنفذ 8080 — أو يحدّث ملفًا قائمًا: فيضيف ما ينقصه، ويكتب الإعدادات المعطاة، ويترك كل شيء آخر،
ولا سيما المفاتيح، كما كان. ولا يحتفظ بتعليقات `//` عند إعادة كتابة الملف. كما يقبل `copy-database`
الخيار `--SettingsFile` أيضًا.

**متغيرات البيئة** تستخدم شرطة سفلية مزدوجة لكل مستوى تداخل، وفهرسًا لعناصر المصفوفات:

```bash
Ldap__Server=dc01.corp.example.com
RoleMappings__GroupDns__Admin="CN=Axia-Admins,OU=Groups,DC=corp,DC=example,DC=com"
Cors__AllowedOrigins__0=https://axia.example.com
DirectoryProtection__ProtectedGroups__0="cn=axia-admins,ou=groups,dc=example,dc=org"
```

**اسم البيئة** يأتي من `ASPNETCORE_ENVIRONMENT` (الافتراضي `Production`). وهو يحدّد ما إذا كان
سيُقرأ `appsettings.Development.json`، وما إذا كان Swagger سيُقدَّم (في بيئة Development فقط)، وما
إذا كانت ترويسة HSTS ستُرسل (في كل البيئات ما عدا Development).

**لا تحتوي صورة الحاوية أبدًا على `appsettings.json`.** يُبقي ملف `.dockerignore` هذا الملف وقاعدة
البيانات والسجلات خارج الصورة، حتى لا تنتقل الأسرار التي فيها معها. اضبط الحاوية عبر متغيرات
البيئة أو عبر ملف مُضمَّن (mounted).

**تُفحَص الإعدادات عند بدء التشغيل.** معظم الأخطاء توقف API قبل أن يقبل أي طلب، مع سطر سجل يذكر
الإعداد والحل. انظر [ما يوقف بدء التشغيل](#what-stops-startup).

## فهرس سريع

| القسم | مطلوب | الغرض |
| --- | --- | --- |
| [`Jwt`](#jwt) | **نعم** (`Key`) | توقيع الرموز |
| [`Encryption`](#encryption) | **نعم** (`Key`) | تشفير كلمات مرور الربط المخزّنة |
| [`Ldap`](#ldap) | **نعم** عمليًا | الدليل الافتراضي |
| [`RoleMappings`](#rolemappings) | **نعم** (`GroupDns:Admin`) | أيّ المجموعات تحصل على أيّ دور |
| [`DirectoryProtection`](#directoryprotection) | في OpenLDAP | المجموعات التي لا يجوز تعديلها إلا لـ Admin |
| [`Database`](#database-and-connectionstrings) | **نعم** (`Provider`) | نوع قاعدة البيانات |
| [`ConnectionStrings`](#database-and-connectionstrings) | **نعم** مع PostgreSQL | مكانها |
| [`Auth`](#auth) | لا | التسجيل الذاتي |
| [`Cors`](#cors) | عندما لا تكون وحدة التحكم على localhost | أيّ المواقع يجوز لها استدعاء API |
| [`ReverseProxy`](#reverseproxy) | خلف وكيل عكسي | ترويسات `X-Forwarded-*` التي يُوثق بها |
| [`Https`](#https) | عندما يحمل API الشهادة | إعادة التوجيه من HTTP إلى HTTPS |
| [`Console`](#console) | لا | تقديم وحدة التحكم من API نفسه |
| [`Observability`](#observability) | لا | مصارف السجلات ومعرّفات الارتباط |
| [`Serilog`](#serilog) | لا | مستويات التسجيل |

## `Jwt`

| المفتاح | الافتراضي | الوصف |
| --- | --- | --- |
| `Jwt:Key` | لا يوجد، **مطلوب** | مفتاح توقيع HMAC-SHA256 لرموز bearer. لا يقل عن 32 بايت (UTF-8). أنشئه باستخدام `openssl rand -base64 48`. |
| `Jwt:Issuer` | `Nelsar.Axia.Api` | يُكتب في كل رمز ويُطلب عند التحقق منه. |
| `Jwt:Audience` | `Nelsar.Axia.Api` | الأمر نفسه، لحقل audience claim. |
| `Jwt:ExpiresInMinutes` | `60` | مدة صلاحية الرمز. لا يمكن إبطال الرموز، لذا فهذه هي المدة التي يبقى فيها الرمز المسروق صالحًا للاستخدام. تعطيل الحساب في الدليل يُنهي جلسته أسرع، خلال 30 ثانية (انظر [التحكم في الوصول](access-control.md#sessions-and-tokens)). |

يُرفض عند بدء التشغيل: مفتاح مفقود، أو مفتاح يحتوي على `CHANGE_ME` (القيمة المؤقتة المنشورة)، أو
مفتاح أقصر من 32 بايت، أو `Issuer` أو `Audience` فارغ، أو مدة صلاحية أقل من دقيقة واحدة.

تغيير المفتاح يُسجّل خروج الجميع: لا تعود الرموز الحالية صالحة للتحقق.

## `Encryption`

| المفتاح | الافتراضي | الوصف |
| --- | --- | --- |
| `Encryption:Key` | لا يوجد، **مطلوب** | ترميز Base64 لمفتاح AES بطول 16 أو 24 أو 32 بايت. يُستخدم مع AES-GCM لتشفير كلمات مرور الربط للأدلة المخزّنة في قاعدة البيانات. أنشئه باستخدام `openssl rand -base64 32`. |

يُرفض عند بدء التشغيل: مفتاح مفقود، أو القيمة المؤقتة `CHANGE_ME`، أو نص ليس base64 صالحًا، أو طول
خاطئ.

لا توجد إجراءات لتدوير المفتاح. عند استخدام مفتاح مختلف، تصبح كل كلمة مرور ربط مخزّنة غير قابلة
للقراءة؛ وتُبلغ الأدلة المتأثرة عن ذلك (بدلًا من التعطل) إلى أن يُعاد إدخال كل كلمة مرور.

## `Ldap`

الدليل الافتراضي، ويُستخدم لكل طلب لا يسمّي دليلًا آخر.

| المفتاح | الافتراضي | الوصف |
| --- | --- | --- |
| `Ldap:Server` | فارغ | اسم المضيف أو عنوانه. في LDAPS وStartTLS يجب أن يطابق اسمًا في شهادة الخادم. القيمة الفارغة تعني عدم وجود دليل افتراضي (جميع الأدلة تأتي من قاعدة البيانات)؛ عندئذٍ يردّ تسجيل الدخول من دون دليل بالرمز `502` «no server configured». |
| `Ldap:Security` | `Ldaps` | `Ldaps` (TLS من البايت الأول)، أو `StartTls` (اتصال عادي يُرقّى؛ يفشل بدلًا من المتابعة دون تشفير)، أو `None` (LDAP عادي؛ كل كلمة مرور تعبر الشبكة مقروءة؛ يُسجَّل تحذير عند كل اتصال). |
| `Ldap:Port` | `636` لـ `Ldaps`؛ `389` لـ `StartTls`/`None` | اتركه غير مضبوط للمنفذ القياسي. المنفذ الذي يناقض الوضع يوقف بدء التشغيل (LDAPS على 389، أو StartTLS/None على 636). المنفذان `3268`/`3269` (Global Catalog) مقبولان لكنهما **للقراءة فقط**: تُرفض كل عملية كتابة. |
| `Ldap:TrustedCaCertificatePath` | فارغ | ملف PEM أو DER يحتوي على شهادة CA (أو شهادة الخادم الموقّعة ذاتيًا نفسها) للوثوق بها إلى جانب مخزن نظام التشغيل. ينطبق على كل دليل `StandardLdap`، بما في ذلك الأدلة المخزّنة في قاعدة البيانات. يظل فحص اسم المضيف قائمًا؛ ولا يمكن تعطيل التحقق. أي ملف غير مقروء يوقف بدء التشغيل. |
| `Ldap:BaseDn` | فارغ | نقطة بدء عمليات البحث. وهو أيضًا المكان الذي **تُنشأ فيه الحسابات الجديدة** (انظر [الأدلة](directories.md#what-the-application-writes)). |
| `Ldap:AdminUsername` | فارغ | حساب الربط: إما DN (`cn=admin,dc=example,dc=org`)، أو في حالة AD اسم UPN (`svc-axia@corp.example.com`). تُنفَّذ كل عملية به. ولا يمكن تعديله أبدًا عبر التطبيق؛ إذ تتعرّف الحماية عليه من خلال DN أو سمات تسجيل الدخول، لذا تجنّب صيغة `DOMAIN\name` التي يقبلها AD ولكن لا تستطيع الحماية مطابقتها. |
| `Ldap:AdminPassword` | فارغ | كلمة مروره. أبقِها خارج الملفات في بيئة الإنتاج: `Ldap__AdminPassword`. |
| `Ldap:UserSearchFilter` | `(&(objectClass=person)(\|(uid={0})(sAMAccountName={0})(userPrincipalName={0})(mail={0})))` | طريقة البحث عن اسم الدخول المكتوب عند تسجيل الدخول، وتُجرَّب أولًا. يُستبدل `{0}` باسم الدخول بعد تهريبه (escaped). يغطي الافتراضي OpenLDAP (`uid`) وAD (`sAMAccountName` و`userPrincipalName`) والبريد الإلكتروني. عندما لا يجد شيئًا، يجرّب API أيضًا `mail` و`userPrincipalName` و`sAMAccountName` و`uid` منفردةً (انظر [الأدلة](directories.md#accounts))، لذا فإن تضييق هذا المرشّح لا يمنع وحده الأشخاص من تسجيل الدخول بتلك السمات. |
| `Ldap:ProviderType` | `StandardLdap` | `StandardLdap` (أي نظام تشغيل، وأي دليل LDAP v3) أو `ActiveDirectory` (على Windows فقط؛ يُرفض عند بدء التشغيل على غيره؛ دون إدارة للمجموعات). |
| `Ldap:UserSearchPageSize` | `500` | حجم الصفحة لقوائم الدليل الكاملة (نتائج مقسّمة وفق RFC 2696). أبقِه مساويًا لحدّ الخادم أو أقل منه (في AD: `MaxPageSize`، وقيمته الافتراضية 1000). |
| `Ldap:ConnectTimeoutSeconds` | `10` | مدة الانتظار لكي يقبل الدليل الاتصال، بما في ذلك مصافحة TLS. من 1 إلى 300؛ أي قيمة أخرى توقف بدء التشغيل. ينطبق على كل دليل، بما في ذلك الأدلة المخزّنة في قاعدة البيانات؛ ويمكن لقسم `Ldap:Providers:{id}` تحديد قيمته الخاصة. |
| `Ldap:OperationTimeoutSeconds` | `30` | مدة الانتظار لكي يرد الدليل على أي عملية واحدة — ربط، أو صفحة من بحث، أو كتابة — والحدّ الزمني الذي يُمرَّر مع كل بحث إلى الخادم. من 1 إلى 300. النطاق نفسه المذكور أعلاه. الدليل الذي لا يرد في الوقت المحدّد يُبلَّغ عنه كغير متاح (`502`). |

### `Ldap:Providers:{id}`

أدلة إضافية مصرّح عنها في الإعدادات بدلًا من قاعدة البيانات، وتُختار عبر
`X-LDAP-Provider-Id: {id}`. يأخذ كل منها المفاتيح نفسها التي يأخذها `Ldap`، بالإضافة إلى:

| المفتاح | الوصف |
| --- | --- |
| `Ldap:Providers:{id}:Servers` | مضيفات مفصولة بفواصل تُجرَّب بالترتيب (تجاوز الفشل). وتعود إلى `Server` عند غيابها. |

لا تُفحص هذه الأقسام إلا عندما يسمّيها أحد الطلبات؛ فالمعطّل منها يُبلَّغ عنه حينها، لا عند بدء
التشغيل. ولا تعرض قائمة اختيار الدليل في وحدة التحكم سوى الأدلة المخزّنة في قاعدة البيانات.

## `RoleMappings`

| المفتاح | الافتراضي | الوصف |
| --- | --- | --- |
| `RoleMappings:GroupDns:{Role}` | لا يوجد؛ **`Admin` مطلوب** | الاسم المميّز (DN) الكامل لمجموعة الدليل التي يحصل أعضاؤها على `{Role}`. الأدوار: `Admin`، `UserCreator`، `UserEditor`، `UserDeleter`. |
| `RoleMappings:AllowMappingsByName` | `false` | ما إذا كانت التعيينات القديمة التي تسمّي المجموعة بـ CN وحده تُحتسب. **اتركه معطّلًا**: فمثل هذا التعيين يطابق كل مجموعة بهذا الاسم في أي مكان بالدليل. |

عند كل بدء تشغيل:

- **قاعدة بيانات جديدة**: يُنشأ تعيين عام واحد لكل إدخال في `GroupDns`.
- **قاعدة بيانات قائمة**: أي تعيين عام لا يزال مكتوبًا بالاسم لدور مدرج هنا يُحوَّل إلى DN المعطى،
  **مرة واحدة**، ويُحفظ. تغيير `GroupDns` لاحقًا لا ينقل تعيينًا هو أصلًا DN؛ عدّله من تحت
  *Role mappings* أو عبر API.
- يُسجَّل خطأ لكل تعيين لا يزال مكتوبًا بالاسم، عند كل بدء تشغيل.
- **يُرفض بدء التشغيل** إذا لم يكن هناك أي تعيين يمنح دور Admin عبر DN (ما لم يكن
  `AllowMappingsByName` مفعّلًا).

يُرفض عند بدء التشغيل: اسم دور غير معروف، أو قيمة ليست DN سليم الصياغة.

يتحقّق API من أن كل قيمة هي DN سليم الصياغة، لا من وجود المجموعة فعلًا. يبدأ التشغيل بشكل طبيعي
مع DN خاطئ ولا يمنح الدور لأحد.

## `DirectoryProtection`

| المفتاح | الافتراضي | الوصف |
| --- | --- | --- |
| `DirectoryProtection:ProtectedGroups` | `[]` | أسماء DN للمجموعات التي لا يجوز تعديلها هي وأعضائها إلا لمن يحمل **جميع** الصلاحيات. |

لا يحتاج Active Directory، سواء على Windows أو Samba، إلى شيء هنا: يتعرّف التطبيق على مجموعاته
المحمية عبر SID — مثل Domain Admins وEnterprise Admins وAdministrators وغيرها — ويحميها هي
وأعضاءها، مهما كان عمق التداخل. أما OpenLDAP فلا يضع علامة على أي منها، لذا اذكر المجموعات التي
تجعل شخصًا ما مسؤولًا عن الدليل، والمجموعة المعيّنة لدور Admin.

## `Database` و`ConnectionStrings`

حيث يحتفظ API بما ليس في الدليل: الأدلة التي يتصل بها، وتعيينات الأدوار، وصلاحيات الأدوار، وحدود
المعدّل، وسجل التدقيق.

| المفتاح | الافتراضي | الوصف |
| --- | --- | --- |
| `Database:Provider` | لا يوجد، **مطلوب** | `PostgreSql` أو `Sqlite`، بأي حالة أحرف. |
| `ConnectionStrings:DefaultConnection` | **مطلوب** مع `PostgreSql`؛ `Data Source=nelsar-axia.db` مع `Sqlite` | نص الاتصال، بالصيغة التي يقبلها مشغّل المزوّد. |

**PostgreSQL** هي قاعدة البيانات المناسبة للنشر. يعمل أي إصدار مدعوم من PostgreSQL؛ ويستخدم
البدء السريع وCI الإصدار 17. يحتاج الحساب إلى صلاحية إنشاء الجداول في قاعدته عند أول تشغيل،
وكلما جلبت الترقية ترحيلًا جديدًا:

```bash
Database__Provider=PostgreSql
ConnectionStrings__DefaultConnection="Host=db.internal;Database=nelsar_axia;Username=nelsar_axia;Password=…;SSL Mode=VerifyFull"
```

استخدم `SSL Mode=VerifyFull` متى كان الخادم على مضيف آخر. ويكون تشفير GSS معطّلًا ما لم يذكره
نص الاتصال (`GSS Encryption Mode=Prefer`): لا تحمل صورة API أي مكتبة Kerberos، وإلا لكان المشغّل
يبحث عن واحدة عند كل اتصال جديد.

**SQLite** تحفظ كل شيء في ملف واحد ولا تحتاج إلى خادم. تعمل اختبارات الوحدة عليها، ولا تزال خيارًا
لنسخة صغيرة واحدة، أو لتشغيل API من الشيفرة المصدرية دون خادم قاعدة بيانات. المسارات النسبية
تُنسب إلى مجلد العمل:

```bash
Database__Provider=Sqlite
ConnectionStrings__DefaultConnection="Data Source=/data/nelsar-axia.db"
```

لا يوجد مزوّد افتراضي. الإصدارات السابقة لـ 0.3 كانت تستخدم SQLite دون إخبارها بذلك، لذا فإن
الإعدادات المكتوبة لأحدها تسمّي ملف SQLite من دون مزوّد. وبدلًا من التخمين، يتوقف API ويصرّح
بذلك: عيّن `Sqlite` للاستمرار بذلك الملف، أو انسخه إلى PostgreSQL أولًا — انظر
[الانتقال إلى قاعدة بيانات أخرى](operations.md#moving-to-another-database).

تُطبَّق الترحيلات تلقائيًا عند بدء التشغيل، لكل قاعدة بيانات من مجموعتها الخاصة.

## `Auth`

| المفتاح | الافتراضي | الوصف |
| --- | --- | --- |
| `Auth:AllowSelfRegistration` | `false` | ما إذا كان `POST /api/v1/auth/register` ينشئ حساب دليل لمتصل غير مصادَق عليه. معطّل، ويستحسن إبقائه معطّلًا: لا يقف أمامه سوى محدّد المعدّل. ينشئ المسؤولون الحسابات عبر `POST /api/v1/users`. |

## `Cors`

أيّ المواقع يجوز لها استدعاء API من المتصفح.

| المفتاح | الافتراضي | الوصف |
| --- | --- | --- |
| `Cors:AllowedOrigins` | `[]` | أصول مجرّدة: `https://host[:port]`، دون مسار، ودون شرطة مائلة أخيرة، ودون حرف بدل. **القيمة الفارغة تعني loopback فقط** (`localhost`، `127.0.0.1`، أي منفذ). تسمية أي أصل تستبدل افتراضي loopback؛ اذكر كليهما إذا احتجت إليهما معًا. |
| `Cors:AllowAnyOrigin` | `false` | قبول كل موقع ويب. يُرفض `*` في القائمة؛ هذا المفتاح هو الطريقة الوحيدة، كي يكون قرارًا مقصودًا. |

يُرفض عند بدء التشغيل: أي إدخال يحتوي على مسار، أو شرطة مائلة أخيرة، أو حرف بدل، أو يكون فارغًا.

يحدّد CORS صفحات الويب التي تستطيع قراءة الاستجابة في المتصفح. وهو ليس أداة تحكم شبكية ولا يمنع
العملاء من خارج المتصفح.

عندما تُقدَّم وحدة التحكم من الأصل نفسه الذي يُقدَّم منه API، كما في nginx الخاص بالبدء السريع، لا
يدخل CORS في العملية إطلاقًا.

## `ReverseProxy`

| المفتاح | الافتراضي | الوصف |
| --- | --- | --- |
| `ReverseProxy:KnownProxies` | `[]` | عناوين IP للوكلاء التي يُوثق بترويستَي `X-Forwarded-For` و`X-Forwarded-Proto` القادمتين منها. |
| `ReverseProxy:KnownNetworks` | `[]` | الأمر نفسه، بصيغة نطاقات CIDR (`10.0.0.0/8`). |

إلى أن يُسمّى الوكيل، يبدو كل طلب كأنه قادم من عنوان الوكيل نفسه: حصة واحدة لحدود المعدّل يتشاركها
الجميع، وعنوان الوكيل في سجل التدقيق. وتسمية عنوان ليس وكيلك الفعلي تتيح للمتصلين اختيار حصة حدود
المعدّل الخاصة بهم.

## `Https`

| المفتاح | الافتراضي | الوصف |
| --- | --- | --- |
| `Https:RedirectToHttps` | `false` | إعادة توجيه HTTP العادي إلى HTTPS. اتركه معطّلًا خلف وكيل ينهي TLS، لأنه يتحدث عبر HTTP مع API وسيُعاد توجيهه إلى نفسه. فعّله عندما يحمل API الشهادة. |

تُرسل ترويسة HSTS خارج بيئة Development في كل الأحوال.

يستمع API حيثما يُوجَّه ASP.NET Core: `ASPNETCORE_URLS` أو `ASPNETCORE_HTTP_PORTS` (تعتمد صورة
الحاوية المنفذ `8080` افتراضيًا)، أو ملف تعريف التشغيل في التطوير (`5063`).

## `Console`

| المفتاح | الافتراضي | الوصف |
| --- | --- | --- |
| `Console:Path` | غير مضبوط | المجلد الذي يضم وحدة التحكم المبنية (`index.html` و`assets/`). المسارات النسبية تُنسب إلى المجلد الذي توجد فيه الملفات التنفيذية لـ API. |

عند تركه غير مضبوط، يقدّم API وحدة التحكم إذا وُجد مجلد `wwwroot` يحتوي على `index.html` بجانب
ملفاته التنفيذية، ويقدّم API وحده عندما لا يوجد — ولا تحتوي صورة الحاوية ولا نسخة التطوير على
ذلك، فلا يتغيّر شيء بالنسبة إليهما. وعند ضبطه، يجب أن يحتوي المجلد على وحدة التحكم، وإلا توقف بدء
التشغيل.

تقديم وحدة التحكم من API يجعل التطبيق بأكمله عملية واحدة على منفذ واحد، من دون nginx — من أجل
حزمة مثبّتة أو خدمة Windows. وتحصل ملفات وحدة التحكم على الترويسات التي يرسلها nginx في صورة
وحدة التحكم (`Content-Security-Policy` و`Cross-Origin-Opener-Policy` و`Permissions-Policy` وغيرها)؛
بينما يحتفظ كل ما تحت `/api/` بترويسات API الخاصة. تُسمّى الملفات تحت `/assets/` نسبةً إلى محتواها
ويمكن تخزينها مؤقتًا إلى الأبد؛ أما `index.html` فيُعاد التحقق منه عند كل تحميل، فتصل الترقيات إلى
المتصفحات فورًا.

يجب بناء وحدة التحكم لاستدعاء API على أصلها نفسه، ثم نشرها مع API:

```bash
cd frontend && VITE_API_SAME_ORIGIN=true npm run build && cd ..
dotnet publish Nelsar.Axia.Api -c Release -o publish -p:AxiaConsoleDist=../frontend/dist
```

عندئذٍ يحتوي `publish/wwwroot` على وحدة التحكم.

عند تشغيله كخدمة Windows أو وحدة systemd، يبلّغ API مدير الخدمات بحالته. وبصفته خدمة Windows،
يكون مجلد عمله هو مجلد ملفاته التنفيذية، لذا فإن المسارات النسبية في الإعدادات — مثل
`Observability:File:Path` أو قاعدة بيانات SQLite — تُؤخذ من هناك، لا من `System32`.

## `Observability`

| المفتاح | الافتراضي | الوصف |
| --- | --- | --- |
| `Observability:ApplicationName` | `Nelsar.Axia.Api` | يُرفق بكل حدث سجل. |
| `Observability:Console:Enabled` | `true` | التسجيل إلى stdout. |
| `Observability:Console:Json` | `true` | JSON مضغوط (لأدوات الجمع). القيمة `false` تعطي أسطرًا مقروءة، مع كتابة محارف التحكم داخل القيم بصيغ تهريب (`\n`، `\u001b`) كي لا تبدأ قيمة ما سطرًا جديدًا؛ ويستخدم مثال Development ذلك. |
| `Observability:File:Enabled` | `true` | مصرف ملفات دوّار، بصيغة JSON مضغوط، ملف واحد لكل يوم. |
| `Observability:File:Path` | `logs/axia-.json` | نمط اسم الملف؛ يوضع التاريخ قبل الامتداد. ألحقه بوحدة تخزين (mount) في الحاوية. |
| `Observability:File:RetainedFileCountLimit` | `14` | عدد أيام الملفات المحتفَظ بها. |
| `Observability:File:FileSizeLimitBytes` | `134217728` (128 MB) | الحد الأقصى لكل ملف؛ ينتقل إلى ملف جديد عند بلوغه. |
| `Observability:Logstash:Enabled` | `false` | الشحن إلى مدخل HTTP في Logstash. |
| `Observability:Logstash:Uri` | لا يوجد | مثل `http://logstash:8080`. |
| `Observability:Logstash:QueueLimitBytes` | `33554432` (32 MB) | مخزن مؤقت في الذاكرة؛ تُسقط أقدم الأحداث بدلًا من حجب API. |
| `Observability:Logstash:BatchSizeLimitBytes` | `5242880` (5 MB) | لكل طلب. |
| `Observability:Logstash:BatchPostingLimit` | `1000` | عدد الأحداث لكل طلب. |
| `Observability:Logstash:PeriodSeconds` | `2` | الفاصل الزمني للإفراغ. |
| `Observability:Loki:Enabled` | `false` | الشحن إلى Grafana Loki. |
| `Observability:Loki:Uri` | لا يوجد | العنوان الأساسي URI، مثل `http://loki:3100`؛ ويُلحَق به `/loki/api/v1/push`. |
| `Observability:Loki:Labels` | `{}` | تسميات ثابتة. أبقِها قليلة وذات تعدّدية منخفضة. |
| `Observability:Loki:Username` / `Password` / `Tenant` | لا يوجد | لـ Loki خلف بوابة. زوّد كلمة المرور عبر متغيرات البيئة. |
| `Observability:Correlation:HeaderName` | `X-Correlation-ID` | ترويسة الطلب التي يُقرأ منها معرّف الارتباط الوارد، وترويسة الاستجابة التي يُعاد فيها. |

يمكن تفعيل أكثر من مصرف في الوقت نفسه. وإبقاء مصرف الملفات مفعّلًا تحت وحدة الشحن يعني بقاء
السجل محفوظًا إذا تعطلت وحدة الشحن.

## `Serilog`

تُقرأ مستويات التسجيل فقط من هنا؛ بينما تُختار المصارف ضمن `Observability`.

```jsonc
"Serilog": {
  "MinimumLevel": {
    "Default": "Information",
    "Override": {
      "Microsoft.AspNetCore": "Warning",
      "Microsoft.EntityFrameworkCore.Database.Command": "Warning",
      "System.Net.Http.HttpClient": "Warning"
    }
  }
}
```

التجاوزات الثلاثة هي أيضًا القيم الافتراضية المدمجة. وتُبقى عبارات SQL الخاصة بـ EF Core عند مستوى
Warning لأن أسماء DN لربط الدليل وعمود الأسرار المشفّرة تمرّ عبر تلك العبارات.

## مفاتيح غير مستخدمة

`LdapBootstrap:EncryptedBindPasswordExample` في مثال Development لا يقرؤه أي شيء.
و`AllowedHosts` هو مرشّح المضيفات الخاص بـ ASP.NET Core (`*` افتراضيًا).

## إعدادات مخزّنة في قاعدة البيانات

تعيش بعض الإعدادات في قاعدة البيانات وتُغيَّر عبر API أو وحدة التحكم، من دون إعادة تشغيل:

| ماذا | أين | متى تُلتقط |
| --- | --- | --- |
| أدلة إضافية | `/api/v1/providers` | خلال 30 ثانية (ذاكرة التخزين المؤقت للتحليل) |
| تعيينات الأدوار | `/api/v1/role-mappings` | خلال 30 ثانية (ذاكرة التخزين المؤقت للصلاحيات) |
| ما يجوز لكل دور فعله | `/api/v1/roles` | خلال 30 ثانية |
| حدود المعدّل | `/api/v1/rate-limit-settings` | خلال 30 ثانية، مع بدء نوافذ جديدة |

## ما يوقف بدء التشغيل

| رسالة السجل (مختصرة) | الحل |
| --- | --- |
| `Jwt:Key is not set` / `…still the placeholder…` / `…shorter than 32 bytes…` | أنشئ مفتاحًا: `openssl rand -base64 48`. |
| `Encryption:Key is not set` / `…not valid base64` / `…decodes to N bytes…` | أنشئ مفتاحًا: `openssl rand -base64 32`. |
| `Database:Provider is not set` | `PostgreSql` مع نص اتصال، أو `Sqlite` للاحتفاظ بقاعدة بيانات من 0.2 أو أقدم. انظر [`Database`](#database-and-connectionstrings). |
| `Database:Provider is PostgreSql, and ConnectionStrings:DefaultConnection is not set` | سمِّ الخادم. |
| `Ldap:Security is Ldaps … and Ldap:Port is 389…` | استخدم 636، أو `Security: StartTls`، أو (عن قصد) `None`. |
| `Ldap:ProviderType is ActiveDirectory, which cannot use StartTls` | استخدم `Ldaps`، أو `StandardLdap`. |
| `ActiveDirectory … Windows` | استخدم `StandardLdap` على Linux/macOS. |
| `RoleMappings:GroupDns names the role 'X', which does not exist` | الأدوار هي `Admin` و`UserCreator` و`UserEditor` و`UserDeleter`. |
| `RoleMappings:GroupDns:X is '…', which is not a distinguished name` | أعطِ الـ DN الكامل. |
| `No role mapping grants the Admin role by distinguished name…` | عيّن `RoleMappings:GroupDns:Admin`. |
| إدخال `Cors:AllowedOrigins` مقتبس مع صيغته المصحّحة | استخدم أصلًا مجرّدًا. |
| مشكلة في `TrustedCaCertificatePath` | وجّهه إلى ملف PEM/DER قابل للقراءة. |
| `Console:Path is '…', and '…' has no index.html` | وجّهه إلى وحدة التحكم المبنية (`frontend/dist`)، أو أزِله لتقديم API وحده. |

يضم [استكشاف الأخطاء وإصلاحها](troubleshooting.md) المزيد، بما في ذلك الإخفاقات بعد بدء التشغيل.
