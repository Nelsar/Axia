---
title: "מדוע memberOf ריק ב-OpenLDAP, וכיצד לתקן זאת"
parent: "בלוג"
grand_parent: "עברית"
nav_order: 5
lang: he
dir: rtl
description: >-
  מדוע memberOf ריק ב-OpenLDAP: ה-memberof overlay, שלושת המקרים שבהם הוא עדיין טועה
  (מילוי רטרואקטיבי, object class וקינון), והחיפוש ההפוך מקבוצות שעובד בלעדיו.
---
# מדוע memberOf ריק ב-OpenLDAP, וכיצד לתקן זאת

אתם מריצים שאילתה על משתמש ב-OpenLDAP, מצפים לראות את הקבוצות שלו ב-`memberOf`, והמאפיין אינו
שם — או שהוא ריק, למרות שהמשתמש חבר בבירור בקבוצה. מסנן כמו
`(memberOf=cn=admins,ou=groups,dc=example,dc=org)` אינו מחזיר אף אחד. ב-Active Directory זה
פשוט עובד; ב-OpenLDAP לא.

הסיבה פשוטה ומפילה כמעט את כולם: **OpenLDAP אינו מתחזק את `memberOf` כברירת מחדל.** החברות
נשמרת על ה*קבוצה* (`member` מצביע על המשתמש), לא על המשתמש. ההפניה ההפוכה על גבי המשתמש קיימת
רק אם מפעילים אותה. הנה כיצד לעשות זאת, וחשוב מכך — מדוע כנראה עדיף שלא להסתמך עליה מלכתחילה.

## מדוע הוא ריק

ב-Active Directory, המאפיין `memberOf` מחושב ותמיד קיים. ב-OpenLDAP, קבוצה היא `groupOfNames`
שמאפייני ה-`member` שלה מפרטים את המשתמשים. שום דבר אינו כותב את הקישור ההפוך על גבי כל משתמש
אלא אם נטען ה-**`memberof` overlay** (`slapo-memberof`). התקנת ברירת מחדל אינה טוענת אותו, ולכן
`memberOf` פשוט לעולם אינו מאוכלס.

## פתרון 1: הפעלת ה-memberof overlay

בתצורת `cn=config` (הגדרה דינמית) מודרנית, טענו את המודול והצמידו את ה-overlay למסד הנתונים
שלכם. התאימו את `{1}mdb` למסד הנתונים שלכם בפועל (בדקו בעזרת
`ldapsearch -Y EXTERNAL -H ldapi:/// -b cn=config olcDatabase`):

```ldif
# טעינת המודול (פעם אחת לכל שרת)
dn: cn=module{0},cn=config
changetype: modify
add: olcModuleLoad
olcModuleLoad: memberof

# הצמדת ה-overlay למסד הנתונים
dn: olcOverlay=memberof,olcDatabase={1}mdb,cn=config
changetype: add
objectClass: olcOverlayConfig
objectClass: olcMemberOf
olcOverlay: memberof
olcMemberOfRefInt: TRUE
olcMemberOfGroupOC: groupOfNames
olcMemberOfMemberAD: member
olcMemberOfMemberOfAD: memberOf
```

החילו זאת באמצעות `ldapmodify -Y EXTERNAL -H ldapi:/// -f memberof.ldif`.

הוסיפו גם את **ה-overlay לשלמות התייחסותית (referential integrity, `refint`)**, כך ש-`memberOf`
(ו-`member`) יישארו תקינים כאשר רשומה משנה שם או נמחקת — בלעדיו, מחיקת משתמש משאירה ערכי
`member` תלויים באוויר:

```ldif
dn: cn=module{0},cn=config
changetype: modify
add: olcModuleLoad
olcModuleLoad: refint

dn: olcOverlay=refint,olcDatabase={1}mdb,cn=config
changetype: add
objectClass: olcOverlayConfig
objectClass: olcRefintConfig
olcOverlay: refint
olcRefintAttribute: memberof member manager owner
```

## שלוש המלכודות שה-overlay משאיר אתכם איתן

הפעלתו אינה סוף הסיפור. אלה בדיוק המקרים שבהם `memberOf` עדיין חוזר שגוי:

1. **הוא אינו מבצע מילוי רטרואקטיבי (backfill).** ה-overlay מתחזק את `memberOf` רק עבור חברויות
   ששונו *לאחר* טעינתו. משתמשים שכבר היו בקבוצות אינם מקבלים דבר עד שהחברות שלהם נכתבת מחדש.
   כדי לאכלס רשומות קיימות, הוסיפו מחדש את החברויות (הסירו והוסיפו מחדש כל `member`), או טענו
   מחדש את מסד הנתונים באמצעות `slapcat` / `slapadd`.
2. **הוא עוקב אחר object class אחד ומאפיין אחד.** כברירת מחדל זהו `groupOfNames` עם `member`. אם
   הקבוצות שלכם הן **`groupOfUniqueNames`** (עם `uniqueMember`) או **`posixGroup`** של POSIX
   (עם `memberUid`), ה-overlay מתעלם מהן ו-`memberOf` נשאר ריק עבור אותן חברויות. ניתן לכוון את
   `olcMemberOfGroupOC` / `olcMemberOfMemberAD` לחלופה אחת, אך לא לכולן בו-זמנית.
3. **הוא אינו מרחיב קבוצות מקוננות.** `memberOf` מפרט רק את הקבוצות שהמשתמש הוא חבר *ישיר* בהן.
   משתמש בקבוצה שהיא עצמה חברה בקבוצה אחרת לא יציג את הקבוצה החיצונית.

בסביבה עם רפליקציה ישנה מלכודת רביעית: הריצו את ה-overlay היכן שמתבצעות הכתיבות, ותנו לרפליקציה
להעביר את ה-`memberOf` המתקבל אל העותקים (replicas), במקום להוסיף אותו בנפרד בכל אחד מהם.

## פתרון 2 (היציב): אל תסתמכו על memberOf כלל

אם מה שאתם צריכים בפועל הוא "באילו קבוצות המשתמש הזה חבר?" — עבור התחברות, בדיקת הרשאות או
אפליקציה — התשובה האמינה היא **לחפש מצד הקבוצה**, מה שעובד בין אם ה-overlay טעון ובין אם לא,
ובלי תלות ב-object class שבו הקבוצות שלכם משתמשות. בקשו מהספרייה כל קבוצה שמציינת את המשתמש
הזה, בכל שלוש צורות החברות יחד:

```text
(|(&(objectClass=groupOfNames)(member=<userDN>))
  (&(objectClass=groupOfUniqueNames)(uniqueMember=<userDN>))
  (&(objectClass=posixGroup)(memberUid=<uid>)))
```

כמה כללים הופכים זאת לבטוח:

- **בצעו escaping ל-DN** שאתם מציבים בפנים. שם עלול להכיל סוגריים או כוכבית, וללא escaping הם
  סוגרים את המסנן מוקדם מדי או מרחיבים אותו לקבוצות של אנשים אחרים (escaping לפי RFC 4515).
- הוא מחזיר חברויות **ישירות**, בדיוק כמו ה-overlay; הרחיבו קינון בעצמכם רק אם אתם באמת זקוקים
  לכך.
- זו שאילתה אחת נוספת לכל משתמש, מה שבסדר גמור עבור התחברות או בדיקת הרשאות, אם כי לא עבור
  הצגת אלפי משתמשים בבת אחת.

זוהי הגישה שכדאי להעדיף בקוד, מכיוון שאין לה דרישות מוקדמות בצד השרת ואין לה מצב כשל של
"האם מישהו טען את ה-overlay?". אפליקציה שמקבלת בשקט רשימת קבוצות ריקה גרועה מאפליקציה שתמיד
שואלת את השאלה הנכונה.

## כיצד לאמת

- האם ה-overlay טעון? `ldapsearch -Y EXTERNAL -H ldapi:/// -b cn=config "(olcOverlay=memberof)"`.
- הקבוצות של משתמש, בדרך האמינה: הריצו את המסנן שלמעלה עם ה-DN וה-uid שלו.
- חברות ספציפית: `ldapsearch -b dc=example,dc=org "(&(objectClass=groupOfNames)(member=<userDN>))" dn`.

אם מסלול ה-overlay אינו מציג דבר אך החיפוש ההפוך כן, אתם נתקלים באחת משלוש המלכודות שלמעלה —
לרוב מילוי רטרואקטיבי (backfill), או ה-object class הלא נכון.

## לעשות זאת פעם אחת, נכון

[Nelsar.Axia](https://github.com/Nelsar/Axia) (הפרויקט שאליו שייך בלוג זה) נוקט בגישה ההפוכה:
הוא מחפש את הקבוצות המציינות את החשבון בכל שלוש הצורות, ממזג זאת עם `memberOf` במקומות שבהם
הספרייה כן מספקת אותו, ומבצע escaping ל-DN. כך שחברות בקבוצות — וההרשאות התלויות בה — נכונות
מול OpenLDAP ברירת מחדל ללא overlay, מול כזה שמוגדר רק עבור `groupOfNames`, ומול Active Directory
כאחד.

---

Nelsar.Axia הוא ממשק ווב בקוד פתוח (Apache-2.0) עבור Active Directory, Samba AD ו-OpenLDAP. תוכלו
[לנסות אותו בפקודת Docker אחת](../installation.md) מול OpenLDAP להדגמה ולראות חברות בקבוצות נפתרת
ללא ה-overlay.
