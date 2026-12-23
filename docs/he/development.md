---
title: "פיתוח"
parent: "עברית"
nav_order: 13
lang: he
dir: rtl
description: >-
  הארכיטקטורה של Nelsar.Axia, בנייה, בדיקות והמוסכמות שהבדיקות אוכפות.
---

# פיתוח

כיצד הקוד מאורגן, כיצד לבנות ולבדוק אותו, והמוסכמות שכל שינוי נדרש לעמוד בהן.
[CONTRIBUTING.md](https://github.com/Nelsar/Axia/blob/main/CONTRIBUTING.md) הוא הגרסה הקצרה עבור
pull requests.

## הגדרת סביבה

```bash
dotnet restore
npm --prefix frontend ci
cp Nelsar.Axia.Api/appsettings.json.example Nelsar.Axia.Api/appsettings.json
cp Nelsar.Axia.Api/appsettings.Development.json.example Nelsar.Axia.Api/appsettings.Development.json
docker compose -f deploy/dev/docker-compose.ldap.yml up -d --wait
```

לאחר מכן הגדירו את ה-API עבור הספרייה המקומית כפי שמתואר ב-[התקנה, נתיב 3](installation.md#path-3-from-source-against-the-local-test-directory),
והריצו:

```bash
dotnet run --project Nelsar.Axia.Api --launch-profile http     # ה-API בפורט :5063, Swagger ב-/swagger
npm --prefix frontend run dev                                   # המסוף בפורט :5500
```

הקובץ `.claude/launch.json` מתאר את שרת הפיתוח של המסוף עבור כלים הקוראים אותו.

## ארכיטקטורה

```
Api ──► Application ──► Domain
 │           ▲
 └──► Infrastructure ──┘        (all use Contracts)
```

| פרויקט | מכיל | רשאי להיות תלוי ב- |
| --- | --- | --- |
| `Nelsar.Axia.Domain` | ישויות (`RoleMapping`, `Provider`, …), אובייקטי ערך (`DistinguishedName`, `Email`, `EncryptedSecret`), קטלוג ההרשאות, שירותים טהורים (`UserPatternGenerator`) | כלום |
| `Nelsar.Axia.Contracts` | אובייקטי DTO, טיפוסי בקשה/תגובה, ממשקי מודולים (`IUsersModule`, …), חריגות החוצות שכבות | כלום |
| `Nelsar.Axia.Application` | תרחישי שימוש (use cases) כפקודות ושאילתות MediatR, מאמתים (validators), התנהגויות ה-pipeline, פתרון הרשאות ותפקידים, `PrivilegeGuard` | Domain, Contracts |
| `Nelsar.Axia.Infrastructure` | ספקי LDAP, `DefaultLdapProviderFactory`, `AppDbContext` ו-`AxiaDatabase` של EF Core, הצפנת AES-GCM, הנפקת JWT, תהליך העבודה ברקע עבור פעולות אצווה (bulk job worker) | Application, Domain, Contracts |
| `Nelsar.Axia.Migrations.PostgreSql`, `.Sqlite` | המיגרציות של כל מסד נתונים; ראו [מיגרציות מסד נתונים](#database-migrations) | Infrastructure |
| `Nelsar.Axia.Api` | בקרים (controllers), middleware (מזהה קורלציה, כותרת ספק, מטפל חריגות), CORS, הגבלת קצב (rate limiting), הגדרת Serilog, אתחול | כולם |

הבדיקה `LayerBoundaryTests` אוכפת את הגבולות הללו.

### נתיב של בקשה

```
HTTP ─► CorrelationIdMiddleware ─► CORS ─► rate limiter ─► JWT auth ─► ProviderHeaderMiddleware
     ─► controller ([Authorize(Policy = permission)]) ─► module (IUsersModule …) ─► MediatR
     ─► LoggingBehaviour ─► AuditBehaviour ─► AuthorizationBehaviour ─► ValidationBehaviour
     ─► handler ─► PrivilegeGuard (for writes to accounts/groups) ─► ILdapService ─► provider ─► directory
```

- **הרשאה (Authorization)** נבדקת פעמיים בכוונה: מדיניות הבקר, ו-`AuthorizationBehaviour` מתוך
  `IRequirePermission.RequiredPermission` של הבקשה. הבדיקה השנייה היא זו שקובעת; היא מכסה
  גם בקשות שאינן מגיעות דרך HTTP (משימות אצווה בתור, המורצות בשם המשתמש שהוסיף אותן לתור).
- **ביקורת (Audit)** יושבת מחוץ למנגנון ההרשאה, כך שגם ניסיונות שסורבו מתועדים. פקודות
  מצטרפות לכך באמצעות `IAuditedCommand`; בדיקה מחייבת שכל פקודה תעשה זאת.
- **שגיאות** הן חריגות דומיין (`DomainValidationException` → 400, `DomainNotFoundException` →
  404, `DomainConflictException` → 409, `PermissionDeniedException` → 403,
  `DirectoryUnavailableException` → 502, `FeatureNotImplementedException` → 501), הממופות באופן
  מרכזי על ידי `GlobalExceptionHandler`. בקרים אינם תופסים חריגות.

### גישה לספרייה

`ILdapService` (Application) → `ILdapProviderFactory` בוחר את הספק עבור הבקשה (כותרת,
הפעלה, מטמון) → `StandardLdapProvider` (Novell) או `ActiveDirectoryProvider`
(System.DirectoryServices). כל מה שספציפי לספרייה נמצא בתוך הספקים: מסננים, escaping,
שמות תכונות, אופן כתיבת סיסמה, דפדוף (paging).

### ממשק משתמש (Frontend)

React 19 + TypeScript (strict) + Vite. לוגיקה בתוך hooks, תגיות (markup) ברכיבים תצוגתיים
(presentational components), וחיבור ברכיבי container. אובייקטי DTO ב-`src/api/dto.ts` משקפים ידנית את `Nelsar.Axia.Contracts`.
פרטים: [frontend/README.md](https://github.com/Nelsar/Axia/blob/main/frontend/README.md).

## בנייה ובדיקות

מה ש-CI מריץ:

```bash
dotnet build Nelsar.Axia.sln -warnaserror
dotnet test
npm --prefix frontend run build      # בדיקת טיפוסים + בניית ייצור (production build)
```

הבנייה חייבת להיות נקייה מאזהרות. ה-CI מריץ גם את ההתחלה המהירה של Docker מקצה לקצה, CodeQL, ונכשל
במקרה של תלויות עם התראות אבטחה ידועות בחומרה גבוהה.

הבדיקות (xUnit, כ-780) מכסות, מעבר לבדיקות יחידה:

| תחום | דוגמאות |
| --- | --- |
| ארכיטקטורה | `LayerBoundaryTests` |
| הרשאות של כל תרחיש שימוש | `PermissionAuthorizationTests`, `UseCaseAuthorizationTests`, `BulkPermissionTests`, `PrivilegeGuardTests` |
| בידוד ספריות | `MultiDomainIntegrationTests`, `SelectableProvidersTests`, `DefaultLdapProviderFactoryTests` |
| הגדרות אבטחה | `DeploymentHardeningTests`, `CorsPolicyTests`, `ReverseProxyOptionsTests`, `DirectoryTlsTests`, `JwtSettingsTests` |
| מה מגיע ללוגים | `LogMaskingTests`, `ObservabilityTests`, `SecretAndFilterTests` |
| התנהגות HTTP | `*ControllerIntegrationTests` (דרך `ApiTestFactory`, סביבת `Testing`) |
| תרגומים | `ResourceMessageTests` |
| מסדי נתונים: הגדרת הספק, המיגרציות של כל אחד מהם, מעבר ביניהם | `DatabaseTests` (SQLite), `PostgreSqlTests` (שרת אמיתי; מדולג אלא אם `AXIA_TEST_POSTGRES` מציין שרת, כפי שה-CI עושה) |
| Active Directory מול שרת חי: חשבונות וקבוצות שנוצרו כחלק מ-AD, התחברות, מדיניות סיסמאות, הגנה ללא `adminCount` | `SambaAdTests` (בקר הדומיין Samba ב-`deploy/dev/samba`; מדולג אלא אם `AXIA_TEST_SAMBA` מציין אותו, כפי שה-CI עושה), `ProtectedSecurityIdentifiersTests` |

כדי להריץ את בדיקות PostgreSQL מקומית, מול השרת ב-`deploy/dev` או כל שרת אחר שלחשבון
מותר ליצור בו מסדי נתונים:

```bash
AXIA_TEST_POSTGRES="Host=localhost;Username=nelsar_axia;Password=nelsar-axia-dev;Database=nelsar_axia" dotnet test --filter PostgreSqlTests
```

ואת בדיקות Samba, מול בקר הדומיין ב-`deploy/dev` (ראו
[ספריית בדיקה מקומית](local-directory.md#samba-ad)), באמצעות `127.0.0.1` ולא `localhost`,
העלול להיפתר תחילה ל-`::1`:

```bash
AXIA_TEST_SAMBA=127.0.0.1:1636 AXIA_TEST_SAMBA_CA=samba-ca.crt dotnet test --filter SambaAdTests
```

בדיקות האינטגרציה קוראות את `Nelsar.Axia.Api/appsettings.json` אם הוא קיים. בדיקה אחת מצפה
ש-`Ldap:Server` לא יהיה מוגדר; ראו [פתרון תקלות ← בדיקות](troubleshooting.md#tests).

אין בדיקות מול ספרייה חיה; פרוטוקול LDAP מדומה בגבול הספק.
[ספריית הבדיקה המקומית](local-directory.md) מיועדת לבדיקות ידניות ולחקירה.

### תוכנית ההתקנה ל-Windows

`deploy/windows` בונה את קובץ ה-MSI המתואר ב-[תוכנית ההתקנה ל-Windows](installation-windows.md), באמצעות
[WiX 5](https://docs.firegiant.com/wix/), ש-`dotnet build` מוריד. ב-Windows בלבד, ואינה
חלק מ-`Nelsar.Axia.sln`. משורש המאגר, עבור `x64` או `arm64`:

```powershell
cd frontend; $env:VITE_API_SAME_ORIGIN = "true"; npm ci; npm run build; cd ..
dotnet publish Nelsar.Axia.Api -c Release -r win-x64 --self-contained -p:AxiaConsoleDist=../frontend/dist -o artifacts/publish/win-x64
dotnet build deploy/windows/Nelsar.Axia.Installer.wixproj -c Release -p:Platform=x64 -p:AxiaPublishDir=artifacts/publish/win-x64 -o artifacts/msi
```

התוצר הוא `artifacts/msi/Nelsar.Axia-<version>-x64.msi`, עם מספר גרסה מתוך
`Directory.Build.props`. הבנייה נעצרת אם הפלטפורמה, תוצר הפרסום (publish) או המסוף שבתוכו
חסרים.

מה שהחבילה מבצעת במכונה נבדק על ידי `deploy/windows/test-install.ps1`, שתהליך העבודה
*Installers* מריץ בכל pull request הנוגע ל-API או לתוכנית ההתקנה: התקנה עם
הגדרות, השירות רץ תחת `NT SERVICE\NelsarAxia`, המסוף וה-API מגיבים, קובץ
ההגדרות סגור בפני כל השאר, שדרוג שומר על המפתחות, והסרת התקנה שומרת על הנתונים.
הבדיקה מתקינה שירות בפועל, לכן הריצו אותה בעצמכם רק על מכונה שניתן למחוק.

קובץ ההגדרות נכתב על ידי ה-API עצמו — `Nelsar.Axia.Api init-settings <path>
[Section:Key=value]…`, שהחבילה מריצה כפעולה מותאמת (custom action) — ולכן מה שהוא כותב נבדק
בבדיקות יחידה ב-`SettingsFileTests` ולא בתוך WiX.

## מיגרציות מסד נתונים

המודל — `AppDbContext` והתצורות תחת `Persistence/Configurations` — הוא אחיד, ואינו
יודע על איזה מסד נתונים הוא רץ. המיגרציות הן לכל מסד נתונים בנפרד, משום שמיגרציה היא SQL
עבור מנוע אחד: `Nelsar.Axia.Migrations.PostgreSql/Migrations` ו-`Nelsar.Axia.Migrations.Sqlite/Migrations`.
`AxiaDatabase` בוחר את הסט ש-`Database:Provider` מציין, וה-API מחיל אותו בעת העלייה.

שינוי במודל דורש מיגרציה **בכל אחד מהם**, תחת אותו שם. כל פרויקט הוא פרויקט אתחול (startup project)
בפני עצמו, עם `DesignTimeContextFactory` שמכיר את מסד הנתונים שלו, כך ששום דבר אינו צריך
לרוץ:

```bash
dotnet tool install -g dotnet-ef        # חד-פעמי
dotnet ef migrations add <Name> --project Nelsar.Axia.Migrations.PostgreSql --startup-project Nelsar.Axia.Migrations.PostgreSql
dotnet ef migrations add <Name> --project Nelsar.Axia.Migrations.Sqlite --startup-project Nelsar.Axia.Migrations.Sqlite
```

`EachDatabasesMigrations_DescribeTheModel` נכשל כאשר אחד הסטים מפגר אחרי המודל. קראו את מה
שנוצר: השניים יהיו שונים במקומות שבהם המנועים שונים. מיגרציות נתונים הנכתבות כ-SQL חייבות
להיכתב עבור כל אחד מהם.

מיגרציה המשנה התנהגות עבור מסדי נתונים קיימים (כפי שעשו `RevokeAccidentalDefaultGrants` ו-`AddProviderSecurity`)
דורשת הערת שדרוג ב-README.

### מסד נתונים נוסף

`DatabaseProvider` מפרט את מסדי הנתונים. כדי להוסיף אחד: חבילת ספק ה-EF Core שלו ב-Infrastructure,
ערך ב-enum ומקרה ב-`AxiaDatabase.UseAxiaDatabase`, פרויקט
`Nelsar.Axia.Migrations.<Name>` הבנוי כמו השניים האחרים עם
`DesignTimeContextFactory` משלו, עם הפניה אליו מה-API והעתקה ב-`Dockerfile`, והמיגרציה הראשונית
שלו. כל מה שמנוע אחד צריך ואסור שיהיה במנוע אחר נכנס ל-`AppDbContext.OnModelCreating`,
מאחורי `Database.Is…()`, כפי שעושים חותמת הזמן של הביקורת ב-SQLite והמרת ה-UTC של PostgreSQL.
`copy-database` מעביר פריסה קיימת אליו.

## הוספת רכיבים

### נקודת קצה (Endpoint)

1. טיפוס בקשה/תגובה ב-`Contracts` אם הוא חוצה את הגבול.
2. פקודה או שאילתה ב-`Application/Features/<Area>`, מסוג `internal`, המממשת
   `IRequirePermission` (וגם `IAuditedCommand` עבור שינוי), עם מאמת FluentValidation.
3. מתודת מודול ב-`Application/Modules`, ופעולת בקר עם
   `[Authorize(Policy = Permissions.X)]`.
4. בדיקות הרשאה (סירוב כאשר מנותקים, סירוב ללא ההרשאה, הסירוב אינו
   מציין אותה), ובדיקות התנהגות.
5. טקסט למשתמש בקובצי ה-`.resx`, בכל השפות.
6. ה-DTO ב-`frontend/src/api/dto.ts` ומתודה ב-`frontend/src/api/index.ts`.
7. תיעוד זה: [api.md](api.md) ו-[features.md](features.md).

### הרשאה

הוסיפו אותה ל-`Domain/Authorization/Permissions.cs` (ול-`All`), החליטו על הרשאות ברירת המחדל שלה
ב-`DbInitializer.DefaultGrants`, וזכרו שמסדי נתונים קיימים אינם מקבלים הרשאות ברירת מחדל חדשות
באופן אוטומטי: נדרשת מיגרציה או הערת שדרוג. עדכנו את [access-control.md](access-control.md).

### הגדרה

מחלקת אפשרויות עם `SectionName`, אימות (`IValidateOptions`, `ValidateOnStart`) המציין
את המפתח ואת התיקון, קובץ ה-`.example`, ואת [configuration.md](configuration.md).

### שפה

קובץ אחד `frontend/src/lib/i18n/messages.<code>.ts` (מוקלד עם טיפוסים מול אנגלית, כך שמפתח חסר מכשיל
את `tsc`) ושלושה קובצי `.resx` (`ApplicationMessages`, `ApiMessages`, `DomainMessages`).

## מוסכמות

המוסכמות שבדיקה אוכפת נמצאות ב-
[CONTRIBUTING.md](https://github.com/Nelsar/Axia/blob/main/CONTRIBUTING.md#conventions-worth-knowing-before-you-write).
השאר, בקצרה:

- אין טקסט הפונה למשתמש בתוך הקוד; אין לוגיקה המשווה טקסט מתורגם.
- הערות והודעות commit באנגלית; הודעות commit מסבירות מדוע.
- אין שמות מארחים, דומיינים, שמות התחברות או סיסמאות אמיתיים בשום מקום במאגר, בבדיקות או בהערות.
  השתמשו ב-`example.com` / `example.org`.
- CSS: מאפיינים לוגיים בלבד (`margin-inline-start`, לא `margin-left`), לתמיכה בשפות מימין לשמאל.
- כל שינוי התנהגות מגיע עם בדיקה שנכשלת בלעדיו.
