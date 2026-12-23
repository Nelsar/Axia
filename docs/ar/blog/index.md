---
title: "المدونة"
parent: "العربية"
nav_order: 14
has_children: true
permalink: /ar/blog/
lang: ar
dir: rtl
description: >-
  ملاحظات حول تشغيل Active Directory وSamba AD وOpenLDAP — التفويض، والآليات الداخلية
  للدليل، والأخطاء التي يسهل الوقوع فيها — من القائمين على تطوير Nelsar.Axia.
---

# المدونة

ملاحظات حول تشغيل Active Directory وSamba AD وOpenLDAP — التفويض، والآليات الداخلية
للدليل، والأخطاء التي يسهل الوقوع فيها — من القائمين على تطوير [Nelsar.Axia](../index.md). كل مقال
قائم بذاته؛ ولا يظهر Axia إلا حيث يكون هو الإجابة الصادقة.

- [كيفية السماح لفريق الدعم الفني بإعادة تعيين كلمات مرور Active Directory بدون RSAT](helpdesk-reset-ad-password-without-rsat.md)
  — أربع طرق لتفويض إعادة تعيين كلمات المرور، والقاعدة الواحدة التي يجب أن تلتزم بها كل طريقة.
- [واجهة ويب لإدارة OpenLDAP: مقارنة بين الخيارات المتاحة](openldap-web-interface-options.md)
  — phpLDAPadmin وLAM وأدوات حسابات الخدمة، مصنّفةً حسب الجهة التي تفرض الصلاحيات.
- [إدارة Samba AD من المتصفح](manage-samba-ad-from-the-browser.md)
  — خيارات الويب لنطاق Samba، والخصائص الثلاث الخاصة بـ Samba التي يجب أن يتعامل معها كل خيار بشكل صحيح.
- [تعيين كلمة مرور Active Directory عبر LDAP: مقارنة بين unicodePwd وuserPassword](set-ad-password-over-ldap-unicodepwd.md)
  — لماذا تفشل userPassword بصمت، وكيف تعمل unicodePwd، وماذا تعني رسائل الخطأ.
- [لماذا تكون السمة memberOf فارغة في OpenLDAP، وكيفية إصلاح ذلك](openldap-memberof-empty.md)
  — تراكب memberof (overlay)، والحالات التي لا يزال يخطئ فيها، والبحث العكسي الذي ينجح دائماً.
- [هجوم LDAP pass-back، وكيفية حماية لوحة تحكم ويب منه](ldap-pass-back-attack.md)
  — كيف تُسرق كلمة مرور الربط المخزّنة عبر إعادة توجيه المضيف، والقاعدة التي تمنع ذلك.
- [adminCount وSDProp: لماذا لا يكون المسؤول الذي تمت ترقيته حديثاً محمياً](admincount-sdprop-admin-not-protected.md)
  — ما الذي يعنيه adminCount فعلياً، والطرق الثلاث التي يضلّل بها، وتحديد الحماية عبر SID.
- [مصادقة LDAP بالطريقة الصحيحة: المزالق التي يقع فيها الكثيرون](ldap-authentication-done-right.md)
  — البحث ثم الربط (search-then-bind)، وتجاوز كلمة المرور الفارغة، والتفويض انطلاقاً من المجموعات، ومتى يجب استخدام OIDC.
