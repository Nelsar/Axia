---
title: "מדריך הגדרות"
parent: "עברית"
nav_order: 6
lang: he
dir: rtl
description: >-
  כל הגדרה של Nelsar.Axia, ערך ברירת המחדל שלה, והתצורות שבהן ה-API מסרב לעלות.
---

# מדריך הגדרות

כל הגדרה שה-API קורא, ערך ברירת המחדל שלה, ומה שהוא מסרב לקבל.

## כיצד ההגדרות נקראות

תצורה תקנית של ASP.NET Core, בסדר הבא, כאשר מקורות מאוחרים יותר גוברים:

1. `Nelsar.Axia.Api/appsettings.json`
2. `Nelsar.Axia.Api/appsettings.{Environment}.json`, לדוגמה `appsettings.Development.json`
3. הקובץ המצוין על ידי `--SettingsFile <path>`, כאשר ה-API מופעל עם דגל זה
4. משתני סביבה
5. ארגומנטים משורת הפקודה

אף אחד מקובצי ה-JSON אינו נמצא במאגר; העתיקו אותם מקובצי ה-`.example` שלצדם. הקבצים מקבלים
הערות `//`.

**`--SettingsFile`** שומר את ההגדרות מחוץ לתיקיית הקבצים הבינאריים, וזה מה שעותק מותקן צריך:
[תוכנית ההתקנה ל-Windows](installation-windows.md) מפעילה את השירות שלה עם
`--SettingsFile "%ProgramData%\Nelsar.Axia\appsettings.json"`. קובץ שצוין ואינו קיים עוצר את
ההפעלה. הפקודה `Nelsar.Axia.Api init-settings <path> [Section:Key=value]…` יוצרת קובץ כזה —
`Jwt:Key` ו-`Encryption:Key` חדשים, SQLite, מסד הנתונים והלוגים לצד הקובץ, פורט 8080 — או מעדכנת
קובץ קיים: היא מוסיפה את מה שחסר, כותבת את ההגדרות שסופקו, ומשאירה את כל השאר, ובראש ובראשונה
את המפתחות, כפי שהיה. היא אינה שומרת הערות `//` בעת כתיבה מחדש של קובץ. גם `copy-database`
מקבלת `--SettingsFile`.

**משתני סביבה** משתמשים בקו תחתון כפול עבור כל רמת קינון, ובאינדקס עבור איברים במערך:

```bash
Ldap__Server=dc01.corp.example.com
RoleMappings__GroupDns__Admin="CN=Axia-Admins,OU=Groups,DC=corp,DC=example,DC=com"
Cors__AllowedOrigins__0=https://axia.example.com
DirectoryProtection__ProtectedGroups__0="cn=axia-admins,ou=groups,dc=example,dc=org"
```

**שם הסביבה** מגיע מ-`ASPNETCORE_ENVIRONMENT` (ברירת מחדל `Production`). הוא קובע האם
`appsettings.Development.json` נקרא, האם Swagger מוגש (ב-Development בלבד), והאם HSTS נשלח
(בכל סביבה מלבד Development).

**תמונת קונטיינר לעולם אינה מכילה `appsettings.json`.** `.dockerignore` משאיר אותו, את מסד הנתונים
ואת הלוגים מחוץ לתמונה, כך שהסודות שבהם לא יוכלו לעבור איתה. הגדירו קונטיינר דרך משתני סביבה
או קובץ מחובר (mounted).

**ההגדרות נבדקות בעת ההפעלה.** רוב הטעויות עוצרות את ה-API לפני שהוא מקבל בקשה כלשהי, עם
שורת לוג שמציינת את ההגדרה ואת התיקון. ראו [מה שעוצר את ההפעלה](#what-stops-startup).

## אינדקס מהיר

| מקטע | נדרש | מטרה |
| --- | --- | --- |
| [`Jwt`](#jwt) | **כן** (`Key`) | חתימת אסימונים (tokens) |
| [`Encryption`](#encryption) | **כן** (`Key`) | הצפנת סיסמאות bind שמורות |
| [`Ldap`](#ldap) | **כן** בפועל | ספריית ברירת המחדל |
| [`RoleMappings`](#rolemappings) | **כן** (`GroupDns:Admin`) | אילו קבוצות מקבלות איזה תפקיד |
| [`DirectoryProtection`](#directoryprotection) | ב-OpenLDAP | קבוצות שרק Admin רשאי לשנות |
| [`Database`](#database-and-connectionstrings) | **כן** (`Provider`) | איזה מסד נתונים |
| [`ConnectionStrings`](#database-and-connectionstrings) | **כן** עם PostgreSQL | היכן הוא נמצא |
| [`Auth`](#auth) | לא | רישום עצמי |
| [`Cors`](#cors) | כאשר המסוף אינו ב-localhost | אילו אתרים רשאים לקרוא ל-API |
| [`ReverseProxy`](#reverseproxy) | מאחורי פרוקסי | על ה-`X-Forwarded-*` של מי לסמוך |
| [`Https`](#https) | כאשר ה-API מחזיק את התעודה | הפניה מ-HTTP ל-HTTPS |
| [`Console`](#console) | לא | הגשת המסוף מתוך ה-API עצמו |
| [`Observability`](#observability) | לא | יעדי לוגים ומזהי מתאם (correlation IDs) |
| [`Serilog`](#serilog) | לא | רמות לוגים |

## `Jwt`

| מפתח | ברירת מחדל | תיאור |
| --- | --- | --- |
| `Jwt:Key` | אין, **חובה** | מפתח חתימה HMAC-SHA256 עבור אסימוני bearer. לפחות 32 בתים (UTF-8). צרו עם `openssl rand -base64 48`. |
| `Jwt:Issuer` | `Nelsar.Axia.Api` | נכתב לכל אסימון ונדרש בחזרה. |
| `Jwt:Audience` | `Nelsar.Axia.Api` | אותו דבר, עבור תביעת הקהל (audience claim). |
| `Jwt:ExpiresInMinutes` | `60` | אורך חיי האסימון. לא ניתן לשלול אסימונים, לכן זהו משך הזמן שבו אסימון גנוב נשאר שמיש. השבתת החשבון בספרייה מסיימת את ההפעלה שלו מוקדם יותר, תוך 30 שניות (ראו [בקרת גישה](access-control.md#sessions-and-tokens)). |

נדחה בעת ההפעלה: מפתח חסר, מפתח המכיל `CHANGE_ME` (מציין המיקום שפורסם), מפתח הקצר מ-32 בתים,
`Issuer` או `Audience` ריקים, אורך חיים של פחות מדקה אחת.

שינוי המפתח מנתק את כולם: אסימונים קיימים אינם עוברים אימות עוד.

## `Encryption`

| מפתח | ברירת מחדל | תיאור |
| --- | --- | --- |
| `Encryption:Key` | אין, **חובה** | Base64 של מפתח AES באורך 16, 24 או 32 בתים. משמש עם AES-GCM להצפנת סיסמאות ה-bind של ספריות השמורות במסד הנתונים. צרו עם `openssl rand -base64 32`. |

נדחה בעת ההפעלה: חסר, מציין מקום `CHANGE_ME`, אינו base64 תקין, או אורך שגוי.

אין הליך סבב מפתחות (rotation). עם מפתח אחר, כל סיסמת bind שמורה הופכת לבלתי קריאה; הספריות
המושפעות מדווחות על כך (במקום לקרוס) עד שכל סיסמה מוזנת מחדש.

## `Ldap`

ספריית ברירת המחדל, המשמשת כל בקשה שאינה מציינת ספרייה אחרת.

| מפתח | ברירת מחדל | תיאור |
| --- | --- | --- |
| `Ldap:Server` | ריק | שם מארח או כתובת. עבור LDAPS ו-StartTLS הוא חייב להתאים לשם בתעודת השרת. ערך ריק משמעו שאין ספריית ברירת מחדל (כל הספריות מגיעות ממסד הנתונים); התחברות ללא ספרייה מחזירה אז `502` "no server configured". |
| `Ldap:Security` | `Ldaps` | `Ldaps` (TLS מהבית הראשון), `StartTls` (חיבור גלוי שמשודרג; נכשל במקום להמשיך ללא הצפנה), או `None` (LDAP גלוי; כל סיסמה עוברת ברשת בצורה קריאה; נרשם כאזהרה בכל חיבור). |
| `Ldap:Port` | `636` עבור `Ldaps`; `389` עבור `StartTls`/`None` | השאירו ריק עבור הפורט התקני. פורט שסותר את המצב עוצר את ההפעלה (LDAPS ב-389, StartTLS/None ב-636). `3268`/`3269` (Global Catalog) מתקבלים אך **לקריאה בלבד**: כל כתיבה נדחית. |
| `Ldap:TrustedCaCertificatePath` | ריק | קובץ PEM או DER עם רשות אישורים (CA) (או התעודה של שרת החתום-עצמית) שיש לסמוך עליו בנוסף למאגר מערכת ההפעלה. חל על כל ספריית `StandardLdap`, כולל אלה שבמסד הנתונים. שם המארח עדיין נבדק; לא ניתן לכבות את האימות. קובץ שאינו קריא עוצר את ההפעלה. |
| `Ldap:BaseDn` | ריק | היכן שמתחילים החיפושים. גם המקום שבו **נוצרים חשבונות חדשים** (ראו [ספריות](directories.md#what-the-application-writes)). |
| `Ldap:AdminUsername` | ריק | חשבון ה-bind: DN (`cn=admin,dc=example,dc=org`), או עבור AD גם UPN (`svc-axia@corp.example.com`). כל פעולה מתבצעת איתו. לעולם לא ניתן לשנות אותו דרך היישום; הגנה זו מזהה אותו לפי DN או לפי תכונות ההתחברות שלו, לכן הימנעו מהצורה `DOMAIN\name`, ש-AD מקבל אך ההגנה אינה יכולה להתאים. |
| `Ldap:AdminPassword` | ריק | הסיסמה שלו. השאירו אותה מחוץ לקבצים בסביבת ייצור: `Ldap__AdminPassword`. |
| `Ldap:UserSearchFilter` | `(&(objectClass=person)(\|(uid={0})(sAMAccountName={0})(userPrincipalName={0})(mail={0})))` | כיצד שם משתמש שהוקלד בהתחברות מאותר, מנוסה תחילה. `{0}` מוחלף בשם המשתמש המוזן לאחר escape. ברירת המחדל מכסה OpenLDAP (`uid`), AD (`sAMAccountName`, `userPrincipalName`) ודוא"ל. כאשר אינו מוצא דבר, ה-API מנסה גם `mail`, `userPrincipalName`, `sAMAccountName` ו-`uid` בפני עצמם (ראו [ספריות](directories.md#accounts)), כך שצמצום מסנן זה לבדו אינו מונע ממשתמשים להתחבר באמצעותם. |
| `Ldap:ProviderType` | `StandardLdap` | `StandardLdap` (כל מערכת הפעלה, כל ספריית LDAP v3) או `ActiveDirectory` (Windows בלבד; נדחה בהפעלה במערכות אחרות; ללא ניהול קבוצות). |
| `Ldap:UserSearchPageSize` | `500` | גודל עמוד עבור רשימות כלל-ספרייתיות (תוצאות מדופדפות לפי RFC 2696). שמרו אותו שווה או נמוך מהמגבלה של השרת עצמו (ב-AD: `MaxPageSize`, ברירת מחדל 1000). |
| `Ldap:ConnectTimeoutSeconds` | `10` | כמה זמן להמתין עד שספרייה תקבל חיבור, כולל לחיצת היד של TLS. 1 עד 300; כל ערך אחר עוצר את ההפעלה. חל על כל ספרייה, כולל אלה שבמסד הנתונים; מקטע `Ldap:Providers:{id}` יכול להגדיר ערך משלו. |
| `Ldap:OperationTimeoutSeconds` | `30` | כמה זמן להמתין שספרייה תענה לפעולה בודדת — bind, עמוד של חיפוש, כתיבה — ומגבלת הזמן שכל חיפוש מעביר לשרת. 1 עד 300. אותו היקף תחולה כמו לעיל. ספרייה שאינה עונה בזמן מדווחת כלא זמינה (`502`). |

### `Ldap:Providers:{id}`

ספריות נוספות המוצהרות בתצורה במקום במסד הנתונים, הנבחרות באמצעות `X-LDAP-Provider-Id: {id}`.
כל אחת מקבלת את אותם מפתחות כמו `Ldap`, ובנוסף:

| מפתח | תיאור |
| --- | --- |
| `Ldap:Providers:{id}:Servers` | מארחים מופרדים בפסיקים המנוסים לפי הסדר (failover). נופל חזרה ל-`Server`. |

אלה נבדקות רק כאשר בקשה מציינת אחת מהן; ספרייה תקולה מדווחת אז, ולא בעת ההפעלה.
בורר הספריות של המסוף מציג רק ספריות השמורות במסד הנתונים.

## `RoleMappings`

| מפתח | ברירת מחדל | תיאור |
| --- | --- | --- |
| `RoleMappings:GroupDns:{Role}` | אין; **`Admin` חובה** | ה-DN המלא של קבוצת הספרייה שחבריה מקבלים את `{Role}`. תפקידים: `Admin`, `UserCreator`, `UserEditor`, `UserDeleter`. |
| `RoleMappings:AllowMappingsByName` | `false` | האם מיפויים ישנים המציינים קבוצה לפי CN בלבד נחשבים. **השאירו כבוי**: מיפוי כזה מתאים לכל קבוצה בשם זה בכל מקום בספרייה. |

בכל הפעלה:

- **מסד נתונים חדש**: מיפוי גלובלי אחד נוצר עבור כל רשומה ב-`GroupDns`.
- **מסד נתונים קיים**: כל מיפוי גלובלי שעדיין כתוב לפי שם עבור תפקיד הרשום כאן מומר ל-DN שניתן,
  **פעם אחת**, ונשמר. שינוי `GroupDns` מאוחר יותר אינו מזיז מיפוי שכבר הוא DN; ערכו אותו
  תחת *Role mappings* או דרך ה-API.
- שגיאה נרשמת בלוג עבור כל מיפוי שעדיין כתוב לפי שם, בכל הפעלה.
- **ההפעלה נדחית** אם אף מיפוי אינו מעניק Admin לפי DN (אלא אם `AllowMappingsByName` מופעל).

נדחה בעת ההפעלה: שם תפקיד לא מוכר, או ערך שאינו DN תקין תחבירית.

ה-API בודק שכל ערך הוא DN תקין תחבירית, לא שהקבוצה קיימת. DN שגוי עולה כרגיל ואינו מעניק
את התפקיד לאף אחד.

## `DirectoryProtection`

| מפתח | ברירת מחדל | תיאור |
| --- | --- | --- |
| `DirectoryProtection:ProtectedGroups` | `[]` | מזהי DN של קבוצות שביחד עם חבריהן, רק פונה המחזיק ב**כל** הרשאה רשאי לשנות. |

Active Directory, של Windows או של Samba, אינו זקוק לדבר כאן: היישום מזהה את הקבוצות המוגנות
שלו לפי SID — Domain Admins, Enterprise Admins, Administrators והיתר — ומגן עליהן ועל חבריהן,
בכל עומק של קינון. OpenLDAP אינו מסמן דבר, לכן ציינו את הקבוצות שהופכות מישהו למנהל של הספרייה,
ואת הקבוצה הממופה ל-Admin.

## `Database` ו-`ConnectionStrings`

היכן שה-API שומר את מה שאינו בספרייה: הספריות שאליהן הוא מתחבר, מיפויי תפקידים, הרשאות
תפקידים, הגבלות קצב ויומן הביקורת.

| מפתח | ברירת מחדל | תיאור |
| --- | --- | --- |
| `Database:Provider` | אין, **חובה** | `PostgreSql` או `Sqlite`, בכל צירוף אותיות רישיות/קטנות. |
| `ConnectionStrings:DefaultConnection` | **חובה** עם `PostgreSql`; `Data Source=nelsar-axia.db` עם `Sqlite` | מחרוזת החיבור, בתבנית שמנהל ההתקן (driver) של הספק מקבל. |

**PostgreSQL** הוא מסד הנתונים לסביבת פריסה. כל גרסת PostgreSQL נתמכת עובדת; ההתחלה המהירה
וה-CI משתמשים בגרסה 17. החשבון צריך ליצור טבלאות במסד הנתונים שלו בהפעלה הראשונה, ובכל פעם
ששדרוג מביא מיגרציה:

```bash
Database__Provider=PostgreSql
ConnectionStrings__DefaultConnection="Host=db.internal;Database=nelsar_axia;Username=nelsar_axia;Password=…;SSL Mode=VerifyFull"
```

השתמשו ב-`SSL Mode=VerifyFull` בכל פעם שהשרת נמצא על מארח אחר. הצפנת GSS כבויה אלא אם מחרוזת
החיבור מציינת אותה (`GSS Encryption Mode=Prefer`): תמונת ה-API אינה כוללת ספריית Kerberos, ואחרת
מנהל ההתקן היה מחפש אחת בכל חיבור חדש.

**SQLite** שומר הכול בקובץ אחד ואינו זקוק לשרת. בדיקות היחידה רצות עליו, והוא עדיין בחירה
מתאימה למופע קטן בודד, או להרצת ה-API מקוד המקור ללא שרת מסד נתונים. נתיבים יחסיים הם ביחס
לתיקיית העבודה:

```bash
Database__Provider=Sqlite
ConnectionStrings__DefaultConnection="Data Source=/data/nelsar-axia.db"
```

אין ספק ברירת מחדל. גרסאות לפני 0.3 השתמשו ב-SQLite מבלי שנאמר להן, כך שתצורה שנכתבה עבור
אחת מהן מציינת קובץ SQLite וללא ספק. במקום לנחש, ה-API עוצר ומודיע על כך: הגדירו `Sqlite`
כדי להמשיך עם אותו קובץ, או העתיקו אותו ל-PostgreSQL תחילה — ראו
[מעבר למסד נתונים אחר](operations.md#moving-to-another-database).

מיגרציות מוחלות אוטומטית בעת ההפעלה, כל מסד נתונים מהסט שלו.

## `Auth`

| מפתח | ברירת מחדל | תיאור |
| --- | --- | --- |
| `Auth:AllowSelfRegistration` | `false` | האם `POST /api/v1/auth/register` יוצר חשבון ספרייה עבור פונה לא מאומת. כבוי, וכדאי להשאיר כבוי: רק מגביל הקצב (rate limiter) עומד לפניו. מנהלים יוצרים חשבונות עם `POST /api/v1/users`. |

## `Cors`

אילו אתרים רשאים לקרוא ל-API מדפדפן.

| מפתח | ברירת מחדל | תיאור |
| --- | --- | --- |
| `Cors:AllowedOrigins` | `[]` | מקורות (origins) חשופים: `https://host[:port]`, ללא נתיב, ללא לוכסן (slash) בסוף, ללא תו כללי (wildcard). **ריק משמעו loopback בלבד** (`localhost`, `127.0.0.1`, כל פורט). ציון מקור כלשהו מחליף את ברירת המחדל של loopback; ציינו את שניהם אם אתם צריכים את שניהם. |
| `Cors:AllowAnyOrigin` | `false` | לאפשר כל אתר. `*` ברשימה נדחה; מתג זה הוא הדרך היחידה, כך שזו תהיה בחירה מכוונת. |

נדחה בעת ההפעלה: רשומה עם נתיב, לוכסן בסוף, תו כללי, או ריקה.

CORS קובע אילו דפי אינטרנט יכולים לקרוא תגובה בדפדפן. זו אינה בקרת רשת והיא אינה עושה דבר
נגד לקוחות שאינם דפדפנים.

כאשר המסוף מוגש מאותו מקור (origin) כמו ה-API, כמו ב-nginx של ההתחלה המהירה, CORS אינו
מעורב כלל.

## `ReverseProxy`

| מפתח | ברירת מחדל | תיאור |
| --- | --- | --- |
| `ReverseProxy:KnownProxies` | `[]` | כתובות IP של פרוקסי שעל ה-`X-Forwarded-For` וה-`X-Forwarded-Proto` שלהן סומכים. |
| `ReverseProxy:KnownNetworks` | `[]` | אותו דבר, כטווחי CIDR (`10.0.0.0/8`). |

עד שהפרוקסי מצוין בשם, נראה שכל בקשה מגיעה מכתובת הפרוקסי: דלי הגבלת קצב (rate-limit bucket)
אחד המשותף לכולם, וכתובת הפרוקסי ביומן הביקורת. ציון כתובת שאינה באמת הפרוקסי שלכם מאפשר
לפונים לבחור בעצמם את דלי הגבלת הקצב שלהם.

## `Https`

| מפתח | ברירת מחדל | תיאור |
| --- | --- | --- |
| `Https:RedirectToHttps` | `false` | הפניית HTTP גלוי ל-HTTPS. השאירו כבוי מאחורי פרוקסי המסיים TLS, המדבר HTTP מול ה-API והיה מופנה אל עצמו. הפעילו כאשר ה-API מחזיק את התעודה. |

HSTS נשלח מחוץ ל-Development בכל מקרה.

ה-API מאזין היכן ש-ASP.NET Core מתבקש: `ASPNETCORE_URLS` או `ASPNETCORE_HTTP_PORTS`
(תמונת הקונטיינר משתמשת בפורט `8080` כברירת מחדל), או פרופיל ההפעלה בפיתוח (`5063`).

## `Console`

| מפתח | ברירת מחדל | תיאור |
| --- | --- | --- |
| `Console:Path` | לא מוגדר | התיקייה המחזיקה את המסוף הבנוי (`index.html` ו-`assets/`). נתיבים יחסיים הם ביחס לתיקייה שבה נמצאים הקבצים הבינאריים של ה-API. |

כאשר אינו מוגדר, ה-API מגיש את המסוף כשיש תיקיית `wwwroot` עם `index.html` לצד הקבצים
הבינאריים שלו, ואת ה-API בלבד כשאין — בתמונת הקונטיינר וב-checkout לפיתוח אין, ודבר אינו
משתנה עבורם. כאשר מוגדר, התיקייה חייבת להכיל את המסוף, אחרת ההפעלה נעצרת.

הגשת המסוף מה-API הופכת תהליך אחד על פורט אחד ליישום כולו, ללא nginx — עבור חבילה מותקנת
או שירות Windows. קובצי המסוף מקבלים את הכותרות ש-nginx של תמונת המסוף שולח
(`Content-Security-Policy`, `Cross-Origin-Opener-Policy`, `Permissions-Policy` והשאר); כל מה שתחת
`/api/` שומר על אלו של ה-API עצמו. קבצים תחת `/assets/` נקראים על שם תוכנם וניתן לשמור אותם
במטמון לצמיתות; `index.html` מאומת מחדש בכל טעינה, כך ששדרוג מגיע לדפדפנים מיד.

יש לבנות את המסוף כך שיקרא ל-API באותו מקור (origin) שלו, ואז לפרסם אותו עם ה-API:

```bash
cd frontend && VITE_API_SAME_ORIGIN=true npm run build && cd ..
dotnet publish Nelsar.Axia.Api -c Release -o publish -p:AxiaConsoleDist=../frontend/dist
```

`publish/wwwroot` מחזיקה אז את המסוף.

כשהוא מופעל כשירות Windows או כיחידת systemd, ה-API מדווח למנהל השירותים. כשירות Windows
תיקיית העבודה שלו היא תיקיית הקבצים הבינאריים שלו, כך שנתיבים יחסיים בתצורה —
`Observability:File:Path`, מסד נתונים של SQLite — נלקחים משם, לא מ-`System32`.

## `Observability`

| מפתח | ברירת מחדל | תיאור |
| --- | --- | --- |
| `Observability:ApplicationName` | `Nelsar.Axia.Api` | מצורף לכל אירוע לוג. |
| `Observability:Console:Enabled` | `true` | רישום ל-stdout. |
| `Observability:Console:Json` | `true` | JSON דחוס (עבור אוספי לוגים). `false` נותן שורות קריאות, כאשר תווי בקרה בערכים נכתבים כ-escapes (`\n`, `\u001b`) כך שערך לא יכול להתחיל שורה; הדוגמה ל-Development משתמשת בכך. |
| `Observability:File:Enabled` | `true` | יעד קבצים מתגלגל (rolling file sink), JSON דחוס, קובץ אחד ליום. |
| `Observability:File:Path` | `logs/axia-.json` | תבנית שם קובץ; התאריך נכנס לפני הסיומת. חברו (mount) אותו בקונטיינר. |
| `Observability:File:RetainedFileCountLimit` | `14` | ימים של קבצים שנשמרים. |
| `Observability:File:FileSizeLimitBytes` | `134217728` (128 MB) | תקרה לקובץ; מתגלגל לקובץ חדש בהגעה אליה. |
| `Observability:Logstash:Enabled` | `false` | שליחה לקלט ה-HTTP של Logstash. |
| `Observability:Logstash:Uri` | אין | לדוגמה `http://logstash:8080`. |
| `Observability:Logstash:QueueLimitBytes` | `33554432` (32 MB) | חוצץ בזיכרון; האירועים הישנים ביותר נזרקים במקום לחסום את ה-API. |
| `Observability:Logstash:BatchSizeLimitBytes` | `5242880` (5 MB) | לבקשה. |
| `Observability:Logstash:BatchPostingLimit` | `1000` | אירועים לבקשה. |
| `Observability:Logstash:PeriodSeconds` | `2` | מרווח הזרמה (flush interval). |
| `Observability:Loki:Enabled` | `false` | שליחה ל-Grafana Loki. |
| `Observability:Loki:Uri` | אין | URI בסיסי, לדוגמה `http://loki:3100`; `/loki/api/v1/push` מצורף בסוף. |
| `Observability:Loki:Labels` | `{}` | תוויות סטטיות. שמרו אותן מעטות ובעלות קרדינליות נמוכה. |
| `Observability:Loki:Username` / `Password` / `Tenant` | אין | עבור Loki מאחורי שער (gateway). ספקו את הסיסמה דרך משתני הסביבה. |
| `Observability:Correlation:HeaderName` | `X-Correlation-ID` | כותרת בקשה הנקראת עבור מזהה מתאם (correlation id) נכנס, וכותרת תגובה שבה הוא מוחזר. |

יותר מיעד (sink) אחד יכול להיות פעיל. שמירת יעד הקבצים תחת שולח לוגים (shipper) משמעה
שהלוג שורד כשהשולח למטה.

## `Serilog`

רק רמות הלוגים נקראות מכאן; יעדים (sinks) נבחרים תחת `Observability`.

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

שלוש הדריסות (overrides) הן גם ברירות המחדל המובנות. ה-SQL של EF Core מוחזק ב-Warning
מכיוון ש-DNs של bind לספרייה ועמודת הסודות המוצפנים עוברים דרך משפטים אלה.

## מפתחות שאינם בשימוש

`LdapBootstrap:EncryptedBindPasswordExample` בדוגמה ל-Development אינו נקרא על ידי דבר.
`AllowedHosts` הוא סינון המארחים של ASP.NET Core (`*` כברירת מחדל).

## הגדרות השמורות במסד הנתונים

חלק מהתצורה נמצא במסד הנתונים ומשתנה דרך ה-API או המסוף, ללא הפעלה מחדש:

| מה | היכן | נקלט |
| --- | --- | --- |
| ספריות נוספות | `/api/v1/providers` | תוך 30 שניות (מטמון פתרון) |
| מיפויי תפקידים | `/api/v1/role-mappings` | תוך 30 שניות (מטמון הרשאות) |
| מה כל תפקיד רשאי לעשות | `/api/v1/roles` | תוך 30 שניות |
| הגבלות קצב (rate limits) | `/api/v1/rate-limit-settings` | תוך 30 שניות, עם התחלת חלונות חדשים |

## מה שעוצר את ההפעלה

| הודעת לוג (מקוצרת) | תיקון |
| --- | --- |
| `Jwt:Key is not set` / `…still the placeholder…` / `…shorter than 32 bytes…` | צרו מפתח: `openssl rand -base64 48`. |
| `Encryption:Key is not set` / `…not valid base64` / `…decodes to N bytes…` | צרו מפתח: `openssl rand -base64 32`. |
| `Database:Provider is not set` | `PostgreSql` עם מחרוזת חיבור, או `Sqlite` כדי לשמור מסד נתונים מגרסה 0.2 או מוקדמת יותר. ראו [Database](#database-and-connectionstrings). |
| `Database:Provider is PostgreSql, and ConnectionStrings:DefaultConnection is not set` | ציינו את השרת. |
| `Ldap:Security is Ldaps … and Ldap:Port is 389…` | השתמשו ב-636, או ב-`Security: StartTls`, או (ביודעין) ב-`None`. |
| `Ldap:ProviderType is ActiveDirectory, which cannot use StartTls` | השתמשו ב-`Ldaps`, או ב-`StandardLdap`. |
| `ActiveDirectory … Windows` | השתמשו ב-`StandardLdap` ב-Linux/macOS. |
| `RoleMappings:GroupDns names the role 'X', which does not exist` | התפקידים הם `Admin`, `UserCreator`, `UserEditor`, `UserDeleter`. |
| `RoleMappings:GroupDns:X is '…', which is not a distinguished name` | ספקו את ה-DN המלא. |
| `No role mapping grants the Admin role by distinguished name…` | הגדירו את `RoleMappings:GroupDns:Admin`. |
| רשומת `Cors:AllowedOrigins` מצוטטת עם צורתה המתוקנת | השתמשו במקור (origin) חשוף. |
| בעיית `TrustedCaCertificatePath` | הפנו אותו לקובץ PEM/DER קריא. |
| `Console:Path is '…', and '…' has no index.html` | הפנו אותו למסוף הבנוי (`frontend/dist`), או הסירו אותו כדי להגיש את ה-API בלבד. |

ב[פתרון תקלות](troubleshooting.md) יש פרטים נוספים, כולל כשלים לאחר ההפעלה.
