---
title: "התקנה"
parent: "עברית"
nav_order: 3
lang: he
dir: rtl
description: >-
  דרישות ותלויות של Nelsar.Axia, ושלוש הדרכים להרים מופע פעיל: התחלה מהירה ב-Docker,
  מקוד המקור מול הספרייה שלכם, או מול ספריית בדיקה מקומית.
---

# התקנה

שלוש דרכים להרים מופע פעיל, מהמהירה ביותר ועד לייצוגית ביותר:

1. [התחלה מהירה ב-Docker](#path-1-docker-quick-start): API, מסוף ו-OpenLDAP להדגמה, בפקודה
   אחת. להתנסות מהירה.
2. [מקוד המקור, מול הספרייה שלכם](#path-2-from-source-against-your-directory): ה-API והמסוף
   רצים מעץ העבודה, מופנים אל שרת AD או LDAP שכבר יש ברשותכם.
3. [מקוד המקור, מול ספריית הבדיקה המקומית](#path-3-from-source-against-the-local-test-directory):
   אותו הדבר, מול OpenLDAP זמני במבנה AD בתוך Docker. לפיתוח.

סביבת ייצור מופיעה בעמוד נפרד: [פריסה בסביבת ייצור](production.md). ב-Windows ישנו גם
קובץ MSI שמתקין את המערכת כשירות, ללא Docker: [תוכנית ההתקנה ל-Windows](installation-windows.md).

## דרישות

### מה נדרש, לפי מסלול

| | התחלה מהירה | מקוד המקור | ספריית בדיקה מקומית |
| --- | --- | --- | --- |
| Docker Engine עם Compose v2 | **כן** | — | **כן** |
| .NET SDK 10 | — | **כן** | **כן** |
| Node.js 22 (או 20.19+) ו-npm | — | **כן** | **כן** |
| שרת LDAP / AD נגיש | — | **כן** | — (מסופק) |
| PostgreSQL | — (מסופק) | **כן**, או SQLite, או זה שב-`deploy/dev` | — (מסופק) |
| כלי לקוח של OpenLDAP (`ldapsearch`, `ldapadd`) | — | אופציונלי | אופציונלי, לתשאול ובדיקה |
| Python 3 | — | — | רק ליצירה מחדש של נתוני הבדיקה |
| `openssl` | — | ליצירת מפתחות | ליצירת מפתחות |

הגרסאות שבהן הפרויקט נבנה ונבדק:

| תלות | גרסה | הערות |
| --- | --- | --- |
| .NET SDK | 10.0 (10.0.112) | הקובץ `global.json` אינו מקובע; כל SDK של 10.0 אמור להספיק. |
| ASP.NET Core runtime | 10.0 | להרצת בנייה מפורסמת (published build) ללא ה-SDK. |
| Node.js | 22 (20.19+ עובד) | Vite 8 דורש 20.19 או 22.12 ואילך. ה-CI ותמונת ה-Docker של המסוף נבנים על Node 22. |
| Docker / Compose | Compose v2 (`docker compose`, לא `docker-compose`) | |
| תמונת OpenLDAP (התחלה מהירה, פיתוח) | `osixia/openldap:1.5.0` | |
| PostgreSQL | 17 (`postgres:17-alpine` בהתחלה המהירה, בפיתוח וב-CI) | כל גרסה נתמכת אמורה להספיק. |
| תמונת nginx (קונטיינר המסוף) | `nginxinc/nginx-unprivileged:1.27-alpine` | |

### מערכת הפעלה

- **Linux, macOS, Windows**: כולן מתאימות עבור ה-API עם `ProviderType=StandardLdap`.
- **Windows בלבד**: `ProviderType=ActiveDirectory`. בכל מערכת הפעלה אחרת ה-API מסרב לעלות
  איתו. `StandardLdap` מתקשר עם Active Directory באותה מידה של הצלחה והוא האפשרות המומלצת.

### ספריות שה-API תלוי בהן

משוחזרות אוטומטית על ידי `dotnet restore`; מפורטות כאן כדי שתדעו מה אתם מריצים.

| חבילה | שימוש |
| --- | --- |
| `Novell.Directory.Ldap.NETStandard` 3.6 | LDAP עבור הספק `StandardLdap` |
| `System.DirectoryServices` (+ `.AccountManagement`) 10.0 | הספק `ActiveDirectory` ל-Windows בלבד |
| `Npgsql.EntityFrameworkCore.PostgreSQL` 10.0 | מסד הנתונים, על גבי PostgreSQL |
| `Microsoft.EntityFrameworkCore.Sqlite` 10.0 | מסד הנתונים, על גבי SQLite |
| `Microsoft.AspNetCore.Authentication.JwtBearer` 10.0 | אסימוני bearer (bearer tokens) |
| `MediatR` 12, `FluentValidation` 12 | צינור תרחישי שימוש (use-case pipeline) ואימות קלט |
| `Serilog.AspNetCore` 10, `Serilog.Sinks.Http`, `Serilog.Sinks.Grafana.Loki` | רישום לוגים מובנה ושליחת לוגים |
| `Swashbuckle.AspNetCore` 6.6 | Swagger UI (בסביבת Development בלבד) |

המסוף: React 19, TypeScript 7, Vite 8. שום דבר אחר בזמן ריצה.

### רשת

| מ | אל | פורט | למה |
| --- | --- | --- | --- |
| דפדפן | מסוף | 5500 (פיתוח) / 8080 (קונטיינר) | ממשק המשתמש |
| דפדפן | API | 5063 (פיתוח) | המסוף קורא ל-API ישירות בפיתוח; בהגדרת הקונטיינר, nginx משמש כפרוקסי ל-`/api/` במקום זאת |
| API | ספרייה | 636 (LDAPS, ברירת מחדל), 389 (StartTLS או רגיל), 3268/3269 (Global Catalog, קריאה בלבד) | כל פעולה |
| API | PostgreSQL | 5432 | המצב הפנימי שלו; לא בשימוש עם SQLite |
| API | Logstash / Loki | כפי שהוגדר | רק אם שליחת לוגים מופעלת |

ה-API אינו יוצר חיבורים יוצאים אחרים.

## מסלול 1: התחלה מהירה ב-Docker

דורש Docker עם Compose v2 ותו לא.

```bash
git clone https://github.com/Nelsar/Axia.git
cd Axia
docker compose up
```

ההפעלה הראשונה מושכת את התמונות המשוחררות של ה-API ושל המסוף מ-GitHub Container
Registry, עבור amd64 ו-arm64. `docker compose up --build` בונה אותן מעץ העבודה במקום זאת,
מה שאורך כמה דקות; זה גם מה שקורה כאשר הגרסה המצוינת ב-`docker-compose.yml` טרם
פורסמה. כאשר ה-API מדווח בלוג `Now listening on`, פתחו <http://localhost:8080>.

כל סיסמאות ההדגמה הן `Axia-Demo-1`:

| שם משתמש | תפקיד |
| --- | --- |
| `admin.demo` | Admin |
| `creator.demo` | UserCreator |
| `editor.demo` | UserEditor |
| `user.demo` | User |

מה `docker compose up` מפעיל (ראו
[`docker-compose.yml`](https://github.com/Nelsar/Axia/blob/main/docker-compose.yml)):

| שירות | מה הוא עושה |
| --- | --- |
| `init` | רץ לפני האחרים. יוצר CA ותעודה עבור הספרייה, את `Jwt__Key` ו-`Encryption__Key` של ה-API, ואת סיסמת מסד הנתונים, לתוך Docker volumes. יוצר רק את מה שחסר, כך שהם נשמרים זהים בין הפעלות מחדש. |
| `openldap` | OpenLDAP עם תוכן ההדגמה מתוך [`deploy/quickstart/bootstrap.ldif`](https://github.com/Nelsar/Axia/blob/main/deploy/quickstart/bootstrap.ldif), ב-LDAPS בלבד, לא מפורסם למארח (host). |
| `postgres` | PostgreSQL 17, מסד הנתונים של ה-API, ב-volume בשם `db-data`. לא מפורסם למארח. |
| `api` | ה-API: `ghcr.io/nelsar/axia-api`, או מעץ העבודה עם `--build`. פונה לספרייה על גבי LDAPS ומאמת את התעודה שלה. |
| `console` | `ghcr.io/nelsar/axia-console`: nginx שמגיש את המסוף הבנוי על `127.0.0.1:8080`, ומנתב `/api/` אל ה-API. הרכיב היחיד שמפורסם החוצה. |

ניתן לשנות את הפורט באמצעות `CONSOLE_PORT=9090 docker compose up`, ואת גרסת התמונות באמצעות
`AXIA_VERSION=x.y.z docker compose up`.

`docker compose down` עוצר את המערכת; `docker compose down -v` מוחק גם את הספרייה, את
התעודות שלה, את המפתחות ואת מסד הנתונים.

התחלה מהירה שהוקמה בגרסה 0.2 או מוקדמת יותר שמרה את מסד הנתונים שלה ב-SQLite, ב-volume בשם `api-data`,
שאינו בשימוש יותר; המסד החדש מתחיל ריק. [מעבר למסד נתונים אחר](operations.md#moving-to-another-database)
מראה כיצד להעביר איתכם את הנתונים הישנים.

הספרייה של ההתחלה המהירה נגישה מתוך Docker בלבד. כדי להריץ את ה-API מקוד המקור מול
ספרייה במחשב שלכם, השתמשו במסלול 3.

## מסלול 2: מקוד המקור, מול הספרייה שלכם

### 1. הורדת הקוד ושחזור תלויות

```bash
git clone https://github.com/Nelsar/Axia.git
cd Axia
dotnet restore
npm --prefix frontend ci
```

### 2. יצירת קובצי התצורה

ה-API קורא את `Nelsar.Axia.Api/appsettings.json` ובסביבת Development, גם את
`appsettings.Development.json` מעליו. אף אחד מהם אינו נמצא במאגר, כיוון ששניהם מכילים
סודות. התחילו מקובצי הדוגמה:

```bash
cp Nelsar.Axia.Api/appsettings.json.example Nelsar.Axia.Api/appsettings.json
cp Nelsar.Axia.Api/appsettings.Development.json.example Nelsar.Axia.Api/appsettings.Development.json
```

### 3. יצירת שני המפתחות

```bash
openssl rand -base64 48   # Jwt:Key: מפתח חתימת אסימונים, לפחות 32 בתים
openssl rand -base64 32   # Encryption:Key: מפתח AES עבור סיסמאות bind שמורות
```

הכניסו את הראשון תחת `Jwt:Key` ואת השני תחת `Encryption:Key`. ה-API מסרב לעלות
אם אחד מהם חסר, קצר מדי, פגום או שעדיין מכיל את מציין המיקום (placeholder) מקובץ הדוגמה.

> שמרו על `Encryption:Key` ברגע שהוא בשימוש. סיסמאות ה-bind של ספריות השמורות במסד הנתונים
> מוצפנות באמצעותו; מפתח שונה הופך כל אחת מהן לבלתי קריאה עד שתוזן מחדש.

### 4. חיבור למסד נתונים

קובץ הדוגמה של Development מצביע אל PostgreSQL ב-`deploy/dev`, שדורש Docker בלבד:

```bash
docker compose -f deploy/dev/docker-compose.ldap.yml up -d --wait postgres
```

עבור שרת משלכם, הגדירו את `ConnectionStrings:DefaultConnection` בקובץ
`appsettings.Development.json` שיצביע אליו. כדי להריץ ללא שרת מסד נתונים כלל, השתמשו ב-SQLite:

```jsonc
"Database": { "Provider": "Sqlite" },
"ConnectionStrings": { "DefaultConnection": "Data Source=nelsar-axia-dev.db" }
```

ה-API יוצר את הטבלאות שלו בהפעלה הראשונה. ראו
[מדריך הגדרות](configuration.md#database-and-connectionstrings).

### 5. הפניה אל הספרייה שלכם

ערכו את המקטע `Ldap`. עבור Active Directory מעל LDAPS:

```jsonc
"Ldap": {
  "Server": "dc01.corp.example.com",        // חייב להתאים לשם בתעודה של בקר הדומיין (DC)
  "Security": "Ldaps",                       // ברירת המחדל; פורט 636
  "BaseDn": "DC=corp,DC=example,DC=com",
  "AdminUsername": "svc-axia@corp.example.com",
  "AdminPassword": "…",
  "ProviderType": "StandardLdap"
}
```

עבור OpenLDAP עם StartTLS בפורט 389:

```jsonc
"Ldap": {
  "Server": "ldap.example.org",
  "Security": "StartTls",
  "BaseDn": "dc=example,dc=org",
  "AdminUsername": "cn=axia,ou=services,dc=example,dc=org",
  "AdminPassword": "…"
}
```

אם התעודה של הספרייה הונפקה על ידי CA פנימי שהמכונה אינה נותנת בו אמון, הוסיפו את
`"TrustedCaCertificatePath": "/path/to/ca.pem"`. לא ניתן לכבות את אימות התעודות.

כל הגדרה מתוארת ב[מדריך ההגדרות](configuration.md#ldap). מה שחשבון ה-bind
צריך להיות מורשה לעשות מופיע ב[פריסה בסביבת ייצור ← חשבון ה-bind](production.md#the-bind-account).

### 6. הגדרת המנהלים

ה-API לא יעלה עד שקבוצת ספרייה כלשהי, המצוינת לפי ה-DN המלא שלה, תמופה לתפקיד Admin:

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

רק `Admin` נדרש. השתמשו ב-DN האמיתי של הקבוצה; ה-API בודק את הפורמט, לא שהקבוצה
קיימת. DN שגוי מאפשר ל-API לעלות ומשאיר את כולם ללא יכולת לנהל אותו. ראו
[פתרון תקלות](troubleshooting.md#no-role-mapping-grants-the-admin-role).

ב-OpenLDAP, פרטו גם את הקבוצות שחבריהן מנהלים את הספרייה עצמה, כך שרק Admin של היישום
יוכל לשנות אותן (AD מסמן קבוצות אלה בעצמו):

```jsonc
"DirectoryProtection": { "ProtectedGroups": [ "cn=axia-admins,ou=groups,dc=example,dc=org" ] }
```

### 7. הרצת ה-API

```bash
dotnet run --project Nelsar.Axia.Api --launch-profile http
```

פרופיל ה-`http` מגדיר `ASPNETCORE_ENVIRONMENT=Development` ומאזין בכתובת
<http://localhost:5063>. בהפעלה הראשונה ה-API יוצר את הטבלאות שלו במסד הנתונים, מחיל
מיגרציות ומזין ערכי ברירת מחדל. Swagger UI זמין ב-<http://localhost:5063/swagger> בסביבת Development.

פרופיל ההרצה `https` פועל כ-**Production**: הוא אינו טוען את `appsettings.Development.json`
ואינו מגיש את Swagger.

### 8. הרצת המסוף

```bash
npm --prefix frontend run dev
```

פתחו <http://localhost:5500>. המסוף קורא ל-API ב-`http://localhost:5063` כברירת מחדל;
במסך ההתחברות יש שדה **API address** לשינוי הכתובת. ה-API מקבל דפדפנים בכל פורט loopback
ללא הגדרה מיוחדת. השדה קיים בשרת הפיתוח בלבד: המסוף בתמונת ה-Docker תמיד קורא ל-API
במקור (origin) שלו.

### 9. התחברות

התחברו עם חשבון מהספרייה שלכם: שם משתמש (`uid`, `sAMAccountName`), כתובת
`userPrincipalName`, או כתובת דוא"ל, בהתאם ל-`Ldap:UserSearchFilter`. חברים בקבוצה
הממופה ל-Admin מקבלים את התפקיד Admin. כל השאר מקבלים `User` עד שנוספים מיפויים נוספים.

## מסלול 3: מקוד המקור, מול ספריית הבדיקה המקומית

[`deploy/dev`](https://github.com/Nelsar/Axia/tree/main/deploy/dev) מכיל OpenLDAP עבור
פיתוח: מפורסם על `127.0.0.1:389` ב-LDAP רגיל, עם חשבונות ההדגמה של ההתחלה המהירה וכן
דומיין במבנה Active Directory של כ-1,500 חשבונות, 2,000 מחשבים ו-110 קבוצות — ו-PostgreSQL
על `127.0.0.1:5432` עבור המצב הפנימי של ה-API. [ספריית בדיקה מקומית](local-directory.md)
מתאר מה נמצא בתוכה.

1. שלבים 1–3 של מסלול 2 (קוד, קובצי תצורה, מפתחות).
2. הפעילו את הספרייה, ואת מסד הנתונים לצדה:

   ```bash
   docker compose -f deploy/dev/docker-compose.ldap.yml up -d --wait
   ```

   ב-Linux, אם המשתמש שלכם אינו בקבוצת `docker`, הוסיפו `sudo` לפני הפקודה. ההפעלה הראשונה
   טוענת את כל הנתונים ואורכת כ-40 שניות; `--wait` חוזר כאשר הטעינה מסתיימת.

3. בקובץ `appsettings.Development.json`, הפנו את ה-API אליה:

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

   `Security: None` הוא LDAP רגיל ללא הצפנה. הוא קביל כאן רק משום שהספרייה נמצאת על
   אותה מכונה; ה-API רושם אזהרה על כך בכל חיבור.

4. שלבים 7–8 של מסלול 2. התחברו בתור `admin.demo` / `Axia-Demo-1`.

## בדיקה שהכול עובד

- `http://localhost:5063/swagger` נטען (Development בלבד).
- `POST /api/v1/auth/login` עם חשבון ספרייה עונה `200` עם אסימון:

  ```bash
  curl -s -X POST http://localhost:5063/api/v1/auth/login \
       -H 'Content-Type: application/json' \
       -d '{"email":"admin.demo","password":"Axia-Demo-1"}'
  ```

  השדה נקרא `email` אך מקבל כל שם משתמש שמסנן החיפוש מתאים לו.
- לוח הבקרה של המסוף מציג את השם המחובר ואת התפקיד.

אם ה-API נעצר בהפעלה, שורת הלוג האחרונה מציינת את ההגדרה הבעייתית. ראו
[פתרון תקלות](troubleshooting.md).
