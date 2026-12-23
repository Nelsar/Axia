---
title: "פריסה בסביבת ייצור"
parent: "עברית"
nav_order: 5
lang: he
dir: rtl
description: >-
  פריסת Nelsar.Axia לשימוש מול משתמשים אמיתיים: תמונת קונטיינר, סודות, פרוקסי הפוך (reverse proxy) ו-TLS,
  חשבון ה-bind, שמירת נתונים (persistence), שדרוגים ורשימת תיוג.
---

# פריסה בסביבת ייצור

כיצד להריץ את Nelsar.Axia עבור משתמשים אמיתיים. קראו את
[SECURITY.md](https://github.com/Nelsar/Axia/blob/main/SECURITY.md), ובמיוחד את המגבלות הידועות,
תחילה: מופע זה מחזיק פרטי הזדהות (credential) שיכולים לשנות את הספרייה שלכם.

## מבנה הפריסה

```
            HTTPS                         HTTP (private)                LDAPS
 browser ─────────► reverse proxy ──┬──► console (nginx, static) 
                    (TLS, :443)     └──► API (:8080) ──────────────────────────► directory
                                              │
                                              ├──► PostgreSQL (TLS)
                                              └──  /app/logs
```

- **מופע API יחיד.** עבודות אצווה (bulk jobs), מוני הגבלת קצב וספירות ניסיונות התחברות כושלים נשמרים
  בתוך התהליך, כך שמופע שני ישמור מונים משלו. הריצו מופע אחד, עם מדיניות הפעלה מחדש (restart policy) במקום
  עותקים מרובים (replicas). מסד הנתונים כבר אינו מה שמונע הרצה של יותר ממופע אחד.
- **PostgreSQL** עבור המצב (state) של ה-API עצמו. SQLite עדיין עובד עבור מופע קטן יחיד; ראו
  [הגדרות](configuration.md#database-and-connectionstrings).
- **המסוף וה-API באותו מקור (origin)** (`https://axia.example.com/` ו-`…/api/`), כך שהדפדפן
  אינו זקוק ל-CORS. כך בנוי ה-nginx של ההתחלה המהירה, וזו הדרך הפשוטה ביותר להגדיר זאת נכון.
- **TLS בפרוקסי**, HTTP רגיל (plain) בפנים, כשהפרוקסי מופיע ב-`ReverseProxy:KnownProxies`.
- **LDAPS אל הספרייה**, עם אימות התעודה שלה.

## תמונות (Images)

כל גרסת שחרור מפרסמת את שתי התמונות ל-GitHub Container Registry, עבור `linux/amd64` ו-`linux/arm64`,
כשהן בנויות מתגית הגרסה. הגרסה החדשה ביותר נמצאת ב-[עמוד השחרורים](https://github.com/Nelsar/Axia/releases).

```bash
docker pull ghcr.io/nelsar/axia-api:x.y.z
docker pull ghcr.io/nelsar/axia-console:x.y.z
```

אותן התמונות נמצאות גם ב-Docker Hub בשמות `nelsar/axia-api` ו-`nelsar/axia-console`, עם אותן
תגיות; כל אחד משני המאגרים (registries) מתאים.

| תגית | מצביעה על |
| --- | --- |
| `x.y.z` | אותו שחרור, תמיד. הצמידו את התגית הזו — או את ה-digest — בסביבת ייצור. |
| `x.y` | גרסת התיקון (patch) החדשה ביותר של `x.y`. |
| `latest` | השחרור החדש ביותר. |

כשהתגית מוצמדת, שדרוג מתבצע רק כשאתם מחליטים עליו, לאחר קריאת
[יומן השינויים](https://github.com/Nelsar/Axia/blob/main/CHANGELOG.md): לפני גרסה 1.0 גרסה משנית (minor) עלולה
להצריך פעולה בעת השדרוג, והערך שלה ביומן מציין מה נדרש. כל תמונה נושאת את נתוני מקור הבנייה (build provenance) שלה ו-SBOM; הפקודה `docker buildx imagetools inspect ghcr.io/nelsar/axia-api:x.y.z` מציגה אותם.

כדי לבנות אותן בעצמכם במקום זאת, מתוך commit שסקרתם — שני קובצי ה-Dockerfile נמצאים במאגר:

```bash
docker build -t nelsar-axia-api:$(git rev-parse --short HEAD) .
docker build -t nelsar-axia-console:$(git rev-parse --short HEAD) frontend
```

| תמונה | בסיס | מאזינה ב- | הערות |
| --- | --- | --- | --- |
| API | `mcr.microsoft.com/dotnet/aspnet:10.0` | `8080` | `ASPNETCORE_ENVIRONMENT` מוגדר כברירת מחדל ל-Production. אין `appsettings.json` בפנים; הגדירו באמצעות משתני סביבה או קובץ מעוגן (mounted file). |
| מסוף (Console) | `nginxinc/nginx-unprivileged:1.27-alpine` | `8080` | נבנה עם `VITE_API_SAME_ORIGIN=true`: הוא פונה אל ה-API באותו מקור (origin) שלו. קובץ ה-[`nginx.conf`](https://github.com/Nelsar/Axia/blob/main/frontend/nginx.conf) שלו מעביר `/api/` ל-`http://api:8080` — כך שברשת של המסוף ה-API חייב להגיב לשם `api`, או שיש לעגן `nginx.conf` משלכם מעל `/etc/nginx/conf.d/default.conf` — ושולח כותרת `Content-Security-Policy` שמתירה אך ורק את המקור שלו עצמו (ללא סקריפטים מוטבעים, וללא סקריפט, סגנון, גופן או API ממקום אחר), `X-Frame-Options: DENY`, `X-Content-Type-Options`, `Referrer-Policy`, `Cross-Origin-Opener-Policy`, `Permissions-Policy` ו-`Strict-Transport-Security` (נכנסת לתוקף ברגע ש-TLS מסתיים בחזית). |

אם המסוף מוגש ממקור שונה מה-API, בנו אותו ללא
`VITE_API_SAME_ORIGIN` (ואז ברירת המחדל שלו היא `http://localhost:5063`, וניתן לשנות זאת במסך
ההתחברות) וציינו את המקור שלו ב-`Cors:AllowedOrigins`.

## תצורה

סביבת ייצור מינימלית עבור ה-API:

```bash
ASPNETCORE_ENVIRONMENT=Production

# סודות: ממאגר הסודות שלכם, לעולם לא מקובץ בתוך התמונה
Jwt__Key=…                      # openssl rand -base64 48
Encryption__Key=…               # openssl rand -base64 32; שמרו אותו, ראו בהמשך
Ldap__AdminPassword=…
ConnectionStrings__DefaultConnection="Host=db.internal;Database=nelsar_axia;Username=nelsar_axia;Password=…;SSL Mode=VerifyFull"

Database__Provider=PostgreSql

Ldap__Server=dc01.corp.example.com
Ldap__BaseDn=DC=corp,DC=example,DC=com
Ldap__AdminUsername=svc-axia@corp.example.com
# Ldap__Security=Ldaps          (ברירת מחדל)
Ldap__TrustedCaCertificatePath=/run/secrets/corp-ca.pem   # אם ה-CA אינו במאגר האמון של התמונה

RoleMappings__GroupDns__Admin=CN=Axia-Admins,OU=Groups,DC=corp,DC=example,DC=com
RoleMappings__GroupDns__UserEditor=CN=Axia-Helpdesk,OU=Groups,DC=corp,DC=example,DC=com

Observability__File__Path=/app/logs/axia-.json

ReverseProxy__KnownProxies__0=10.0.0.7
Jwt__Issuer=axia.example.com
Jwt__Audience=axia.example.com
```

הכול מופיע ב-[מדריך ההגדרות](configuration.md).

### סודות

| סוד | הערות |
| --- | --- |
| `Jwt:Key` | כל מי שמחזיק בו יכול להנפיק אסימון לכל חשבון. החלפתו (rotation) מנתקת את כולם, וזה לא מזיק. |
| `Encryption:Key` | מצפין את סיסמאות ה-bind של ספריות השמורות במסד הנתונים. **אובדנו או שינויו הופכים כל סיסמת bind שמורה לבלתי ניתנת לקריאה**; אז יש להזין לכל ספרייה את הסיסמה שלה מחדש. גבו אותו יחד עם מסד הנתונים. |
| `Ldap:AdminPassword` | חשבון ה-bind. ראו בהמשך. |
| סיסמת מסד הנתונים, בתוך `ConnectionStrings:DefaultConnection` | מי שמחזיק בה יכול לשכתב מיפויי תפקידים והרשאות, וכן את נתיב הביקורת (audit trail). |
| סיסמאות bind של ספריות אחרות | מוזנות דרך ה-API/המסוף; נשמרות מוצפנות. |

השתמשו במנגנון הסודות של הפלטפורמה שלכם (סודות Docker/Kubernetes, סוכן vault הכותב משתני סביבה).
ההתחלה המהירה מראה דרך אחת: קונטיינר `init` כותב מפתחות לתוך volume, וה-entrypoint
טוען אותם (sources) רגע לפני ההפעלה, כך שהם לעולם אינם מופיעים ב-`docker inspect`.

ה-API מסרב לעלות אם מפתח חסר, קצר מדי או מכיל ערך מציין מקום (placeholder).

### שמירת נתונים (Persistence)

| היכן | מה נשמר | אם יאבד |
| --- | --- | --- |
| מסד הנתונים | ספריות, מיפויי תפקידים, הרשאות תפקידים, הגבלות קצב, יומן ביקורת | ההגדרות חוזרות לברירות המחדל מהתצורה; **יומן הביקורת נמחק** |
| `/app/logs` בתוך הקונטיינר (דרך `Observability:File:Path`) | לוגים מתגלגלים ב-JSON | הלוגים נמחקים (אלא אם נשלחו החוצה) |

גבו את מסד הנתונים כפי שמתואר ב-[תפעול](operations.md#backup-and-restore). עגנו את תיקיית הלוגים
כ-volume; התמונה אינה מגדירה אותו. ב-SQLite, גם קובץ מסד הנתונים זקוק ל-volume
— `/data` מיועד לכך.

ה-API רץ כמשתמש חסר הרשאות-על של תמונות ה-.NET, בעל uid **1654**, ולא כ-root. אמצעי אחסון (named volume)
בכל אחד משני הנתיבים מתחיל בבעלותו. תיקייה במארח, או volume שנוצר על ידי גרסה שרצה כ-root,
חייבים לעבור לבעלותו תחילה:

```bash
sudo chown -R 1654 /srv/nelsar-axia/data /srv/nelsar-axia/logs
```

קונטיינר ה-`init` של ההתחלה המהירה מבצע זאת עבור ה-volumes שלו בכל הפעלה.

## פרוקסי הפוך (Reverse proxy) ו-TLS

כל פרוקסי מתאים. הכללים:

1. סיימו את ה-TLS בפרוקסי; השאירו את `Https:RedirectToHttps` כבוי.
2. שלחו `X-Forwarded-For` ו-`X-Forwarded-Proto`, ורשמו את כתובת הפרוקסי ב-`ReverseProxy:KnownProxies`
   (או את הרשת שלו ב-`KnownNetworks`). אחרת כל המשתמשים יחלקו דלי הגבלת קצב (rate-limit bucket)
   אחד ויומן הביקורת יתעד את כתובת הפרוקסי.
3. נתבו `/api/` אל ה-API ואת כל השאר אל המסוף (או הגישו את הקבצים הסטטיים של המסוף ישירות).

nginx בחזית שני הקונטיינרים:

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

ה-API שולח HSTS מחוץ לסביבת Development. Swagger כבוי מחוץ לסביבת Development.

אם ה-API עצמו חייב להחזיק בתעודה (ללא פרוקסי), הגדירו את Kestrel
(`ASPNETCORE_URLS=https://+:8443` ותעודה) והגדירו `Https:RedirectToHttps=true`.

## חשבון ה-bind

כל פעולה מתבצעת באמצעות `Ldap:AdminUsername`. ההרשאות שלו בספרייה הן התקרה של
מה שהיישום יכול לעשות עבור כל מי שמשתמש בו, ולכן תנו לו **רק את מה שהמופע צריך**.
לעולם לא Domain Admin, ולעולם לא ה-root DN של OpenLDAP.

### Active Directory

חשבון שירות ייעודי (למשל `svc-axia`), לא אינטראקטיבי, עם סיסמה ארוכה ואקראית. האצילו הרשאות
על ה-OUs שהיישום מנהל (*Delegate Control* ב-ADUC, או `dsacls`), ובחרו רק את מה שאתם
משתמשים בו:

| יכולת | האצלה על ה-OUs המנוהלים |
| --- | --- |
| קריאה של כל דבר | הרשאת הקריאה כברירת מחדל של *Authenticated Users* מספיקה |
| עריכת משתמשים | כתיבת `displayName`, `mail` באובייקטי משתמש |
| איפוס סיסמאות | *Reset Password* באובייקטי משתמש |
| יצירה / מחיקה של משתמשים | יצירה/מחיקה של אובייקטי *User* (ו-*inetOrgPerson*) |
| קבוצות | כתיבת `member`, `description`; יצירה/מחיקה של אובייקטי *Group* |
| יחידות | יצירה/מחיקה של אובייקטי *organizationalUnit* |
| מחשבים | יצירה/מחיקה של אובייקטי *Computer*; כתיבת `userAccountControl`, `description`, `dNSHostName` |
| העברת רשומות | Delete ב-OU המקור ו-Create ב-OU היעד |

חשבונות מוגנים (`adminCount=1`) נמצאים תחת AdminSDHolder, שעוקף האצלת הרשאות; היישום
מסרב לגעת בהם אלא אם המבצע מחזיק בכל ההרשאות כאן, וגם אז חשבון ה-bind זקוק להרשאות
מפורשות עליהם.

החשבון חייב להיות מסוגל לקרוא את ה-root DSE (הוא יכול כברירת מחדל): היישום קורא אותו כדי
לבחור כיצד להגדיר סיסמאות.

### OpenLDAP

רשומה ייעודית, למשל `cn=axia,ou=services,dc=example,dc=org`, וכללי ACL הנותנים לה גישת כתיבה
רק היכן שנדרש, לדוגמה:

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

בנוסף, גישת `auth` ל-`userPassword` עבור פעולות bind אנונימיות (התחברות) ופעולת ההרחבה
Password Modify (מופעלת כברירת מחדל). שימו לב למגבלת הגודל של השרת עבור חשבון זה
(`olcLimits: dn.exact="cn=axia,…" size.prtotal=unlimited`) אם בספרייה שלכם יש יותר רשומות
מהמגבלה.

הוסיפו את הקבוצות שהופכות משתמש למנהל מערכת ל-`DirectoryProtection:ProtectedGroups`.

## הרצת יותר מספרייה אחת

הוסיפו ספריות דרך המסוף (*LDAP providers*) או `POST /api/v1/providers`. לכל אחת יש
חשבון bind וסיסמה משלה (נשמרת מוצפנת), והגדרת אבטחה משלה. השתמשו ב-LDAPS עבור כולן.
ניתן לתחום מיפויי תפקידים לספרייה אחת. ראו [ספריות](directories.md#several-directories).

## שדרוג

1. קראו את הערות השדרוג ב-[README](https://github.com/Nelsar/Axia#readme) עבור כל גרסה
   שבין הגרסה שלכם לגרסה החדשה. שדרוגים מסוימים דורשים הגדרה לפני שהבנייה החדשה תעלה
   (למשל `RoleMappings:GroupDns:Admin`).
2. **גבו את מסד הנתונים** (ראו [תפעול](operations.md#backup-and-restore)).
3. פרסו את התמונה החדשה. מיגרציות מוחלות אוטומטית בהפעלה, תחת נעילה, לפני שה-API
   מקבל בקשות.
4. עקבו אחר לוג ההפעלה. סירוב עלייה יציין את ההגדרה שיש לשנות.

אין נתיב לשנמוך (downgrade) עבור מסד הנתונים מלבד שחזור הגיבוי.

## רשימת תיוג

לפני שמאפשרים למשתמשים להיכנס:

- [ ] נבנה מתוך commit שנסקר; `dotnet test` עובר.
- [ ] `ASPNETCORE_ENVIRONMENT=Production` (ללא Swagger,‏ HSTS מופעל).
- [ ] `Jwt:Key` ו-`Encryption:Key` נוצרו, נשמרו כסודות, ו-`Encryption:Key` גובה.
- [ ] `Jwt:Issuer`/`Audience` מציינים פריסה זו; `Jwt:ExpiresInMinutes` קצר ככל שניתן לסבול.
- [ ] כל ספרייה משתמשת ב-`Ldaps` או ב-`StartTls`, עם תעודות שעוברות אימות.
- [ ] חשבון ה-bind הוא חשבון ייעודי בעל הרשאות מינימליות, לא Domain Admin ולא root DN.
- [ ] `RoleMappings:GroupDns:Admin` מציין קבוצה אמיתית וקטנה, לפי DN.
- [ ] ב-OpenLDAP,‏ `DirectoryProtection:ProtectedGroups` מפרט את קבוצות המנהלים.
- [ ] `Auth:AllowSelfRegistration` הוא `false`.
- [ ] `Cors` ריק (אותו מקור) או מפרט במדויק את מקור המסוף; `AllowAnyOrigin` הוא `false`.
- [ ] TLS בפרוקסי; `ReverseProxy:KnownProxies` מציין אותו.
- [ ] `Database:Provider` הוא `PostgreSql`, מעל TLS (`SSL Mode=VerifyFull`) כשהשרת הוא
      מארח אחר; גיבויי מסד הנתונים מתוזמנים, ו-`Encryption:Key` נשמר יחד איתם.
- [ ] תיקיית הלוגים היא volume.
- [ ] הלוגים מגיעים למקום שמישהו בודק (קובץ + shipper).
- [ ] מגבלות הקצב נסקרו (`/api/v1/rate-limit-settings`).
- [ ] רשימת ה-*not in scope* ב-README והמגבלות הידועות ב-SECURITY.md נקראו ואושרו:
      ללא ביטול אסימונים, ללא בדיקות ביטול תעודה (revocation) על תעודות ספרייה, מופע יחיד.
