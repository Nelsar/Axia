---
title: "ספריות"
parent: "עברית"
nav_order: 7
lang: he
dir: rtl
description: >-
  ניהול Active Directory ו-OpenLDAP באמצעות Nelsar.Axia: LDAPS ו-StartTLS, מספר ספריות במקביל,
  מעבר לגיבוי בעת כשל (failover), ומה נקרא ונכתב.
---

# ספריות

כיצד היישום מתחבר לשרתי Active Directory ו-LDAP, כיצד הוא עובד מול כמה מהם במקביל,
מה הוא קורא ומה הוא כותב. החלק האחרון חשוב ביותר לפני שמפנים אותו לסביבת ייצור.

## ספריות נתמכות

| ספרייה | קריאה, חיפוש, התחברות | ניהול | הערות |
| --- | --- | --- | --- |
| **OpenLDAP** | כן | משתמשים, קבוצות, יחידות, מחשבים (עם סכמה דמוית AD) | |
| **Active Directory** | כן | משתמשים, קבוצות, יחידות, מחשבים | חשבונות וקבוצות נוצרים כ-`user` וכ-`group` אבטחה של AD עצמו. |
| **Samba AD** | כן | כמו Active Directory | נבדק ב-CI מול Samba 4.22. ראו [Samba AD](#samba-ad). |
| **Novell eDirectory** | כן | כמו OpenLDAP | נבדק פחות. |
| שרתי LDAP v3 אחרים | ככל הנראה | ככל הנראה | כל שרת עם רשומות `person`, אימות simple bind ודפדוף לפי RFC 2696. |

## סוגי ספקים

| | `StandardLdap` | `ActiveDirectory` |
| --- | --- | --- |
| ספרייה (Library) | Novell LDAP (RFC 4511) | `System.DirectoryServices` |
| מערכת הפעלה | כל מערכת | **Windows בלבד**; העלייה נדחית בכל מקום אחר |
| ספריות | AD, Samba AD, OpenLDAP, eDirectory | AD |
| אבטחת חיבור | LDAPS, StartTLS, None | LDAPS, None (ללא StartTLS) |
| קבוצות | מלא | `501 Not Implemented` |
| מומלץ | **כן** | לא |

שאר עמוד זה עוסק ב-`StandardLdap` אלא אם צוין אחרת.

## אבטחת חיבור

| `Security` | פורט | על גבי הרשת |
| --- | --- | --- |
| `Ldaps` (ברירת מחדל) | 636 | TLS מהבית הראשון. |
| `StartTls` | 389 | חיבור רגיל שמשודרג באמצעות StartTLS; נכשל אם השדרוג נכשל, ולעולם אינו נסוג לחיבור לא מוצפן. |
| `None` | 389 | LDAP רגיל. **סיסמת כל משתמש בהתחברות, וסיסמת ה-bind בכל חיבור, עוברות ברשת באופן קריא.** נרשם כאזהרה בלוג בכל פעם. |

ההתחברות היא פעולת simple bind עם סיסמת המשתמש. לכן TLS חשוב כאן יותר מאשר ברוב
לקוחות ה-LDAP.

**התעודות מאומתות תמיד.** תעודת השרת חייבת להשתרשר אל רשות אישורים (CA) המהימנה על
המארח או מצוינת ב-`Ldap:TrustedCaCertificatePath`, וחייבת לנקוב בשם המארח שאליו ה-API מתחבר.
אין הגדרה שמדלגת על אחת הבדיקות הללו. כדי לסמוך על CA פנימי בלי להתקין אותו
ברמת המערכת:

```jsonc
"Ldap": { "TrustedCaCertificatePath": "/etc/nelsar-axia/corp-ca.pem" }
```

הקובץ יכול להכיל את תעודת ה-CA או, עבור שרת עם תעודה בחתימה עצמית, את תעודת השרת עצמה.
קובץ אחד חל על כל ספריית `StandardLdap`, כולל אלה השמורות במסד הנתונים.

שלילת תעודות (CRL/OCSP) אינה נבדקת. ראו
[SECURITY.md](https://github.com/Nelsar/Axia/blob/main/SECURITY.md#known-limitations).

**Active Directory** דורש תעודה בבקרי הדומיין (domain controllers) עבור LDAPS (מ-AD CS, או כל CA שמארח
ה-API סומך עליו). AD מקבל שינויי סיסמה (`unicodePwd`) רק על גבי חיבור מוצפן, ולכן
`Security=None` מול AD גורם לכך שהגדרת סיסמה תיכשל.

**Global Catalog** — פורטים 3268 ו-3269 מתקבלים לקריאה. כל כתיבה נדחית עם הודעה
המציינת זאת, כיוון ש-Global Catalog הוא לקריאה בלבד.

## מספר ספריות

מופע אחד יכול לשרת מספר ספריות: שני יערות (forests) של AD,‏ AD בנוסף ל-OpenLDAP, ספריית בדיקה
וספריית ייצור.

### מאיפה מגיעות הספריות

| מקור | מנוהל דרך | סיסמת bind | מוצג בבורר ההתחברות |
| --- | --- | --- | --- |
| מקטע `Ldap` | תצורה | תצורה / משתני סביבה | כ-"default" (ללא מזהה) |
| שורות במסד הנתונים | `/api/v1/providers`, מסוף ← *LDAP providers* | מוצפנת עם `Encryption:Key` | כן, כשהיא פעילה |
| מקטעי `Ldap:Providers:{id}` | תצורה | תצורה / משתני סביבה | לא |

לספרייה במסד הנתונים יש: שם, מארח (host), פורט, אבטחה, סוג ספק, שרתי גיבוי למעבר בעת כשל (failover hosts), base DN,
חשבון bind וסיסמה, מסנן חיפוש משתמשים (user search filter), גודל עמוד, ודגל פעילות (active). ספרייה שאינה פעילה
לא ניתנת לשימוש או לבחירה.

מסד נתונים נקי אינו מכיל שורות ספרייה: רק ספריית ברירת המחדל קיימת עד שמוסיפים אחת.
(ה-API גם כותב שורה לתוך טבלה מדור קודם בשם `LdapConfigurations` בעלייה הראשונה, המצביעה אל
`localhost:389`. שום רכיב אינו קורא אותה; היא אינה ספרייה ואינה מופיעה בשום מקום.)

### בחירת ספרייה לכל בקשה

הכותרת `X-LDAP-Provider-Id` מציינת את הספרייה, לפי ה-GUID של השורה או לפי המפתח
`Ldap:Providers:{id}`.

- **ללא כותרת**: ספריית ברירת המחדל (מקטע `Ldap`).
- **בעת ההתחברות**: הכותרת בוחרת את הספרייה שמולה ייבדקו פרטי ההזדהות. המסוף מציג
  בורר כאשר יש יותר מאחת (הוא קורא את `GET /api/v1/providers/selectable`,
  בקשה אנונימית ומוגבלת קצב שמחזירה מזהים ושמות בלבד).
- **לאחר ההתחברות**: האסימון קשור לספרייה שאליה התבצעה ההתחברות. בקשה המציינת ספרייה
  אחרת נדחית, ולעולם לא תטופל מספרייה שונה. השמטת הכותרת תקינה.

הכשלים נשמרים מופרדים:

| מצב | סטטוס |
| --- | --- |
| מזהה ספרייה לא ידוע או לא פעיל | `400` |
| ספרייה שגויה בתצורה (למשל פורט הסותר את האבטחה) | `502` |
| אף מארח של הספרייה אינו זמין | `502` |

### מעבר בעת כשל (Failover)

*שרתי הגיבוי (failover hosts)* של הספרייה (מופרדים בפסיקים) מנוסים לפי הסדר אחרי המארח הראשי, כל אחד
עם בדיקת חיבור TCP של 2 שניות. הראשון שעונה נבחר לשימוש. התשובה נשמרת במטמון למשך 30
שניות; כישלון נשמר במטמון למשך 5 שניות, כך שספרייה לא זמינה לא תיבדק בכל בקשה.

שינוי המארח, הפורט או שרתי הגיבוי של ספרייה **דורש הזנה מחדש של סיסמת ה-bind שלה**.
אחרת הסיסמה השמורה תישלח לכל כתובת שאליה ההגדרה החדשה מצביעה. גם העברת האבטחה ל-`None`
דורשת זאת: אחרת הסיסמה השמורה תעבור ברשת ללא הצפנה. מעבר בין `Ldaps` ל-`StartTls`,
או הפעלת הצפנה, אינם דורשים זאת.

ספריות שנוצרו לפני ש-LDAPS היה קיים הוגדרו ל-`None` על ידי המיגרציה `AddProviderSecurity`
כדי שימשיכו לעבוד. המסוף מסמן אותן כ-*not encrypted*.

## מה היישום קורא

### חשבונות

- חשבון הוא כל רשומה עם `objectClass=person` ש**אינה** `computer` או `contact`.
  מחשבים ואנשי קשר מוחרגים מכל שליפת משתמש, רשימה או כתיבה.
- ההתחברות מחפשת את שם המשתמש (login) תחת ה-base DN, ומנסה לפי הסדר: `Ldap:UserSearchFilter` (כש-`{0}`
  מוחלף בשם המשתמש המוברח/escaped), ולאחר מכן `mail`, `userPrincipalName`, `sAMAccountName` ו-`uid`
  השווים לשם המשתמש, ובמקרה של התחברות בצורת `user@domain`, גם `sAMAccountName` או `uid` השווים לחלק
  שלפני ה-`@`. השלב האחרון מיועד לחשבונות AD שמבצעים bind באמצעות UPN משתמע מבלי לשאת תכונת
  `userPrincipalName`. רשומת החשבון הראשונה שנמצאת היא זו שמולה מתבצע ה-bind עם
  הסיסמה. אם שני חשבונות חולקים אותו שם משתמש או כתובת, הראשון שנמצא מנצח, לכן שמרו
  עליהם ייחודיים.
- תכונות הנקראות: `cn`, `displayName`, `mail`, `uid`, `sAMAccountName`, `userPrincipalName`,
  `memberOf`, `objectClass`, `adminCount`, `objectSid`.
- `GET /api/v1/users/{id}/attributes` מחזיר כל תכונה של הרשומה, כאשר תכונות דמויות פרטי הזדהות
  (סיסמאות, LAPS) מופיעות בשמן אך ערכיהן מוסתרים.

### שיוך לקבוצות

שיוך לקבוצות, עבור תפקידים ועבור תצוגה, נקרא משני הצדדים, כך שגם ספרייה ללא התוסף (overlay)‏
`memberof` עובדת:

| מחלקת קבוצה (class) | תכונת שיוך | מותאמת לפי |
| --- | --- | --- |
| AD `group`, `groupOfNames` | `member` | DN של החשבון |
| `groupOfUniqueNames` | `uniqueMember` | DN של החשבון |
| `posixGroup` | `memberUid` | שם המשתמש (login) של החשבון |
| כל קבוצה | התכונה `memberOf` של החשבון עצמו | DN של הקבוצה |

**קבוצות מקוננות אינן נעקבות.** מפו את הקבוצה שבה החשבון חבר ישירות.

`memberUid` מציין שם משתמש (login), לא רשומה, והוא נשאר בקבוצה לאחר שהחשבון נמחק.
לכן יצירת חשבון ששם המשתמש שלו עדיין מופיע ב-`posixGroup` נדחית עם `409`, כיוון
שהחשבון החדש היה מצטרף לאותה קבוצה — ומקבל את תפקידה — ברגע שהיה מתחבר. הסירו תחילה
את שם המשתמש מהקבוצה, או השתמשו בכתובת אחרת.

### רשימות

רשימות ברמת הספרייה כולה (כל המשתמשים, הקבוצות, היחידות, המחשבים) משתמשות בתוצאות מדופדפות לפי RFC 2696, בגודל עמוד
`UserSearchPageSize` (500). הן קוראות את כל הספרייה ומדפדפות את התוצאה עבור הלקוח. כאשר
הספרייה עוצרת רשימה באמצע, העמודים שכבר נקראו מוחזרים עם
`isComplete: false` במקום שיוצגו כקבוצה המלאה. גורמים נפוצים לכך הם מגבלת גודל
או זמן בצד השרת, או ניתוק חיבור.

### מחשבים

רשומות עם `objectClass=computer` (AD) או `objectClass=device` (RFC 4519, כפי ש-OpenLDAP משתמש עבור
מדפסות והתקנים). מרשומות `device`, מערכת ההפעלה ומצב הזמינות (enabled)
מדווחים כריקים/`null`, ולא מנוחשים.

## מה היישום כותב

הכול נכתב באמצעות חשבון ה-bind. שמות ייחודיים (Distinguished names) וערכי מסננים עוברים בריחה (escaping).

### סיסמאות

נקבעות בדרך שבה הספרייה מגבבת (hashes) אותן, לעולם לא כתכונת טקסט רגיל. השיטה מזוהה מתוך
ה-root DSE של הספרייה:

| הספרייה מפרסמת | שיטה |
| --- | --- |
| יכולות AD | החלפת `unicodePwd` (נדרש חיבור מוצפן) |
| פעולה מורחבת Password Modify (RFC 3062) | Password Modify |
| אף אחת מהן | נדחה: לא נכתבת סיסמה |

כאשר נוצר חשבון חדש וסיסמתו נדחית לאחר מכן (לדוגמה, בגלל מדיניות), החשבון
שנוצר למחצה נמחק שוב.

### חשבונות חדשים

`POST /api/v1/users`, יצירה המונית (bulk create) משורות, והרשמה עצמית — כולם כותבים חשבון, ואז מגדירים את
סיסמתו. סוג החשבון נקבע לפי ה-root DSE של הספרייה: Active Directory, של Windows
או של Samba, מציין זאת ב-`supportedCapabilities`.

ב-Active Directory:

```
dn: CN=<name>,<Ldap:BaseDn>
objectClass: top, person, organizationalPerson, user
cn, displayName: <name>
sn: <last word of name>
mail: <e-mail>
sAMAccountName: <local part of the e-mail>
```

AD יוצר אותו במצב כבוי; ברגע שהסיסמה נקבעת, `userAccountControl` הופך ל-`512`
(`NORMAL_ACCOUNT`: מופעל, נדרשת סיסמה). שם המשתמש חייב להיות
`sAMAccountName` תקין — לכל היותר 20 תווים, ללא אף אחד מהתווים `" / \ [ ] : ; | = , + * ? < >` — ואחרת
הוא נדחה עם `400` לפני שנכתב דבר. שם שכבר תפוס ב-base DN מחזיר `409`.

במקומות אחרים:

```
dn: uid=<local part of the e-mail>,<Ldap:BaseDn>
objectClass: top, person, organizationalPerson, inetOrgPerson
cn, displayName: <name>
sn: <last word of name>
mail: <e-mail>
uid: <local part>
```

- חשבונות חדשים עוברים תמיד אל ה-**base DN**, לא אל OU שנבחרה. העבירו אותם אחר כך באמצעות
  כלי הספרייה שלכם.
- אם הסיסמה נדחית, או שלא ניתן להפעיל את החשבון, הרשומה שנוצרה למחצה
  נמחקת שוב.

### שינויים בחשבון

| שינוי | תכונה |
| --- | --- |
| שם | `displayName` |
| דוא"ל | `mail` בלבד. ה-RDN וה-`uid` נשארים, כך ששם המשתמש אינו משתנה. |
| סיסמה | כמתואר לעיל |
| מחיקה | הרשומה עצמה |

הפנייה לחשבונות נעשית תמיד לפי DN, לעולם לא על ידי חיפוש חוזר של שם משתמש או כתובת.

### קבוצות

- יצירה, ב-Active Directory, כותבת `objectClass: top, group` עם `cn`, `sAMAccountName` (אותו
  השם), `groupType: -2147483646` — קבוצת אבטחה גלובלית, מה שהכלים של AD עצמו יוצרים — ואת
  החברים. במקומות אחרים נכתב `objectClass: top, groupOfNames` עם `cn` והחברים. בשני המקרים נדרש
  לפחות חבר אחד, ו-`description` אם סופק.
- שינוי שם של קבוצת AD משנה את ה-`cn` שלה, לא את ה-`sAMAccountName` שלה (שמה מתקופת טרום-Windows 2000).
- שינוי שם, העברה, תיאור ושיוך חברים עובדים על `group` של AD וכן על `groupOfNames` ו-
  `groupOfUniqueNames`. שמירת חברים **מחליפה את הרשימה בשלמותה** ברשימה שנשלחה.

### יחידות ארגוניות

`objectClass: top, organizationalUnit` עם `ou` ו-`description`. שינוי שם והעברה הם פעולות LDAP
ModDN. מחיקת יחידה שעדיין יש בה רשומות נדחית על ידי הספרייה ומדווחת
כ-`409`; דבר אינו נמחק רקורסיבית.

### מחשבים

יצירה כותבת את המבנה של AD:

```
objectClass: top, person, organizationalPerson, user, computer
cn: <name>
sAMAccountName: <name>$
userAccountControl: 4096           (WORKSTATION_TRUST_ACCOUNT)
description, dNSHostName           (when given)
```

פעולה זו *מכינה מראש (pre-stages)* חשבון שמכונה יכולה לתבוע לעצמה כשהיא מצטרפת לדומיין. היא אינה מצרפת
מכונה. ב-OpenLDAP המחלקה `computer` חייבת להיות קיימת בסכמה, והמחלקה `person` של OpenLDAP
דורשת `sn`, שאינו נכתב, ולכן **יצירת מחשבים נכשלת מול OpenLDAP** (`502`).
כל השאר עובד.

הפעלה והשבתה הופכות את ביט `0x2` ב-`userAccountControl`, ומשאירות את שאר הדגלים ללא שינוי. שינוי שם
מעדכן את `cn` ואת `sAMAccountName`. **מחיקת חשבון מחשב שוללת את האמון של המכונה המצורפת**;
היא תיאלץ להצטרף מחדש לדומיין.

### מה שלעולם אינו משתנה

- חשבון ה-bind עצמו (`Ldap:AdminUsername`), על ידי אף אחד.
- כל אובייקט בעל הרשאות יתר — ב-Active Directory אחת הקבוצות המוגנות שלו, המזוהות לפי SID, או חבר
  באחת מהן בכל עומק קינון שהוא, או כל אובייקט עם `adminCount=1`; או קבוצה ב-
  `DirectoryProtection:ProtectedGroups` וחבריה — פרט למבקש שמחזיק בכל
  ההרשאות כולן.

ראו [בקרת גישה](access-control.md#protected-targets).

## הכנת ספרייה

### Active Directory

1. LDAPS על בקרי הדומיין, עם תעודה ששמה תואם לכתובת שאליה ה-API מתחבר.
2. חשבון שירות עבור ה-bind (ראו [פריסה בסביבת ייצור ← חשבון ה-bind](production.md#the-bind-account)),
   לא Domain Admin.
3. קבוצות אבטחה עבור התפקידים (לדוגמה `Axia-Admins`, `Axia-Editors`). הוסיפו אליהן אנשים ישירות;
   קינון אינו נעקב.
4. `RoleMappings:GroupDns:Admin` מוגדר ל-DN של קבוצת המנהלים.
5. `UserSearchFilter`: ברירת המחדל עובדת. מחשבים ואנשי קשר מוחרגים מהתחברות על ידי ה-API
   עצמו, יהיה המסנן אשר יהיה.
6. `UserSearchPageSize` שווה או נמוך מ-`MaxPageSize` של AD (1000).

### Samba AD

בקר דומיין של Samba הוא Active Directory מבחינת ה-API, דרך `ProviderType: StandardLdap`:
השלבים שלעיל חלים עליו, וכך גם כל מה שעמוד זה אומר על AD. ההבדלים:

1. **LDAPS, או StartTLS.** Samba מסרבת כברירת מחדל ל-simple bind על גבי LDAP רגיל
   (`ldap server require strong auth = yes`), כך ש-`Security: None` נכשל ב-bind; השאירו זאת כך.
2. **התעודה.** Samba יוצרת תעודה בחתימה עצמית בהפעלתה הראשונה, תחת
   `/var/lib/samba/private/tls/`, עבור השם של השרת עצמו בלבד. התחברו לפי שם זה וסמכו
   על `ca.pem` שלה באמצעות `Ldap:TrustedCaCertificatePath`, או — עדיף — תנו ל-Samba תעודה
   מה-CA שלכם עם כל השמות שבהם ה-API עשוי להשתמש (`tls certfile`, `tls keyfile`, `tls cafile` בתוך
   `smb.conf`).
3. **האצלת סמכויות (Delegation)** מוגדרת עם `samba-tool dsacl set`, או עם ADUC של Windows המחובר לבקר
   ה-Samba, כמו ב-Windows AD. חשבון ה-bind עדיין לא צריך להיות Domain Admin.
4. **אין SDProp.** Samba לעולם אינה מגדירה `adminCount` על מנהל שנוצר לאחר יצירת הדומיין
   ([Samba bug 13954](https://bugzilla.samba.org/show_bug.cgi?id=13954)). ה-API אינו
   מסתמך על כך: קבוצות מוגנות מזוהות לפי SID וחבריהן לפי כלל שרשרת החברות של AD,
   ושניהם נתמכים ונענים על ידי Samba.
5. **סיסמה שאופסה** אינה מבטלת את הישנה מיד: Samba מקבלת את הסיסמה הקודמת למשך
   `old password allowed period` דקות, 60 כברירת מחדל.
6. `ProviderType: ActiveDirectory` (ה-`System.DirectoryServices` של Windows) אינו נבדק מול
   Samba; השתמשו ב-`StandardLdap`.

[`deploy/dev/samba`](https://github.com/Nelsar/Axia/tree/main/deploy/dev/samba) בונה בקר
דומיין של Samba עם חשבונות הדגמה; CI מריץ `SambaAdTests` מולו בכל pull request. ראו
[ספריית בדיקה מקומית](local-directory.md#samba-ad).

### OpenLDAP

1. TLS (`olcTLSCertificateFile` וכו') ו-`Security: Ldaps` או `StartTls`.
2. חשבון bind עם הרשאת כתיבה לתת-העצים שהוא מנהל, באמצעות ACLs. הימנעו מביצוע bind בתור ה-
   root DN של מסד הנתונים בייצור: הוא עוקף ACLs ומגבלות.
3. הפעולה המורחבת Password Modify (מופעלת כברירת מחדל ב-`slapd`), כך שסיסמאות מגובבות (hashed)
   על ידי השרת.
4. קבוצות תפקיד (`groupOfNames` היא הפשוטה ביותר).
5. `DirectoryProtection:ProtectedGroups` המפרט את הקבוצות שחבריהן מנהלים את
   הספרייה, ואת קבוצת ה-Admin.
6. עבור חשבונות מחשב, סכמה עם המחלקה `computer` של AD.
   [`deploy/dev/ad-schema.ldif`](https://github.com/Nelsar/Axia/blob/main/deploy/dev/ad-schema.ldif)
   היא דוגמה אחת. שימו לב למגבלת ה-`sn` שלעיל.
