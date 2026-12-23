---
title: "בלוג"
parent: "עברית"
nav_order: 14
has_children: true
permalink: /he/blog/
lang: he
dir: rtl
description: >-
  הערות על תפעול Active Directory, Samba AD ו-OpenLDAP — האצלת הרשאות, המבנה הפנימי של שירותי ספרייה
  והטעויות שקל לעשות — מאת האנשים שבונים את Nelsar.Axia.
---

# בלוג

הערות על תפעול Active Directory, Samba AD ו-OpenLDAP — האצלת הרשאות, המבנה הפנימי של שירותי ספרייה
והטעויות שקל לעשות — מאת האנשים שבונים את [Nelsar.Axia](../index.md). כל פוסט
עומד בפני עצמו; Axia מופיעה רק במקום שבו היא התשובה הכנה.

- [איך לאפשר לצוות התמיכה לאפס סיסמאות ב-Active Directory בלי RSAT](helpdesk-reset-ad-password-without-rsat.md)
  — ארבע דרכים להאציל איפוסי סיסמאות, והכלל האחד שכל אחת מהן חייבת לשמור עליו.
- [ממשק ווב ל-OpenLDAP: השוואת האפשרויות](openldap-web-interface-options.md)
  — phpLDAPadmin, LAM והכלים המבוססים על חשבון שירות, מקובצים לפי הגורם שאוכף את ההרשאות.
- [ניהול Samba AD מהדפדפן](manage-samba-ad-from-the-browser.md)
  — אפשרויות הווב עבור דומיין Samba, ושלושת המאפיינים הייחודיים של Samba שכל אחת מהן חייבת לטפל בהם נכון.
- [הגדרת סיסמת Active Directory דרך LDAP: unicodePwd מול userPassword](set-ad-password-over-ldap-unicodepwd.md)
  — מדוע userPassword נכשל בשקט, איך unicodePwd עובד, ומה משמעות השגיאות.
- [מדוע memberOf ריק ב-OpenLDAP, ואיך לתקן את זה](openldap-memberof-empty.md)
  — ה-memberof overlay, המקרים שבהם הוא עדיין טועה, והחיפוש ההפוך שתמיד עובד.
- [מתקפת LDAP pass-back, ואיך להגן על קונסולת ווב](ldap-pass-back-attack.md)
  — איך סיסמת bind שמורה נגנבת על ידי הפניית המארח מחדש, והכלל שעוצר את זה.
- [adminCount ו-SDProp: מדוע המנהל שקודם זה עתה אינו מוגן](admincount-sdprop-admin-not-protected.md)
  — מה המשמעות האמיתית של adminCount, שלוש הדרכים שבהן הוא מטעה, וזיהוי ההגנה לפי SID.
- [אימות LDAP בצורה נכונה: המלכודות שאנשים נופלים בהן](ldap-authentication-done-right.md)
  — search-then-bind, עקיפת הסיסמה הריקה, הרשאות לפי קבוצות, ומתי להשתמש ב-OIDC.
