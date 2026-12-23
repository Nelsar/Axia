---
title: "פתרון תקלות"
parent: "עברית"
nav_order: 12
lang: he
dir: rtl
description: >-
  סירובי עלייה של Nelsar.Axia, כשלי התחברות ורשימות חריגות, והגורמים להן.
---

# פתרון תקלות

מצאו את התסמין, ואז את הסיבה. עבור כל בקשה שנכשלה, הכותרת `X-Correlation-ID` שבתגובה מוצאת את
כל שורות הלוג שהיא הפיקה: ראו [תפעול ← מעקב אחר בקשה אחת](operations.md#following-one-request).

## ה-API לא עולה

השורות האחרונות בלוג מציינות את שם ההגדרה. הנפוצות שבהן:

### אף מיפוי תפקידים אינו מעניק את התפקיד Admin

```
[ERR] Role mapping … names its group as 'Administrators' and grants Admin to nobody: mappings by name are ignored. …
[FTL] … No role mapping grants the Admin role by distinguished name, so nobody could administer this application. …
```

**סיבה.** אף מיפוי אינו מציין את קבוצת ה-Admin לפי DN. או ש-`RoleMappings:GroupDns:Admin` לא
הוגדר, או שמסד הנתונים מכיל מיפויים מבנייה ישנה יותר המציינים קבוצות לפי CN (`Administrators`),
אשר המערכת מתעלמת מהם.

**תיקון.** הגדירו את ה-DN האמיתי של קבוצת ה-Admin והפעילו מחדש:

```bash
RoleMappings__GroupDns__Admin="CN=Axia-Admins,OU=Groups,DC=corp,DC=example,DC=com"
```

בהפעלה הבאה, מיפויים גלובליים לפי שם עבור התפקידים שציינתם יומרו ל-DNs אלה, באופן חד-פעמי.

**וודאו שה-DN מדויק.** ה-API בודק את הפורמט, לא שהקבוצה קיימת. DN שגוי נשמר
במסד הנתונים, ה-API עולה, ואף אחד לא יכול לנהל אותו. כדי למצוא DN של קבוצה:

```bash
# Active Directory (PowerShell)
Get-ADGroup Axia-Admins | Select-Object DistinguishedName
# כל LDAP
ldapsearch -H ldaps://dc01.corp.example.com -D 'svc-axia@corp.example.com' -W \
  -b 'DC=corp,DC=example,DC=com' '(cn=Axia-Admins)' dn
```

**שמרתם DN שגוי?** תקנו זאת בעזרת משתמש בעל ההרשאה `roles.manage`, או ישירות במסד הנתונים:

```bash
sqlite3 nelsar-axia.db "SELECT Id, GroupName, RoleName FROM RoleMappings;"
sqlite3 nelsar-axia.db "UPDATE RoleMappings SET GroupName='cn=axia-admins,ou=groups,dc=example,dc=org' WHERE RoleName='Admin';"
```

במסד נתונים של סביבת פיתוח ניתן גם למחוק את הקובץ ולתת ל-API ליצור אותו מחדש.

**הערה לגבי מצייני מיקום (placeholders).** מציין מיקום כמו `"<DN of the admins group>"` הוא בטוח: הוא אינו
DN תקין, ולכן ההפעלה נדחית לפני שמשהו נכתב. DN מומצא אך תקין תחבירית אינו בטוח.

### `RoleMappings:GroupDns:X is '…', which is not a distinguished name`

הערך חייב להיות DN מלא (`CN=…,OU=…,DC=…`), ולא שם קבוצה.

### `Jwt:Key …` / `Encryption:Key …`

חסר, מכיל מציין מיקום (`CHANGE_ME…`), קצר מדי, או (עבור `Encryption:Key`) אינו base64 של 16, 24
או 32 בתים. ליצירה:

```bash
openssl rand -base64 48   # Jwt:Key
openssl rand -base64 32   # Encryption:Key
```

### `Ldap:Security is Ldaps … and Ldap:Port is 389`

תצורה מהתקופה שלפני ש-LDAPS היה ברירת המחדל. בחרו: פורט 636 (LDAPS), `Security: StartTls`
בפורט 389, או `Security: None` (LDAP רגיל ללא הצפנה, סיסמאות קריאות ברשת).

### ספק `ActiveDirectory` ב-Linux/macOS

`ProviderType=ActiveDirectory` דורש Windows. השתמשו ב-`StandardLdap`, שעובד מול AD.

### נראה ש-`appsettings.Development.json` אינו נלקח בחשבון

הוא נקרא רק כאשר `ASPNETCORE_ENVIRONMENT=Development`. פרופיל ההרצה `http` מגדיר זאת; הפרופיל
`https` רץ בתור **Production**. הרצת `dotnet run` ללא ציון פרופיל משתמשת בראשון (`http`).

### הפורט כבר בשימוש

מופע נוסף של ה-API כבר רץ (`ss -ltnp | grep 5063`), או שהפורט 8080/5500 של המסוף תפוס.

## ההתחברות נכשלת

| תגובה | סיבה סבירה |
| --- | --- |
| `401` | סיסמה שגויה, או שאין חשבון התואם לשם ההתחברות. שניהם נראים זהים בכוונה. בדקו את ההתחברות באמצעות `ldapsearch` עם מסנן החיפוש. |
| `401` או `502` עבור כל חשבון | בדקו את חשבון ה-bind (`Ldap:AdminUsername`/`AdminPassword`): שם ההתחברות מאותר באמצעותו לפני ה-bind של המשתמש עצמו. הלוג מכיל את השגיאה מהספרייה. |
| `429` "Too many requests" | מגבלת `auth-login`: 5 בדקה לכל כתובת. או `auth-login-account`: 5 ניסיונות התחברות כושלים לחשבון זה תוך 15 דקות, מכל מקום. המתינו ל-`Retry-After`, או העלו את המגבלה תחת *Rate limiting*. מאחורי פרוקסי שאינו רשום ב-`ReverseProxy`, כולם חולקים דלי כתובת אחד. |
| `502` "…no server configured" | `Ldap:Server` ריק והבקשה לא ציינה אף ספרייה. |
| `502` לא נגיש | רשת, חומת אש, שם מארח או פורט שגויים, או ש-TLS handshake נכשל. |
| `400` לגבי הספרייה | `X-LDAP-Provider-Id` מציין ספרייה לא מוכרת או לא פעילה. |
| מתחבר, אך רק בתור `User` | אף מיפוי תפקידים אינו תואם לקבוצות החשבון. בדקו שה-DN של המיפוי הוא הקבוצה שבה החשבון חבר **ישירות** (קבוצות מקוננות אינן נעקבות), ושחברות הקבוצה גלויה: `GET /api/v1/users/{id}` מציג `groups`. |

### שגיאות TLS

- **התעודה אינה מהימנה (Certificate not trusted)**: רשות האישורים (CA) של הספרייה אינה במאגר האישורים של המארח. הגדירו את
  `Ldap:TrustedCaCertificatePath` לנתיב קובץ ה-PEM של ה-CA.
- **אי-התאמת שם (Name mismatch)**: הערך `Ldap:Server` חייב להיות שם שמופיע בתעודה. התחברות לפי כתובת IP לתעודה
  שהונפקה עבור `dc01.corp.example.com` נכשלת; השתמשו בשם.
- **StartTLS נכשל**: השרת אינו מציע זאת בפורט 389, או שהתעודה שלו נכשלת באותן בדיקות.
- לא ניתן להשבית אימות תעודה. עבור סביבת מעבדה ללא TLS, השתמשו ב-`Security: None` מול ספרייה על
  אותו מארח בלבד.

## רשימות נראות שגויות

### בדיוק 1,000 רשומות, `isComplete: false`

הלוג מציג `Error enumerating LDAP … after 1000 entries. Size Limit Exceeded`. שתי סיבות
אפשריות:

- **המגבלה של היישום עצמו.** ספריית ה-LDAP שולחת מגבלת גודל ברירת מחדל של 1000 עם כל
  חיפוש, והשרת מחיל אותה על רשימה מדופדפת כולה. גרסאות הכוללות את
  `PagedSearchConstraints` ב-`StandardLdapProvider` מסירות מגבלה זו; גרסאות מוקדמות יותר עוצרות כל רשימה
  ב-1000. עדכנו את המערכת.
- **המגבלה של השרת עבור חשבון ה-bind.** העלו אותה (ב-OpenLDAP `olcLimits … size.prtotal`, ב-AD
  `MaxPageSize` / `MaxResultSetSize`) או הקטינו את `UserSearchPageSize`.

### פחות רשומות מהצפוי, `isComplete: false`

הספרייה עצרה את החיפוש: מגבלת זמן, מגבלת גודל, או חיבור שנותק. שגיאת ה-LDAP
מופיעה בלוג.

### קבוצה חסרה

רשומות `posixGroup` אינן מופיעות ברשימה (הן עדיין משמשות לתפקידים). רק `group`, `groupOfNames`
ו-`groupOfUniqueNames` תחת ה-base DN מופיעות.

### אריחי לוח הבקרה מציגים "API unavailable" עבור קבוצות או יחידות

בעיה ידועה: לוח הבקרה מבקש 1,000 רשומות לעמוד כדי לספור אותן, והמקסימום של ה-API
הוא 200, ולכן הוא משיב `400` (`Page size must be between 1 and 200` בלוג). עמודי הקבוצות והיחידות
הארגוניות עצמם עובדים כרגיל.

## שינויים נדחים

| תגובה | סיבה |
| --- | --- |
| `403` | אין לכם הרשאה מתאימה, או שהיעד מוגן: הוא מחזיק בהרשאות גבוהות משלכם, נמצא באחת מהקבוצות המוגנות של Active Directory או נושא `adminCount`, נמצא ב-`DirectoryProtection:ProtectedGroups`, או שהוא חשבון ה-bind. שורת הלוג של הסירוב מציינת איזו מהן. |
| `409` | כבר קיים; או מחיקת יחידה שעדיין מכילה רשומות; או כתובת דוא"ל שנמצאת בשימוש על ידי חשבון אחר. |
| `502` "The directory rejected …" | הספרייה סירבה לכתיבה. סיבות נפוצות: לחשבון ה-bind חסרה ההרשאה (delegation/ACL); הפרת סכימה (למשל יצירת מחשב ב-OpenLDAP, שבו `person` דורש `sn`); סיסמה שמדיניות הספרייה דוחה; פורט של Global Catalog, שהוא לקריאה בלבד. |
| `502` בשינוי סיסמה מול AD | AD מקבל את `unicodePwd` רק על גבי חיבור מוצפן: השתמשו ב-`Ldaps`. |
| `404` לאחר שינוי שם | המזהים נגזרים מה-DN; בצעו שליפה מחדש של הרשימה כדי לקבל את המזהה החדש. |
| `501` | קבוצות בספק `ActiveDirectory` ב-Windows; השתמשו ב-`StandardLdap`. |

## עבודות אצווה (Bulk jobs)

- **סטטוס `404`**: ה-API הופעל מחדש; עבודות שבתור נשמרות בזיכרון ואובדות.
- **שורות נכשלות עם "not found for update"**: ה-`email` של שורת עדכון חייב לאתר את החשבון.
- **כל שורה נכשלת עם הודעת הרשאה**: האצווה כוללת שורות יצירה וחסרה לכם ההרשאה
  `users.create`, או שורות עדכון וחסרה לכם ההרשאה `users.update`.

## ספריית בדיקה מקומית (`deploy/dev`)

- **`permission denied … docker.sock`**: המשתמש שלכם אינו בקבוצת `docker`. השתמשו ב-`sudo`, או הוסיפו
  את המשתמש לקבוצה (`sudo usermod -aG docker $USER`, ולאחר מכן התחברו מחדש).
- **שינויי נתונים אינם מופיעים**: קובצי LDIF נטענים רק בהפעלה הראשונה של ספרייה ריקה:
  הריצו `down -v`, ואז `up`.
- **חשבון מושבת מצליח לבצע bind עם `ldapsearch` אך אינו יכול להתחבר**: צפוי. OpenLDAP אינו פועל
  לפי `userAccountControl`; ה-API קורא אותו ודוחה את החשבון.
- מידע נוסף ב-[ספריית בדיקה מקומית](local-directory.md#where-it-differs-from-real-active-directory).

## בדיקות

הבדיקה `SigningIn_ToADirectoryWithNoServer_IsAGatewayFailure_NotAnUnexpectedError` נכשלת כאשר הקובץ המקומי
`Nelsar.Axia.Api/appsettings.json` מגדיר את `Ldap:Server`: הבדיקה מצפה שלא יהיה שרת ברירת מחדל, ומארח
הבדיקות קורא את הקובץ הזה. ב-CI קובץ זה אינו קיים. הריצו את הבדיקות כאשר הקובץ מוזז הצידה, או התעלמו
מבדיקה זו מקומית.
