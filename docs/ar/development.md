---
title: "التطوير"
parent: "العربية"
nav_order: 13
lang: ar
dir: rtl
description: >-
  البنية المعمارية لـ Nelsar.Axia، والبناء، والاختبار، والاصطلاحات التي تفرضها الاختبارات.
---

# التطوير

كيفية تنظيم الشيفرة البرمجية، وكيفية بنائها واختبارها، والاصطلاحات التي يُلزم بها كل تغيير.
ملف [CONTRIBUTING.md](https://github.com/Nelsar/Axia/blob/main/CONTRIBUTING.md) هو النسخة المختصرة
لطلبات السحب.

## الإعداد

```bash
dotnet restore
npm --prefix frontend ci
cp Nelsar.Axia.Api/appsettings.json.example Nelsar.Axia.Api/appsettings.json
cp Nelsar.Axia.Api/appsettings.Development.json.example Nelsar.Axia.Api/appsettings.Development.json
docker compose -f deploy/dev/docker-compose.ldap.yml up -d --wait
```

ثم اضبط إعدادات واجهة API للدليل المحلي كما في [التثبيت، المسار 3](installation.md#path-3-from-source-against-the-local-test-directory)،
وشغّل:

```bash
dotnet run --project Nelsar.Axia.Api --launch-profile http     # واجهة API على :5063، وSwagger على /swagger
npm --prefix frontend run dev                                   # وحدة التحكم على :5500
```

يصف الملف `.claude/launch.json` خادم التطوير الخاص بوحدة التحكم للأدوات التي تقرؤه.

## البنية المعمارية

```
Api ──► Application ──► Domain
 │           ▲
 └──► Infrastructure ──┘        (all use Contracts)
```

| المشروع | يحتوي على | قد يعتمد على |
| --- | --- | --- |
| `Nelsar.Axia.Domain` | الكيانات (`RoleMapping`، و`Provider`، …)، وكائنات القيمة (`DistinguishedName`، و`Email`، و`EncryptedSecret`)، وكتالوج الصلاحيات، والخدمات النقية (`UserPatternGenerator`) | لا شيء |
| `Nelsar.Axia.Contracts` | كائنات نقل البيانات (DTOs)، وأنواع الطلبات والاستجابات، وواجهات الوحدات (`IUsersModule`، …)، والاستثناءات العابرة للطبقات | لا شيء |
| `Nelsar.Axia.Application` | حالات الاستخدام كأوامر واستعلامات MediatR، وأدوات التحقق، وسلوكيات مسار المعالجة (pipeline behaviours)، وحل الصلاحيات والأدوار، و`PrivilegeGuard` | Domain, Contracts |
| `Nelsar.Axia.Infrastructure` | مزوّدو LDAP، و`DefaultLdapProviderFactory`، و`AppDbContext` و`AxiaDatabase` في EF Core، وتشفير AES-GCM، وإصدار JWT، وعامل المهام المجمعة | Application, Domain, Contracts |
| `Nelsar.Axia.Migrations.PostgreSql`, `.Sqlite` | ترحيلات كل قاعدة بيانات؛ راجع [ترحيلات قاعدة البيانات](#database-migrations) | Infrastructure |
| `Nelsar.Axia.Api` | وحدات التحكم (Controllers)، والبرمجيات الوسيطة (معرّف الارتباط، وترويسة المزوّد، ومعالج الاستثناءات)، وCORS، وتحديد المعدل، وإعداد Serilog، وبدء التشغيل | الكل |

تفرض اختبارات `LayerBoundaryTests` هذه القواعد.

### مسار الطلب

```
HTTP ─► CorrelationIdMiddleware ─► CORS ─► rate limiter ─► JWT auth ─► ProviderHeaderMiddleware
     ─► controller ([Authorize(Policy = permission)]) ─► module (IUsersModule …) ─► MediatR
     ─► LoggingBehaviour ─► AuditBehaviour ─► AuthorizationBehaviour ─► ValidationBehaviour
     ─► handler ─► PrivilegeGuard (for writes to accounts/groups) ─► ILdapService ─► provider ─► directory
```

- **التفويض (Authorization)** يُفحص مرتين عمدًا: سياسة وحدة التحكم، و`AuthorizationBehaviour` انطلاقًا من
  `IRequirePermission.RequiredPermission` الخاص بالطلب. الفحص الثاني هو المُعتمَد؛ وهو يغطي أيضًا
  الطلبات التي لا تمر عبر HTTP (المهام المجمعة الموضوعة في قائمة الانتظار، التي تُنفَّذ بصلاحيات الشخص الذي وضعها في القائمة).
- **التدقيق (Audit)** يقع خارج نطاق التفويض، بحيث تُسجَّل المحاولات المرفوضة أيضًا. تشترك الأوامر فيه عبر
  `IAuditedCommand`؛ ويُلزم أحد الاختبارات كل أمر بذلك.
- **الأخطاء** هي استثناءات نطاق (`DomainValidationException` ← 400، و`DomainNotFoundException` ←
  404، و`DomainConflictException` ← 409، و`PermissionDeniedException` ← 403،
  و`DirectoryUnavailableException` ← 502، و`FeatureNotImplementedException` ← 501)، وتُحوَّل مركزيًا
  بواسطة `GlobalExceptionHandler`. ولا تلتقط وحدات التحكم الاستثناءات.

### الوصول إلى الدليل

`ILdapService` (في Application) ← يختار `ILdapProviderFactory` المزوّد المناسب للطلب (من الترويسة،
أو الجلسة، أو ذاكرة التخزين المؤقت) ← `StandardLdapProvider` (مكتبة Novell) أو `ActiveDirectoryProvider`
(مكتبة System.DirectoryServices). كل ما يخص الدليل يعيش داخل المزوّدين: عوامل التصفية، وتهريب الأحرف،
وأسماء السمات، ووضع كتابة كلمة المرور، وترقيم الصفحات.

### الواجهة الأمامية

React 19 + TypeScript (strict) + Vite. المنطق في الخطافات (hooks)، وهيكل العرض في مكونات العرض،
والربط في الحاويات. تحاكي كائنات نقل البيانات في `src/api/dto.ts` مشروع `Nelsar.Axia.Contracts` يدويًا.
التفاصيل: [frontend/README.md](https://github.com/Nelsar/Axia/blob/main/frontend/README.md).

## البناء والاختبار

ما يشغّله التكامل المستمر (CI):

```bash
dotnet build Nelsar.Axia.sln -warnaserror
dotnet test
npm --prefix frontend run build      # التحقق من الأنواع + بناء الإنتاج
```

يجب أن يكون البناء خاليًا من التحذيرات. يشغّل CI أيضًا البدء السريع بـ Docker من البداية إلى النهاية، وCodeQL،
ويفشل عند وجود تبعيات ذات ثغرات معروفة عالية الخطورة.

تغطي الاختبارات (xUnit، نحو 780 اختبارًا)، بالإضافة إلى اختبارات الوحدات:

| المجال | أمثلة |
| --- | --- |
| البنية المعمارية | `LayerBoundaryTests` |
| تفويض كل حالة استخدام | `PermissionAuthorizationTests`, `UseCaseAuthorizationTests`, `BulkPermissionTests`, `PrivilegeGuardTests` |
| عزل الأدلة | `MultiDomainIntegrationTests`, `SelectableProvidersTests`, `DefaultLdapProviderFactoryTests` |
| إعدادات الأمان | `DeploymentHardeningTests`, `CorsPolicyTests`, `ReverseProxyOptionsTests`, `DirectoryTlsTests`, `JwtSettingsTests` |
| ما يصل إلى السجلات | `LogMaskingTests`, `ObservabilityTests`, `SecretAndFilterTests` |
| سلوك HTTP | `*ControllerIntegrationTests` (عبر `ApiTestFactory`، البيئة `Testing`) |
| الترجمات | `ResourceMessageTests` |
| قواعد البيانات: إعداد المزوّد، وترحيلات كل منها، والانتقال بينها | `DatabaseTests` (SQLite)، و`PostgreSqlTests` (خادم فعلي؛ يُتخطى ما لم يحدّده `AXIA_TEST_POSTGRES`، وهو ما يفعله CI) |
| Active Directory مقابل خادم حي: إنشاء الحسابات والمجموعات كما في AD، وتسجيل الدخول، وسياسة كلمة المرور، والحماية بدون `adminCount` | `SambaAdTests` (وحدة تحكم نطاق Samba في `deploy/dev/samba`؛ يُتخطى ما لم يحدّده `AXIA_TEST_SAMBA`، وهو ما يفعله CI)، و`ProtectedSecurityIdentifiersTests` |

لتشغيل اختبارات PostgreSQL محليًا، مقابل الخادم في `deploy/dev` أو أي خادم آخر يملك الحساب صلاحية
إنشاء قواعد بيانات عليه:

```bash
AXIA_TEST_POSTGRES="Host=localhost;Username=nelsar_axia;Password=nelsar-axia-dev;Database=nelsar_axia" dotnet test --filter PostgreSqlTests
```

واختبارات Samba، مقابل وحدة تحكم النطاق في `deploy/dev` (راجع
[دليل الاختبار المحلي](local-directory.md#samba-ad))، عبر `127.0.0.1` بدلًا من `localhost`،
الذي قد يُحل إلى `::1` أولًا:

```bash
AXIA_TEST_SAMBA=127.0.0.1:1636 AXIA_TEST_SAMBA_CA=samba-ca.crt dotnet test --filter SambaAdTests
```

تقرأ اختبارات التكامل ملف `Nelsar.Axia.Api/appsettings.json` إذا كان موجودًا. يتوقع أحد الاختبارات
ألا يكون `Ldap:Server` مضبوطًا؛ راجع [استكشاف الأخطاء وإصلاحها ← الاختبارات](troubleshooting.md#tests).

لا توجد اختبارات مقابل دليل حي؛ تُحاكى عمليات LDAP عند حد المزوّد. ويُستخدم
[دليل الاختبار المحلي](local-directory.md) للاختبار اليدوي والاستكشافي.

### مثبّت Windows

يبني `deploy/windows` حزمة MSI الموصوفة في [مثبّت Windows](installation-windows.md)، باستخدام
[WiX 5](https://docs.firegiant.com/wix/)، التي يجلبها `dotnet build`. يعمل على Windows فقط، وليس
جزءًا من `Nelsar.Axia.sln`. من جذر المستودع، لمعمارية `x64` أو `arm64`:

```powershell
cd frontend; $env:VITE_API_SAME_ORIGIN = "true"; npm ci; npm run build; cd ..
dotnet publish Nelsar.Axia.Api -c Release -r win-x64 --self-contained -p:AxiaConsoleDist=../frontend/dist -o artifacts/publish/win-x64
dotnet build deploy/windows/Nelsar.Axia.Installer.wixproj -c Release -p:Platform=x64 -p:AxiaPublishDir=artifacts/publish/win-x64 -o artifacts/msi
```

تكون النتيجة الملف `artifacts/msi/Nelsar.Axia-<version>-x64.msi`، مُرقَّمًا من
`Directory.Build.props`. يتوقف البناء إذا كان النظام الأساسي أو مخرجات النشر أو وحدة التحكم بداخلها
مفقودة.

ما تفعله الحزمة على الجهاز يتحقق منه السكربت `deploy/windows/test-install.ps1`، الذي يشغّله
سير عمل *Installers* عند كل طلب سحب يمس واجهة API أو المثبّت: التثبيت بالإعدادات،
وتشغيل الخدمة باسم `NT SERVICE\NelsarAxia`، واستجابة وحدة التحكم وواجهة API،
وإغلاق ملف الإعدادات عن الجميع عداها، والترقية مع الإبقاء على المفاتيح، وإلغاء التثبيت مع الإبقاء على البيانات.
إنه يثبّت خدمة فعلية، لذا لا تشغّله بنفسك إلا على جهاز يمكنك التخلص منه.

تكتب واجهة API ملف الإعدادات بنفسها — عبر الأمر `Nelsar.Axia.Api init-settings <path>
[Section:Key=value]…`، الذي تشغّله الحزمة كإجراء مخصص — ولذلك يُختبَر ما يكتبه باختبارات
الوحدات في `SettingsFileTests` بدلًا من WiX.

## ترحيلات قاعدة البيانات

النموذج — `AppDbContext` والتهيئات ضمن `Persistence/Configurations` — واحد، ولا يعرف
على أي قاعدة بيانات يعمل. أما الترحيلات فهي مخصصة لكل قاعدة بيانات، لأن الترحيل هو SQL
لمحرك واحد: `Nelsar.Axia.Migrations.PostgreSql/Migrations` و
`Nelsar.Axia.Migrations.Sqlite/Migrations`. يختار `AxiaDatabase` المجموعة التي يسمّيها `Database:Provider`،
وتطبّقها واجهة API عند بدء التشغيل.

يتطلب أي تغيير على النموذج ترحيلًا **في كلٍّ منهما**، بالاسم نفسه. كل مشروع هو مشروع البدء الخاص به،
مع `DesignTimeContextFactory` يعرف قاعدة بياناته، لذا لا يلزم تشغيل أي شيء:

```bash
dotnet tool install -g dotnet-ef        # لمرة واحدة
dotnet ef migrations add <Name> --project Nelsar.Axia.Migrations.PostgreSql --startup-project Nelsar.Axia.Migrations.PostgreSql
dotnet ef migrations add <Name> --project Nelsar.Axia.Migrations.Sqlite --startup-project Nelsar.Axia.Migrations.Sqlite
```

يفشل الاختبار `EachDatabasesMigrations_DescribeTheModel` عندما تكون إحدى المجموعتين متأخرة عن النموذج. اقرأ ما تم
توليده: سيختلف الاثنان حيث يختلف المحركان. ويجب كتابة ترحيلات البيانات المكتوبة بصيغة SQL
لكل منهما على حدة.

يحتاج الترحيل الذي يغيّر السلوك لقواعد البيانات القائمة (كما فعل `RevokeAccidentalDefaultGrants`
و`AddProviderSecurity`) إلى ملاحظة ترقية في ملف README.

### قاعدة بيانات أخرى

يسرد `DatabaseProvider` قواعد البيانات. لإضافة قاعدة بيانات جديدة: حزمة مزوّد EF Core الخاصة بها في
Infrastructure، وقيمة في التعداد (enum) وحالة في `AxiaDatabase.UseAxiaDatabase`، ومشروع
`Nelsar.Axia.Migrations.<Name>` يُنشأ مثل المشروعين الآخرين مع `DesignTimeContextFactory` خاص به،
ومشار إليه من واجهة API ومنسوخ في `Dockerfile`، وترحيله الأولي. وأي شيء يحتاجه محرك ولا ينبغي أن يكون لدى آخر
يوضع في `AppDbContext.OnModelCreating`، خلف `Database.Is…()`، كما هو الحال مع الطابع الزمني للتدقيق في SQLite وتحويل UTC في PostgreSQL.
وينقل الأمر `copy-database` نشرًا قائمًا إليها.

## إضافة عناصر جديدة

### نقطة نهاية (Endpoint)

1. نوع طلب/استجابة في `Contracts` إذا كان يعبر الحد الفاصل.
2. أمر أو استعلام في `Application/Features/<Area>`، يكون `internal`، ويطبّق
   `IRequirePermission` (و`IAuditedCommand` للتغييرات)، مع أداة تحقق FluentValidation.
3. دالة وحدة في `Application/Modules`، وإجراء وحدة تحكم مع
   `[Authorize(Policy = Permissions.X)]`.
4. اختبارات التفويض (الرفض عند تسجيل الخروج، والرفض دون الصلاحية، وألا يذكر الرفض
   اسمها)، واختبارات السلوك.
5. النصوص الموجّهة للمستخدم في موارد `.resx`، بجميع اللغات.
6. كائن نقل البيانات (DTO) في `frontend/src/api/dto.ts` ودالة في `frontend/src/api/index.ts`.
7. هذا التوثيق: [api.md](api.md) و[features.md](features.md).

### صلاحية

أضفها إلى `Domain/Authorization/Permissions.cs` (و`All`)، وحدّد منحها الافتراضية في
`DbInitializer.DefaultGrants`، وتذكّر أن قواعد البيانات القائمة لا تحصل على المنح الافتراضية الجديدة
تلقائيًا: فهي تحتاج إلى ترحيل أو ملاحظة ترقية. وحدّث [access-control.md](access-control.md).

### إعداد

فئة خيارات تحتوي على `SectionName`، وتحققًا (`IValidateOptions`, `ValidateOnStart`) يسمّي
المفتاح والحل، وملف `.example`، و[configuration.md](configuration.md).

### لغة

ملف `frontend/src/lib/i18n/messages.<code>.ts` واحد (مُنمّط مقابل الإنجليزية، بحيث يؤدي فقدان أي مفتاح إلى فشل
`tsc`) وثلاثة ملفات `.resx` (`ApplicationMessages`، و`ApiMessages`، و`DomainMessages`).

## الاصطلاحات

الاصطلاحات التي يفرضها اختبار موجودة في
[CONTRIBUTING.md](https://github.com/Nelsar/Axia/blob/main/CONTRIBUTING.md#conventions-worth-knowing-before-you-write).
وبقيتها، باختصار:

- لا نصوص موجّهة للمستخدم داخل الشيفرة البرمجية؛ ولا منطق يقارن نصوصًا مترجمة.
- التعليقات ورسائل الالتزام (commit messages) بالإنجليزية؛ وتوضح رسائل الالتزام السبب.
- لا أسماء مضيفين حقيقية أو نطاقات أو أسماء دخول أو كلمات مرور في أي مكان بالمستودع أو الاختبارات أو التعليقات.
  استخدم `example.com` / `example.org`.
- CSS: الخصائص المنطقية فقط (`margin-inline-start`، وليس `margin-left`)، لدعم اللغات
  من اليمين إلى اليسار.
- كل تغيير في السلوك يرافقه اختبار يفشل بدونه.
