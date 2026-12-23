---
title: "תוכנית ההתקנה ל-Windows"
parent: "עברית"
nav_order: 3.5
lang: he
dir: rtl
description: >-
  התקנת Nelsar.Axia ב-Windows מקובץ MSI, כשירות ללא Docker: התקנות שקטות,
  שדרוגים, ופריסה דרך Intune, Configuration Manager או Group Policy.
---

# תוכנית ההתקנה ל-Windows

Nelsar.Axia כשירות Windows, מתוך קובץ MSI אחד: ה-API והמסוף (console) שהוא משרת, בפורט אחד,
ללא צורך להתקין קודם לכן Docker, nginx או סביבת ריצה של .NET. מיועד ל-Windows Server 2016 ואילך,
ול-Windows 10 ו-11.

החבילה מותקנת באופן שקטלוגי תוכנה מצפים לו — בהתקנה שקטה, עם ההגדרות בשורת הפקודה,
וניתנת לשדרוג במקום — כך שניתן לפרוס אותה ידנית, דרך Group Policy, Configuration Manager,
Intune או כל כלי שמריץ `msiexec`.

## הורדה

כל [גרסת שחרור](https://github.com/Nelsar/Axia/releases) כוללת שתי חבילות, שנבנו מהתגית שלה:

| קובץ | עבור |
| --- | --- |
| `Nelsar.Axia-x.y.z-x64.msi` | Intel ו-AMD ב-64 סיביות |
| `Nelsar.Axia-x.y.z-arm64.msi` | ARM ב-64 סיביות |

החבילות עדיין אינן חתומות, ולכן SmartScreen מציג אזהרה בעת פתיחתן מדפדפן, ומדיניות המתירה
התקנות חתומות בלבד תדחה אותן. מה שכל חבילה כן כוללת הוא נתוני המקור של הבנייה שלה (build
provenance): הצהרה, השמורה ב-GitHub, שהקובץ הזה נבנה על ידי תהליך העבודה (workflow) של מאגר זה
מתגית הגרסה. באמצעות [GitHub CLI](https://cli.github.com/):

```powershell
gh attestation verify Nelsar.Axia-x.y.z-x64.msi --repo Nelsar/Axia
```

### באמצעות Chocolatey

התיקייה [`deploy/chocolatey`](https://github.com/Nelsar/Axia/tree/main/deploy/chocolatey) מכילה חבילת
[Chocolatey](https://chocolatey.org/), `nelsar-axia`, עבור Intel ו-AMD ב-64 סיביות. היא
מורידה את קובץ ה-MSI מסוג x64 של גרסתה מתוך גרסת השחרור, דוחה אותו אם ערך ה-SHA-256 שלו אינו תואם,
ומתקינה אותו באופן [התקנה שקטה](#התקנה-שקטה). פרמטרי החבילה מייצגים את מאפייני ה-MSI:

| פרמטר | מאפיין |
| --- | --- |
| `/Port:` | `PORT` |
| `/LdapServer:` | `LDAP_SERVER` |
| `/LdapBaseDn:` | `LDAP_BASEDN` |
| `/LdapUsername:` | `LDAP_USERNAME` |
| `/AdminGroup:` | `ADMIN_GROUP` |
| `/DatabaseProvider:` | `DATABASE_PROVIDER` |
| `/StartService` | `START_SERVICE=1` |

עד שהחבילה תפורסם למאגר הקהילתי של Chocolatey, בנו אותה מתוך עותק מקומי של המאגר, בחלון
PowerShell בהרשאות מנהל:

```powershell
cd deploy\chocolatey
choco pack
choco install nelsar-axia --source . -y --params "'/LdapServer:dc01.corp.example.com /LdapBaseDn:DC=corp,DC=example,DC=com /StartService'"
```

בדומה ל-MSI, סיסמת ה-bind אינה מועברת כפרמטר: [השלימו את
התצורה](#השלמת-התצורה) לאחר מכן. הפקודה `choco upgrade` מתקינה את ה-MSI החדש מעל
הישן, והפקודה `choco uninstall nelsar-axia` מסירה אותו כפי שעושה [הסרת ההתקנה](#הסרת-ההתקנה).

## מה מותקן היכן

| היכן | מה | בשדרוג | בהסרה |
| --- | --- | --- | --- |
| `%ProgramFiles%\Nelsar.Axia\` | ה-API, סביבת הריצה של .NET שהוא מביא איתו, והמסוף ב-`wwwroot\` | מוחלף | מוסר |
| `%ProgramData%\Nelsar.Axia\appsettings.json` | כל ההגדרות, כולל מפתחות החתימה וההצפנה | נשמר | **נשמר** |
| `%ProgramData%\Nelsar.Axia\nelsar-axia.db` | מסד הנתונים SQLite, כאשר נעשה שימוש ב-SQLite | נשמר | **נשמר** |
| `%ProgramData%\Nelsar.Axia\logs\` | לוגים מתגלגלים בפורמט JSON | נשמר | **נשמר** |
| השירות `NelsarAxia` ("Nelsar.Axia") | מופעל אוטומטית, מופעל מחדש בעת כשל | מוחלף | מוסר |

השירות רץ תחת חשבון וירטואלי משלו, `NT SERVICE\NelsarAxia`, ולא תחת `LocalSystem`. הוא
יכול לכתוב אל `%ProgramData%\Nelsar.Axia\` ובשום מקום אחר. תיקייה זו סגורה בפני כולם פרט
ל-SYSTEM, Administrators והשירות: `appsettings.json` מחזיק את המפתחות שחותמים על כל הפעלה (session)
ומפענחים כל סיסמת bind שמורה.

השירות מופעל עם `--SettingsFile "%ProgramData%\Nelsar.Axia\appsettings.json"`.
משתני סביבה עדיין גוברים על הקובץ, כמתואר ב-
[מדריך הגדרות](configuration.md#how-configuration-is-read).

## התקנה

### התקנה אינטראקטיבית

הריצו את קובץ ה-MSI ואשרו את בקשת העלאת ההרשאות. אין אשף התקנה: הקובץ מתקין את המערכת, יוצר
את `appsettings.json` עם מפתחות חדשים, ומשאיר את השירות **עצור**, כיוון שעדיין לא הוגדרה
ספרייה. לאחר מכן [השלימו את התצורה](#השלמת-התצורה).

### התקנה שקטה

```powershell
msiexec /i Nelsar.Axia-x.y.z-x64.msi /qn /l*v axia-install.log `
  LDAP_SERVER=dc01.corp.example.com `
  LDAP_BASEDN="DC=corp,DC=example,DC=com" `
  LDAP_USERNAME=svc-axia@corp.example.com `
  ADMIN_GROUP="CN=Axia-Admins,OU=Groups,DC=corp,DC=example,DC=com"
```

| מאפיין | כותב אל | ברירת מחדל |
| --- | --- | --- |
| `PORT` | `Urls` = `http://+:PORT` | `8080` |
| `LDAP_SERVER` | `Ldap:Server` | — |
| `LDAP_BASEDN` | `Ldap:BaseDn` | — |
| `LDAP_USERNAME` | `Ldap:AdminUsername` | — |
| `ADMIN_GROUP` | `RoleMappings:GroupDns:Admin` | — |
| `DATABASE_PROVIDER` | `Database:Provider` (`Sqlite` או `PostgreSql`) | `Sqlite` |
| `START_SERVICE` | `1` מפעיל את השירות בסיום ההתקנה | לא מופעל |

מאפיין שלא סופק אינו משנה דבר, כך שהרצה חוזרת של אותה חבילה, או של חבילה חדשה יותר,
ללא מאפיינים שומרת על ההגדרות כפי שהן. מאפיין שכן סופק מחליף את ההגדרה.

**אין להעביר סודות בשורת הפקודה.** msiexec כותב את שורת הפקודה ללוג שלו, והלוג
קריא ליותר אנשים מאשר קובץ ההגדרות. סיסמת ה-bind, ומחרוזת חיבור של PostgreSQL,
מוכנסות לתוך `appsettings.json` לאחר מכן — ראו את הסעיף הבא.

קודי היציאה הם התקניים: `0` הצלחה, `3010` הצלחה עם צורך בהפעלה מחדש (לא צפוי),
`1603` כישלון — לוג ה-`/l*v` מפרט את הסיבה.

### השלמת התצורה

פתחו את `%ProgramData%\Nelsar.Axia\appsettings.json` בעורך טקסט שהופעל כמנהל והוסיפו
את מה שהמאפיינים לא כיסו — לפחות את סיסמת ה-bind:

```json
{
  "Ldap": {
    "Server": "dc01.corp.example.com",
    "BaseDn": "DC=corp,DC=example,DC=com",
    "AdminUsername": "svc-axia@corp.example.com",
    "AdminPassword": "…"
  }
}
```

כל הגדרה מתוך [מדריך ההגדרות](configuration.md) יכולה להופיע בקובץ זה. מפתחות שתוכנית
ההתקנה כתבה — `Jwt:Key`, `Encryption:Key`, נתיבי מסד הנתונים והלוגים, `Urls` — עדיף להשאיר
כפי שהם; ראו [מה לא לשנות](#מה-לא-לשנות). לאחר מכן הפעילו את השירות:

```powershell
Start-Service NelsarAxia
```

ופתחו את `http://<server>:8080/`. אם אין מענה, הקובץ החדש ביותר ב-
`%ProgramData%\Nelsar.Axia\logs\` יפרט מדוע; רוב סירובי העלייה מפורטים תחת
[מדריך הגדרות ← מה מונע הפעלה](configuration.md#what-stops-startup).

תוכנית ההתקנה אינה פותחת את חומת האש של Windows (Windows Firewall). כדי לגשת למסוף ממחשבים אחרים:

```powershell
New-NetFirewallRule -DisplayName "Nelsar.Axia" -Direction Inbound -Protocol TCP -LocalPort 8080 -Action Allow
```

### HTTPS

השירות מדבר HTTP רגיל. הציבו אותו מאחורי פרוקסי הפוך (reverse proxy) שמבצע סיום TLS — IIS עם
Application Request Routing, nginx, מאזן עומסים — וציינו את הפרוקסי ב-
`ReverseProxy:KnownProxies`, כמתואר ב-[פריסה בסביבת ייצור](production.md). לחלופין, ספקו ל-Kestrel
תעודה משלו באמצעות מקטע `Kestrel:Endpoints` בקובץ ההגדרות והגדירו את
`Https:RedirectToHttps`.

## שדרוג

התקינו את קובץ ה-MSI החדש מעל הישן, באותה הדרך. השירות נעצר, הקבצים הבינאריים
מוחלפים, `appsettings.json` מעודכן — כל מה שחסר מתווסף, שום דבר שכבר קיים
אינו משתנה — והשירות מופעל מחדש. מיגרציות מסד הנתונים רצות עם הפעלתו.

קראו קודם את [יומן השינויים](https://github.com/Nelsar/Axia/blob/main/CHANGELOG.md): לפני גרסה 1.0,
גרסה משנית עשויה לדרוש שינוי הגדרה, והרשומה שלה מציינת איזו. התקנת גרסה ישנה
מעל גרסה חדשה נדחית.

## הסרת ההתקנה

דרך *יישומים* (*Apps*) / *תוכניות ותכונות* (*Programs and Features*), או:

```powershell
msiexec /x Nelsar.Axia-x.y.z-x64.msi /qn
```

השירות והתיקייה `%ProgramFiles%\Nelsar.Axia\` מוסרים. **`%ProgramData%\Nelsar.Axia\` נשארת** —
המפתחות, מסד הנתונים ועקבות הביקורת שבו אינם דברים שהסרת התקנה צריכה להרוס. התקנה מחדש
תאסוף אותם שוב. כדי להסיר גם אותם, מחקו את התיקייה ידנית לאחר שתהיו בטוחים.

## פריסה דרך קטלוג תוכנה

| | |
| --- | --- |
| פקודת התקנה | `msiexec /i Nelsar.Axia-x.y.z-x64.msi /qn` ו-[המאפיינים](#התקנה-שקטה) |
| פקודת הסרה | `msiexec /x {ProductCode} /qn` |
| זיהוי | ה-ProductCode של ה-MSI, או ה-`UpgradeCode` `{79655DA3-9C1A-4CDE-B8EC-50CA96C5DEF3}` עם גרסה — ה-ProductCode משתנה בכל גרסה, ה-UpgradeCode לעולם אינו משתנה |
| הקשר התקנה | מערכת (לכל מחשב); דורש הרשאות מנהל |
| הפעלה מחדש | ללא |

**Group Policy** מקצה MSI ללא מאפיינים. השירות מותקן כשהוא עצור, עם
תצורה ריקה; הציבו את `appsettings.json` במקומו באמצעות פריט קובץ של Group Policy Preferences או
סקריפט אתחול והפעילו את השירות, או פרסו דרך כלי שמעביר מאפיינים.

**Intune**: הוסיפו את ה-MSI כ-*Line-of-business app*, עם המאפיינים בארגומנטים של שורת
הפקודה. Intune מזהה אותו לפי ה-ProductCode.

**Configuration Manager**: סוג פריסה של *Windows Installer (\*.msi file)*, עם פקודת
ההתקנה שלעיל.

## מה לא לשנות

- **`Encryption:Key`.** מפתח זה מפענח את סיסמאות ה-bind של כל ספרייה שנוספה דרך
  המסוף. אם הוא משתנה או אובד, יש להזין כל אחת מהן מחדש. גבו אותו יחד עם מסד הנתונים.
- **`Jwt:Key`.** שינוי שלו אינו מזיק — כולם מנותקים מההפעלה — אך אין סיבה לעשות זאת.
- **חשבון השירות.** תיקיית ההגדרות פתוחה ל-`NT SERVICE\NelsarAxia` לפי ה-SID שלו;
  שירות הרץ תחת כל חשבון אחר אינו יכול לקרוא את ההגדרות של עצמו.

## בניית קובץ ה-MSI

ראו [פיתוח ← תוכנית ההתקנה ל-Windows](development.md#the-windows-installer).
