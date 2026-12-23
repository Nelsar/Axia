---
title: "ספריית בדיקה מקומית"
parent: "עברית"
nav_order: 4
lang: he
dir: rtl
description: >-
  שרת OpenLDAP לפיתוח במבנה של דומיין Active Directory, עם כ-1,500 חשבונות,
  כ-2,000 מחשבים וכ-110 קבוצות, להתנסות ב-Nelsar.Axia במחשב שלכם.
---

# ספריית בדיקה מקומית

[`deploy/dev`](https://github.com/Nelsar/Axia/tree/main/deploy/dev) היא סביבת OpenLDAP לפיתוח
ולבדיקות ידניות. היא מכילה מספיק נתונים כדי שרשימות, דפדוף (paging) וחיפוש יתנהגו כפי שהם מתנהגים
מול דומיין אמיתי, והיא מעוצבת בצורת Active Directory במקומות שבהם זה משנה ליישום.

זוהי **אינה** הספרייה של ההתחלה המהירה (quick start). ההתחלה המהירה מריצה את הכול ב-Docker ופונה
אל הספרייה שלה על גבי LDAPS בתוך הרשת של Docker. סביבה זו חשופה במחשב שלכם כדי שמופע
API שרץ מתוך ה-IDE או באמצעות `dotnet run` יוכל לגשת אליה.

## הפעלה, עצירה ואיפוס

```bash
docker compose -f deploy/dev/docker-compose.ldap.yml up -d --wait     # הפעלה (ההפעלה הראשונה טוענת נתונים, כ-40 שניות)
docker compose -f deploy/dev/docker-compose.ldap.yml down             # עצירה, שמירת הנתונים
docker compose -f deploy/dev/docker-compose.ldap.yml down -v          # עצירה ומחיקה של הכול
```

ב-Linux ללא חברות בקבוצת `docker`, הוסיפו `sudo` לפני כל פקודה.

הנתונים נטענים רק ב**הפעלה הראשונה של ספרייה ריקה**. כדי להחיל שינוי באחד
מקובצי ה-LDIF, הריצו `down -v` והפעילו מחדש.

| | |
| --- | --- |
| כתובת | `ldap://127.0.0.1:389`, פרוטוקול LDAP רגיל, ללא TLS |
| Base DN | `dc=example,dc=org` |
| מנהל הספרייה | `cn=admin,dc=example,dc=org` / `adminpassword` |
| מנהל התצורה (`cn=config`) | `cn=admin,cn=config` / `config` (ברירת המחדל של התמונה) |
| הסיסמה של כל חשבון | `Axia-Demo-1` |

TLS כבוי בכוונה. התעודה של ההתחלה המהירה מציינת את שם המארח `openldap`, שתהליך
מחוץ ל-Docker אינו פונה אליו בשם זה, ולא ניתן להקל על אימות התעודה ב-API.
הגדירו את ה-API עם `Ldap:Security=None` עבור ספרייה זו; ראו
[התקנה, נתיב 3](installation.md#path-3-from-source-against-the-local-test-directory).

אותו קובץ מפעיל גם PostgreSQL עבור המצב (state) הפנימי של ה-API, שאליו תצורת הדוגמה של
Development כבר מצביעה:

| | |
| --- | --- |
| כתובת | `127.0.0.1:5432` |
| מסד נתונים, משתמש | `nelsar_axia` / `nelsar_axia` |
| סיסמה | `nelsar-axia-dev` |

הפקודה `up -d --wait postgres` מפעילה אותו לבדו, עבור API שמכוון לספרייה משלכם. `down -v`
מוחקת את הנתונים שלו יחד עם נתוני הספרייה.

## מה יש בה

הקבצים נטענים לפי סדר השמות:

| קובץ | נטען בתור | תוכן |
| --- | --- | --- |
| [`ad-schema.ldif`](https://github.com/Nelsar/Axia/blob/main/deploy/dev/ad-schema.ldif) | `40-ad-schema` | המחלקות `user`, `computer` ו-`group` של AD והתכונות שבהן ה-API משתמש (`sAMAccountName`, `userPrincipalName`, `userAccountControl`, `dNSHostName`, `operatingSystem`, `operatingSystemVersion`, `groupType`, `managedBy`, `adminCount`, `lastLogonTimestamp`, …), עם ה-OIDs המקוריים של AD. |
| [`ad-memberof.ldif`](https://github.com/Nelsar/Axia/blob/main/deploy/dev/ad-memberof.ldif) | `45-ad-memberof` | מפנה את ה-overlay של `memberOf` אל `group`/`member`, כפי ש-AD מתחזק אותו. |
| [`../quickstart/bootstrap.ldif`](https://github.com/Nelsar/Axia/blob/main/deploy/quickstart/bootstrap.ldif) | `50-demo` | חשבונות ההדגמה וקבוצות התפקידים של ההתחלה המהירה. |
| [`test-data.ldif`](https://github.com/Nelsar/Axia/blob/main/deploy/dev/test-data.ldif) | `60-test` | חשבון וקבוצת UserDeleter, יחידות נוספות, וצורות הקבוצות שה-API קורא: `groupOfNames`, `groupOfUniqueNames`, `posixGroup`, וקבוצה מקוננת. |
| [`bulk-users.ldif`](https://github.com/Nelsar/Axia/blob/main/deploy/dev/bulk-users.ldif) | `70-bulk` | 300 חשבונות בסגנון OpenLDAP (`inetOrgPerson`) תחת `ou=staff`, עם קבוצה לכל מחלקה. |
| [`ad-data.ldif`](https://github.com/Nelsar/Axia/blob/main/deploy/dev/ad-data.ldif) | `80-ad-data` | דומיין במבנה AD תחת `ou=Corp`. ראו להלן. |

סך הכול לאחר הפעלה נקייה: כ-1,525 חשבונות, 2,056 חשבונות מחשב, 20 מדפסות, 110
קבוצות ו-74 יחידות ארגוניות.

### חשבונות שמתחברים עם תפקיד

| שם התחברות | תפקיד | קבוצה |
| --- | --- | --- |
| `admin.demo` | Admin | `cn=axia-admins,ou=groups,dc=example,dc=org` (מוגנת) |
| `creator.demo` | UserCreator | `cn=axia-creators,ou=groups,…` (`groupOfUniqueNames`) |
| `editor.demo` | UserEditor | `cn=axia-editors,ou=groups,…` |
| `deleter.demo` | UserDeleter | `cn=axia-deleters,ou=groups,…` |
| `user.demo` | User | ללא |

כל חשבון אחר מתחבר בתור `User`.

### הדומיין במבנה AD (`ou=Corp`)

```
ou=Corp,dc=example,dc=org
├── ou=Users
│   └── ou=Almaty | Astana | Shymkent | Karaganda
│       └── ou=IT | Finance | Sales | HR | Marketing | Support | Logistics | Legal | Management
├── ou=Disabled Users          leavers, userAccountControl 514
├── ou=Service Accounts        adm.* (adminCount=1) and svc.* accounts
├── ou=Computers
│   ├── ou=Workstations
│   │   └── ou=Almaty | Astana | Shymkent | Karaganda     ALA-WS-00001, ALA-NB-00002, …
│   ├── ou=Servers
│   │   └── ou=Domain Controllers | File | Database | Web | Application | Remote Desktop
│   └── ou=Printers            device entries (RFC 4519), not AD computers
└── ou=Groups
    ├── ou=Security            DL-VPN-Users, DL-Share-*-RW/RO, GG-Workstations-*, GG-Servers, …
    ├── ou=Distribution        All Staff, Managers, Sales Team, … (with mail)
    ├── ou=Departments         GG-<dept>-<office>, GG-<dept> (nested), GG-Office-*
    ├── cn=Domain Admins       adminCount=1
    ├── cn=Enterprise Admins   adminCount=1
    ├── cn=Server Operators    adminCount=1
    ├── cn=Domain Users        every enabled account
    └── cn=Domain Computers    every computer account
```

**חשבונות** נושאים `cn` כשם התצוגה (כמו ב-AD), `sAMAccountName` (`first.last`, עד
20 תווים לכל היותר), `userPrincipalName` ו-`mail` (`first.last@example.org`), `title`,
`department`, `company`, `employeeID`, `l`, `telephoneNumber`, `mobile`, `manager` ו-`lastLogonTimestamp`.
כ-4% מהם מושבתים (`userAccountControl` 514) ונמצאים ב-`ou=Disabled Users`.

**מחשבים** נושאים `sAMAccountName` עם `$` בסופו, `dNSHostName`, `operatingSystem` ו-`operatingSystemVersion`
(Windows 10/11, Windows Server 2019/2022, Ubuntu, RHEL, macOS),
`userAccountControl` (4096 לתחנת עבודה, 8192 לבקר דומיין, +2 כאשר מושבת, כ-6% מהם מושבתים),
`managedBy` (הבעלים), `location` ו-`lastLogonTimestamp`.

**קבוצות** הן אובייקטי `group` של AD עם `sAMAccountName` ו-`groupType` (גלובלית, מקומית לדומיין או
אוניברסלית; אבטחה או תפוצה), חלקן עם `managedBy` או `mail`. הן כוללות קבוצות מקוננות
(`GG-<dept>` מכילה את קבוצות המשרדים; `All Staff` מכילה קבוצות מחלקות) וקבוצה ריקה אחת,
`DL-Empty-Legacy`.

כל אחד מחשבונות אלה יכול להתחבר באמצעות `sAMAccountName`, `userPrincipalName` או `mail`, בתנאי
ש-`Ldap:UserSearchFilter` כולל תכונות אלה (מסנן ברירת המחדל כולל אותן).

### במה היא שונה מ-Active Directory אמיתי

המטרה היא להפעיל ולבדוק את היישום, לא לדמות את AD במלואו. דברים שמתנהגים אחרת:

- **`userAccountControl` אינו נאכף על ידי הספרייה.** OpenLDAP שומר את הדגל אך אינו
  פועל לפיו, כך שחשבון מושבת עדיין מצליח לבצע bind. היישום קורא את הדגל בעצמו, כך שהחשבון
  עדיין נדחה (`401`) ומאבד כל הפעלה (session) שיש לו; Active Directory דוחה את
  ה-bind עוד לפני כן.
- **מחשבים נושאים `sn`.** המחלקה `person` של OpenLDAP דורשת זאת, וזו של AD לא. בשל
  כך, **יצירת מחשב דרך ה-API נכשלת מול ספרייה זו** (`502`, "The directory
  rejected the creation of the entry"): ה-API כותב את סט התכונות של AD, שאין בו `sn`.
  הצגת רשימה, עריכה, הפעלה, השבתה, העברה ומחיקה של מחשבים עובדות כולן.
- **`memberOf` עוקב רק אחרי `group`/`member`.** ה-overlay יכול לעקוב אחר מחלקה אחת בלבד. לכן `memberOf`
  חסר עבור קבוצות `groupOfUniqueNames` (`axia-creators`, `it-staff`). ה-API
  קורא את החברות גם מהקבוצות עצמן, כך שהתפקידים אינם מושפעים.
- **סיסמאות הן `userPassword`**, ומוגדרות דרך פעולת LDAP Password Modify. AD משתמש
  ב-`unicodePwd`.
- **ללא `objectGUID` / `objectSid`**, ללא `whenCreated`, ללא Global Catalog.
- **מגבלות גודל אינן חלות**: ה-API מבצע bind כ-root DN של מסד הנתונים, שאותו OpenLDAP פוטר
  ממגבלות.

## יצירה מחדש של הנתונים

שני המחוללים מבוססי seed קבוע, כך שהם מפיקים את אותו הקובץ בכל פעם אלא אם התבקשו אחרת.

```bash
python3 deploy/dev/generate-ad-data.py                                  # 1,200 משתמשים, 2,000 מחשבים
python3 deploy/dev/generate-ad-data.py --users 5000 --computers 10000   # גדול יותר
python3 deploy/dev/generate-bulk-users.py --count 500                   # החשבונות ב-ou=staff
```

לאחר מכן הריצו `down -v` ו-`up` כדי לטעון זאת. כדי להוסיף קובץ שנוצר לספרייה פעילה במקום זאת:

```bash
ldapadd -x -H ldap://127.0.0.1 -D cn=admin,dc=example,dc=org -w adminpassword -c -f deploy/dev/ad-data.ldif
```

בדיקת התקינות (healthcheck) של compose ממתינה ל-`cn=Domain Computers,ou=Groups,ou=Corp,dc=example,dc=org`,
הרשומה האחרונה שהמחולל כותב, כך ש-`--wait` חוזר רק לאחר שהכול נטען.

## שאילתות שימושיות

```bash
# כל מה שמושבת, משתמשים ומחשבים (כלל ה-bitwise-AND של AD עובד גם ב-OpenLDAP)
ldapsearch -x -LLL -H ldap://127.0.0.1 -D cn=admin,dc=example,dc=org -w adminpassword \
  -b ou=Corp,dc=example,dc=org -E pr=500/noprompt '(userAccountControl:1.2.840.113556.1.4.803:=2)' dn

# הקבוצות של חשבון אחד
ldapsearch -x -LLL -H ldap://127.0.0.1 -D cn=admin,dc=example,dc=org -w adminpassword \
  -b dc=example,dc=org '(sAMAccountName=alexei.rakhimov)' memberOf

# ספירת מחשבים (עם דפדוף, כדי שלא תיחתך במגבלת הגודל של השרת)
ldapsearch -x -LLL -H ldap://127.0.0.1 -D cn=admin,dc=example,dc=org -w adminpassword \
  -b dc=example,dc=org -E pr=500/noprompt '(objectClass=computer)' dn | grep -c '^dn:'
```

## Samba AD

עבור מה שרק Active Directory אמיתי מציג — חשבונות שנוצרים כ-`user` של AD, קבוצות אבטחה,
`unicodePwd`, מדיניות הסיסמאות, קבוצות מוגנות שנמצאות לפי SID — אותו הקובץ כולל בקר דומיין של Samba,
מאחורי profile כך שהוא עולה רק כשמבקשים זאת:

```bash
docker compose -f deploy/dev/docker-compose.ldap.yml --profile samba up -d samba
docker compose -f deploy/dev/docker-compose.ldap.yml cp samba:/export/ca.crt samba-ca.crt
```

ההפעלה הראשונה מקימה (provision) את הדומיין ונמשכת כדקה
(`docker compose … logs -f samba` מציגה `Provisioned AXIA.TEST.`).

| | |
| --- | --- |
| כתובת | `ldaps://127.0.0.1:1636`, עם תעודה עבור `127.0.0.1` ו-`localhost` מתוך ה-CA שהועתק למעלה |
| דומיין, base DN | `AXIA.TEST`, `DC=axia,DC=test` |
| מנהל (Administrator) | `Administrator@axia.test` / `Axia-Admin-1` |
| חשבונות | `admin.demo`, `creator.demo`, `editor.demo`, `user.demo` בתוך `axia-admins`, `axia-creators`, `axia-editors`; `it.admin` בתוך Domain Admins ללא `adminCount`, כפי ש-Samba משאיר כל מנהל שנוצר לאחר ההקמה; `disabled.demo`, כבוי. הסיסמה של כולם `Axia-Demo-1`. |

כדי להפנות אליו את ה-API, בקובץ `appsettings.Development.json`:

```jsonc
"Ldap": {
  "Server": "127.0.0.1",
  "Port": 1636,
  "Security": "Ldaps",
  "TrustedCaCertificatePath": "samba-ca.crt",
  "BaseDn": "DC=axia,DC=test",
  "AdminUsername": "Administrator@axia.test",
  "AdminPassword": "Axia-Admin-1",
  "ProviderType": "StandardLdap"
},
"RoleMappings": {
  "GroupDns": { "Admin": "CN=axia-admins,CN=Users,DC=axia,DC=test" }
}
```

חשבון ה-bind כאן הוא ה-Administrator של הדומיין, שפריסה אמיתית אסור להשתמש בו לעולם;
ראו [פריסה בסביבת ייצור ← חשבון ה-bind](production.md#the-bind-account).
