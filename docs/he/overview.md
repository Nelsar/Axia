---
title: "סקירה כללית"
parent: "עברית"
nav_order: 2
lang: he
dir: rtl
description: >-
  ממה בנויה Nelsar.Axia והמושגים שבהם משתמש שאר התיעוד:
  ספריות, הפעלות (sessions), תפקידים, הרשאות ומזהי רשומות.
---

# סקירה כללית

עמוד זה מתאר ממה בנויה Nelsar.Axia ומגדיר את המונחים שבהם משתמש שאר התיעוד.

## הרכיבים

```
 browser ──► console (React, static files) ──► API (ASP.NET Core, :5063 / :8080) ──► directory (LDAP/LDAPS)
                                                  │
                                                  └──► PostgreSQL database (settings, audit log)
```

| רכיב | מהו | היכן הוא נמצא |
| --- | --- | --- |
| **API** | `Nelsar.Axia.Api`, יישום ASP.NET Core על גבי .NET 10. כל פעולה עוברת דרכו, והוא מבצע את כל הבדיקות. | פרויקטי `Nelsar.Axia.*` |
| **מסוף (Console)** | יישום עמוד יחיד (SPA) ב-React + TypeScript. הוא אינו שומר מצב מעבר להפעלה (session) ואינו אוכף דבר; הוא משמש כממשק נוח מעל ה-API. | `frontend/` |
| **ספרייה (Directory)** | שרת ה-Active Directory, ה-OpenLDAP או שרת LDAP אחר שלכם. חשבונות, קבוצות, יחידות ארגוניות ומחשבים נמצאים שם ורק שם. | בניהולכם |
| **מסד נתונים** | PostgreSQL, או SQLite עבור מופע קטן יחיד. שומר את מה שאינו נמצא בספרייה: חיבורי ספריות נוספים, מיפויי תפקידים, הרשאות תפקידים, הגדרות הגבלת קצב (rate-limit) ויומן הביקורת. נוצר ועובר מיגרציה בהפעלה הראשונה. | שרת PostgreSQL; או, עבור SQLite, קובץ לצד ה-API או על גבי volume |

היישום לעולם אינו מעתיק אובייקטים מהספרייה למסד הנתונים שלו. כל רשימה וכל שליפה היא
שאילתת LDAP חיה; כל שינוי נכתב ישירות לספרייה.

## מושגים

### ספרייה (ספק / provider)

*ספרייה* (directory) היא שרת LDAP אחד, או סט אחד של שרתי גיבוי למעבר בעת כשל (failover), עם base DN וחשבון bind.
הקוד וה-API מכנים אותה *ספק* (*provider*). ישנם שלושה מקורות שמהם ספק יכול להגיע:

1. **ספריית ברירת המחדל**: מקטע ה-`Ldap` בתצורה. תמיד קיימת אחת כזו; בקשה שאינה מציינת
   ספרייה משתמשת בה.
2. **ספריות השמורות במסד הנתונים**: נוצרות דרך `POST /api/v1/providers` או דרך
   מסך *LDAP providers* במסוף. סיסמאות ה-bind שלהן מוצפנות באמצעות `Encryption:Key`.
3. **ספריות המוצהרות בתצורה** תחת `Ldap:Providers:{id}`, בעיקר עבור פריסות מבוססות
   סקריפטים.

בקשה בוחרת ספרייה באמצעות הכותרת `X-LDAP-Provider-Id`. ראו
[ספריות](directories.md).

### סוג ספק (Provider type)

אופן התקשורת של ה-API מול ספרייה:

- **`StandardLdap`** (ברירת המחדל, והאפשרות המומלצת): LDAP v3 תקני (RFC 4511) דרך
  ספריית Novell LDAP. עובד מול Active Directory, OpenLDAP ו-eDirectory, בכל מערכת הפעלה,
  מעל LDAPS או StartTLS.
- **`ActiveDirectory`**: `System.DirectoryServices`. רץ על Windows בלבד, ה-API מסרב
  לעלות איתו במערכות אחרות, והוא מנהל פחות סוגי אובייקטים: קבוצות מחזירות `501 Not Implemented`.
  העדיפו `StandardLdap` גם מול AD.

### הפעלה (Session)

ההתחברות היא פעולת *bind* ב-LDAP עם שם המשתמש והסיסמה של המשתמש עצמו מול הספרייה שנבחרה.
אם ה-bind מצליח, ה-API מנפיק אסימון JWT מסוג bearer. האסימון מתעד:

- את רשומת הספרייה (ה-DN שלה) שאימתה את הסיסמה;
- את הספרייה שאליה התחברה.

כל בקשה מאוחרת יותר מתבצעת *בתור אותה רשומה, באותה ספרייה*. בקשה המציינת ספרייה שונה
ב-`X-LDAP-Provider-Id` תסורב במקום לקבל מענה מספרייה אחרת.

האסימונים תקפים למשך `Jwt:ExpiresInMinutes` (60 כברירת מחדל) ואינם ניתנים לביטול יזום (revocation). אין התנתקות
בצד השרת ואין אסימון רענון (refresh token), אך חשבון שהושבת בספרייה מאבד את ההפעלה שלו
בתוך 30 שניות. ראו
[SECURITY.md](https://github.com/Nelsar/Axia/blob/main/SECURITY.md#known-limitations).

### תפקידים והרשאות

- **הרשאה** היא פעולה מוגנת אחת, לדוגמה `users.create` או `groups.manage`. הקטלוג
  קבוע בקוד; ישנן 17 הרשאות. ראו [בקרת גישה](access-control.md#permissions).
- **תפקיד** הוא קבוצה בעלת שם של הרשאות: `Admin`, `UserCreator`, `UserEditor`, `UserDeleter`,
  `User`. אוסף התפקידים קבוע; ההרשאות שכל תפקיד מכיל ניתנות לעריכה, פרט ל-`Admin`, שתמיד
  מכיל את כולן.
- **מיפוי תפקיד** מעניק תפקיד לחברי קבוצת ספרייה אחת, המצוינת לפי ה-DN שלה.

ההרשאות מחושבות בכל בקשה (נשמרות במטמון למשך 30 שניות) מתוך השיוך הנוכחי של הרשומה המחוברת
לקבוצות. הן לעולם אינן נקראות מתוך האסימון, כך שהסרת משתמש מקבוצה
נכנסת לתוקף בתוך חצי דקה מבלי לנתק אותו.

חשבון שאינו חבר באף קבוצה ממופה מתחבר עם התפקיד `User`, שיכול לבצע פעולות קריאה בלבד.

### מזהי רשומות

פנייה למשתמשים, קבוצות, יחידות ארגוניות ומחשבים ב-API נעשית באמצעות `id` (מסוג GUID). המזהה אינו
נשמר בשום מקום. הוא נגזר מהרשומה עצמה (עבור קבוצות, יחידות ארגוניות ומחשבים — מה-DN),
ולכן **הוא משתנה כאשר שמה של רשומה משתנה או כשהיא מועברת**. לקוח שמחזיק מזהה לאחר
שינוי שם יקבל `404` ועליו לשלוף את הרשימה מחדש.

### יומן ביקורת

כל התחברות, וכל ניסיון לשנות את הספרייה או את הגדרות היישום,
נרשמים ביומן הביקורת: מי ביצע זאת, על מה, האם הפעולה אושרה ומתי. זה כולל
ניסיונות שסורבו. ראו [תכונות ← יומן ביקורת](features.md#audit-log).

## מבנה הקוד

```
Nelsar.Axia.Domain          entities, value objects (DistinguishedName, Email), pure services
Nelsar.Axia.Application     use cases as MediatR commands/queries; validation, permission checks,
                            auditing and logging as pipeline behaviours
Nelsar.Axia.Infrastructure  LDAP providers, EF Core (PostgreSQL, SQLite), encryption, tokens, background jobs
Nelsar.Axia.Migrations.*    the schema's migrations, one project per database
Nelsar.Axia.Api             controllers, middleware, composition root, observability
Nelsar.Axia.Contracts       DTOs and module interfaces shared across layers
Nelsar.Axia.Tests           xUnit tests (unit, integration, architecture)
frontend/                   the console (React, TypeScript, Vite)
deploy/quickstart           what the Docker quick start mounts: demo LDIF, key/cert generator
deploy/dev                  the local test directory for development
```

בדיקות ההרשאה מתבצעות בשכבת ה-Application, לפני שמקרה השימוש (use case) רץ, ולא בבקרים (controllers).
לא ניתן להגיע ל-handler מבלי לעבור את הבדיקה, ובדיקה אוטומטית מוודאת זאת עבור כל מקרה שימוש
מוגן. ראו [פיתוח](development.md).
