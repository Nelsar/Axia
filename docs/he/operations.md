---
title: "תפעול"
parent: "עברית"
nav_order: 11
lang: he
dir: rtl
description: >-
  תפעול Nelsar.Axia: רישום לוגים ושליחת לוגים, מסד הנתונים ומיגרציות, מטמונים וגיבויים.
---

# תפעול

הרצת מופע: לוגים, מסד הנתונים, מטמונים וגיבויים.

## רישום לוגים

לוגים מובנים (structured logs) באמצעות Serilog. יעדי הרישום (sinks) מוגדרים תחת `Observability`
([מדריך עזר](configuration.md#observability)).

| יעד (Sink) | ברירת מחדל | פורמט |
| --- | --- | --- |
| Console (stdout) | פעיל | JSON דחוס; שורות קריאות עם `Console:Json=false` |
| קובץ | פעיל | JSON דחוס, `logs/axia-YYYYMMDD.json`, 14 ימים, 128 MB לקובץ |
| Logstash (HTTP input) | כבוי | אצוות JSON |
| Grafana Loki | כבוי | push API עם תוויות סטטיות |

### מה כולל כל אירוע

כל אירוע נושא את `Application`, שם המכונה, ובמהלך בקשה גם את `CorrelationId`. אירוע מסכם
אחד נכתב עבור כל בקשת HTTP (שיטה, נתיב, סטטוס, משך זמן). תרחישי שימוש (use cases) רושמים
בלוג את התחלתם, תוצאתם ומשכם, וכן כל החלטת הרשאה.

### מה נשאר בחוץ

- **סודות**: מאפיינים ששמם נראה כמו סוד (`password`, `secret`, `token`, `key`, …) מצונזרים
  לפני הגעתם לכל יעד.
- **חשבונות**: שמות משתמש (logins) ו-DNs ממוסכים בלוג האבחון (`a***@example.org`). יומן
  הביקורת מתעד את המבצעים במלואם; זו מטרתו.
- **SQL**: פקודות של EF Core נשמרות ברמת `Warning`.

### מעקב אחר בקשה בודדת

לכל תגובה יש כותרת `X-Correlation-ID`. חפשו אותה בלוגים:

```bash
grep '"CorrelationId":"8de46f75c14170e54aef7a3b7da50aae"' logs/axia-*.json | jq .
```

ב-Kibana: `CorrelationId:"8de46f75…"`. ב-Loki: `{app="nelsar-axia"} |= "8de46f75…"`.

לקוח יכול לשלוח מזהה משלו ב-`X-Correlation-ID` (קצר, אלפאנומרי) כדי לקשר בין הלוגים של ה-API
ללוגים שלו.

### שליחת לוגים (Shipping)

```bash
# ELK: באמצעות Filebeat שעוקב אחר logs/, או ישירות לקלט ה-HTTP של Logstash
Observability__Logstash__Enabled=true
Observability__Logstash__Uri=http://logstash:8080
#   input { http { port => 8080 codec => json } }

# Grafana Loki
Observability__Loki__Enabled=true
Observability__Loki__Uri=http://loki:3100
Observability__Loki__Labels__app=nelsar-axia
Observability__Loki__Labels__env=prod
```

רכיבי השליחה אוגרים בזיכרון ומשליכים את האירועים הישנים ביותר במקום להאט את ה-API כאשר היעד
אינו זמין. השאירו את יעד הקובץ פעיל כגיבוי.

### רמות לוג

`Serilog:MinimumLevel` (ראו [מדריך הגדרות](configuration.md#serilog)). לבחינה מעמיקה יותר של
תעבורת LDAP, העלו את `Nelsar.Axia` לרמת `Debug`:

```bash
Serilog__MinimumLevel__Override__Nelsar.Axia=Debug
```

## אזהרות שכדאי להגדיר עבורן התרעה

| הודעה | משמעות |
| --- | --- |
| `Directory … is reached over plain LDAP because its security is set to None` | סיסמאות עוברות ברשת בטקסט גלוי. |
| `Role mapping … names its group as '…' and grants … to nobody` | מיפוי מדור קודם לפי שם; המערכת מתעלמת ממנו. |
| `Error enumerating LDAP users/computers/… after N entries` | הרשימה נקטעה באמצע; היא מדווחת כחלקית. בדרך כלל בגלל מגבלת גודל או זמן של השרת. |
| `Request named provider …, which is neither an active row nor a configured section` | לקוח מבקש ספרייה שאינה קיימת. |
| `No available LDAP endpoints found for …` | כל השרתים המארחים של הספרייה אינם זמינים. |
| `… refused after …` (Warning) עם הרשאה | מישהו ניסה לבצע פעולה שאסורה לו; בדקו את יומן הביקורת. |
| `Nelsar.Axia.Api terminated unexpectedly` (Fatal) | העלייה נכשלה; פרטי החריגה מציינים מדוע. |

## מסד הנתונים

PostgreSQL, או SQLite, בהתאם לערך של `Database:Provider`, בכתובת `ConnectionStrings:DefaultConnection`;
ראו [מדריך הגדרות](configuration.md#database-and-connectionstrings). הטבלאות זהות בשניהם.

| טבלה | תוכן |
| --- | --- |
| `Providers` | ספריות שנוספו דרך ה-API, עם סיסמאות bind מוצפנות |
| `RoleMappings` | קבוצה → תפקיד |
| `RolePermissions` | תפקיד → הרשאה |
| `RateLimitSettings` | מגבלות לפי מדיניות |
| `AuditEvents` | יומן הביקורת (מאונדקס לפי זמן) |
| `UserLookups` | מיפוי id → כתובת, כדי שניתן יהיה לפענח מזהה משתמש בחזרה לרשומה שלו |
| `__EFMigrationsHistory` | מיגרציות שהוחלו. ב-SQLite, הטבלה `__EFMigrationsLock` שלצדה היא המנעול שנלקח בזמן החלתן; PostgreSQL נועל את טבלת ההיסטוריה עצמה. |
| `LdapConfigurations`, `LdapAttributeMappings` | מדור קודם (legacy). שורה אחת נכתבת בהפעלה הראשונה; שום רכיב אינו קורא אותה. |

בכל הפעלה ה-API מבצע, לפי הסדר:

1. מאמת את ההגדרות `Database`, `Jwt`, `Encryption`, `Ldap` ו-`RoleMappings`.
2. מחיל מיגרציות ממתינות — הסט המתאים למסד הנתונים — תחת נעילת המיגרציות, כך ששני
   מופעים שעולים בו-זמנית לא יחילו אותן במקביל.
3. זורע (seeds) את מה שחסר: מיפויי תפקידים מתוך `RoleMappings:GroupDns` (רק בטבלה ריקה),
   מדיניות הגבלת קצב חסרה, הרשאות תפקיד כברירת מחדל (רק בטבלה ריקה), ושורת ה-`LdapConfigurations`
   הישנה שאינה בשימוש.
4. ממיר מיפויים גלובליים שעדיין כתובים לפי שם ל-DNs שהוגדרו.
5. מתעד בלוג כל מיפוי שנותר לפי שם.
6. מסרב להמשיך ללא מיפוי Admin לפי DN.

הזריעה לעולם אינה דורסת שינויים שביצע מנהל מערכת.

### גיבוי ושחזור

גבו את `Encryption:Key` עם כל גיבוי: בלעדיו, סיסמאות ה-bind השמורות בגיבוי אינן ניתנות
לקריאה. הנתונים של הספרייה עצמה אינם נמצאים במסד נתונים זה; גבו את הספרייה באמצעים
שלה.

**PostgreSQL**: הפעילו `pg_dump` בזמן שה-API רץ, ו-`pg_restore` לתוך מסד נתונים ריק לצורך שחזור.

```bash
pg_dump --format=custom --file="/backups/nelsar-axia-$(date +%F).dump" "host=db.internal dbname=nelsar_axia user=nelsar_axia"
pg_restore --dbname="host=db.internal dbname=nelsar_axia user=nelsar_axia" --no-owner /backups/nelsar-axia-2026-10-20.dump
```

בהתחלה המהירה: `docker compose exec postgres pg_dump -U nelsar_axia --format=custom nelsar_axia > nelsar-axia.dump`.

**SQLite**: מסד הנתונים הוא קובץ אחד (בתוספת `-wal`/`-shm` בזמן שה-API רץ). גבו אותו
בעקביות באמצעות הגיבוי של SQLite עצמו, או עצרו את ה-API והעתיקו את הקובץ:

```bash
sqlite3 /data/nelsar-axia.db ".backup '/backups/nelsar-axia-$(date +%F).db'"
```

כדי לשחזר כל אחד מהם, עצרו את ה-API, החזירו את מסד הנתונים והפעילו אותו. מיגרציות יעדכנו
גיבוי ישן יותר לגרסה הנוכחית.

### מעבר למסד נתונים אחר

הפקודה `copy-database` מעתיקה כל טבלה ממסד נתונים אחד לאחר, בין כל שני מנועים.
זו הדרך שבה פריסה שהתחילה על SQLite — כמו כל פריסה לפני גרסה 0.3 — עוברת ל-PostgreSQL.

היא מעתיקה לתוך מסד הנתונים שאליו ה-API מוגדר, ונקראת באופן שבו ה-API קורא אותו, כך
שהשלבים הם: הגדירו את מסד הנתונים החדש, העתיקו, הפעילו.

1. עצרו את ה-API. גבו את מסד הנתונים הישן.
2. צרו מסד נתונים ריק ב-PostgreSQL וחשבון שבבעלותו.
3. כוונו את התצורה אליו — `Database__Provider=PostgreSql` והערך של
   `ConnectionStrings__DefaultConnection` — אך אל תפעילו את ה-API עדיין: בהפעלה הראשונה
   שלו הוא זורע את מסד הנתונים, וההעתקה פועלת רק אל תוך מסד נתונים ריק.
4. הריצו את התמונה עם `copy-database`, תוך ציון מסד הנתונים הישן, עם אותה תצורה:

   ```bash
   docker run --rm --env-file axia.env -v /srv/nelsar-axia/data:/old:ro \
     ghcr.io/nelsar/axia-api:x.y.z copy-database --from-provider Sqlite --from "Data Source=/old/nelsar-axia.db"
   ```

   מקוד המקור: `dotnet Nelsar.Axia.Api.dll copy-database --from-provider Sqlite --from "Data Source=…"`.

5. הפעילו את ה-API. הוא ימצא את הטבלאות שלו ממוגרות ומאוכלסות, ולא יזרע דבר.

מה הפקודה עושה, ומה היא מסרבת לעשות:

- מסד הנתונים הישן נשאר כפי שהיה. קובץ SQLite מועתק, יחד עם ה-`-wal` שלו אם כיבוי השאיר
  כזה, לתיקייה זמנית, נקרא משם והעותק נמחק, כך שהקובץ המקורי לעולם אינו נפתח וניתן לחבר
  אותו לקריאה בלבד. נתיב SQLite שאינו קיים מניב שגיאה במקום קובץ ריק חדש.
- היא מסרבת למסד נתונים ישן שהסכמה שלו מפגרת אחרי גרסה זו. הפעילו עליו גרסה זו פעם אחת,
  עם ה-`Database:Provider` שלו, מה שמעדכן אותו, ולאחר מכן העתיקו.
- היא מסרבת ליעד שכבר יש בו שורות בטבלה כלשהי.
- היא מעתיקה הכול בטרנזקציה אחת ובודקת את מספר השורות בכל טבלה מול מסד הנתונים הישן
  לפני הביצוע (commit), כך שכשל משאיר את היעד ריק כפי שהיה.
- סיסמאות bind מועתקות כפי שהן מאוחסנות, מוצפנות, כך שמסד הנתונים החדש זקוק לאותו
  `Encryption:Key`.

אותה פקודה מעבירה מסד נתונים בחזרה ל-SQLite, או בין שני שרתי PostgreSQL.

**ההתחלה המהירה**, מגרסה 0.2 או מוקדמת יותר: מסד הנתונים של SQLite שלה נמצא ב-volume
`nelsar-axia_api-data`, שההתחלה המהירה כבר אינה מחברת. כדי להעביר את עקבות הביקורת שלו,
לפני ההרצה הראשונה של `docker compose up` בגרסה החדשה:

```bash
docker compose up -d --wait postgres
docker compose run --rm -v nelsar-axia_api-data:/old:ro api copy-database --from-provider Sqlite --from "Data Source=/old/nelsar-axia.db"
docker compose up -d
```

### שמירת יומן הביקורת

אין ניקוי אוטומטי. הטבלה גדלה בשורה אחת עבור כל התחברות וכל שינוי. כדי לקצר אותה,
ב-PostgreSQL:

```sql
DELETE FROM "AuditEvents" WHERE "Timestamp" < '2025-01-01';
```

ב-SQLite, שבה חותמת הזמן היא טקסט ב-UTC:

```bash
sqlite3 /data/nelsar-axia.db "DELETE FROM AuditEvents WHERE Timestamp < '2025-01-01'; VACUUM;"
```

ייצאו קודם אם עליכם לשמור את ההיסטוריה.

## מטמונים (Caches)

כל מה שה-API שומר במטמון, ולכמה זמן. שינוי שבוצע מחוץ ל-API (ישירות במסד הנתונים, או
בספרייה) נראה לכל המאוחר לאחר עיכוב זה.

| מה | TTL |
| --- | --- |
| הרשאות של הפונה (מחברות בקבוצות וממיפויים) | 30 שניות |
| פענוח ספרייה (באיזה שרת מארח של איזו ספרייה להשתמש) | 30 שניות; כשלים 5 שניות |
| הגדרות הגבלת קצב | 30 שניות |
| חיפושי מזהה משתמש → רשומה | 30 דקות מתגלגלות (sliding) |

אין מטמון של אובייקטי ספרייה: רשימות וחיפושים תמיד פונים ישירות לספרייה.

## קיבולת

- רשימות ברמת הספרייה כולה קוראות את כל הספרייה (בדפים בגודל `UserSearchPageSize`) ומדפדפות
  את התוצאה עבור הלקוח. עם עשרות אלפי רשומות, רשימה אורכת שניות; כל בקשת דף חוזרת על הקריאה.
- עבודות אצווה (bulk jobs) רצות אחת בכל פעם בעובד רקע (background worker), שורה אחר שורה.
- מופע בודד; הרחיבו משאבים אנכית (scale vertically).

## הפעלה מחדש

הפעלה מחדש בטוחה: אסימונים (tokens) נשארים תקפים (הם חתומים, לא מאוחסנים), וההגדרות נמצאות
במסד הנתונים. **עבודות אצווה שממתינות בתור אובדות**: נקודות הקצה של הסטטוס שלהן מחזירות
`404` לאחר מכן. הניחו לעבודות רצות להסתיים תחילה.
