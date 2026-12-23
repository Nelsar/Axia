---
title: "نظرة عامة"
parent: "العربية"
nav_order: 2
lang: ar
dir: rtl
description: >-
  ممَّ يتكوّن Nelsar.Axia والمفاهيم التي تستخدمها بقية صفحات التوثيق:
  الأدلة، والجلسات، والأدوار، والصلاحيات، ومعرّفات الإدخالات.
---

# نظرة عامة

تصف هذه الصفحة ممَّ يتكوّن Nelsar.Axia وتُعرّف المصطلحات التي تستخدمها بقية صفحات التوثيق.

## المكوّنات

```
 browser ──► console (React, static files) ──► API (ASP.NET Core, :5063 / :8080) ──► directory (LDAP/LDAPS)
                                                  │
                                                  └──► PostgreSQL database (settings, audit log)
```

| المكوّن | ما هو | أين يوجد |
| --- | --- | --- |
| **API** | `Nelsar.Axia.Api`، وهو تطبيق ASP.NET Core يعمل على .NET 10. تمرّ كل عملية عبره، وهو الذي يُجري جميع عمليات التحقق. | مشاريع `Nelsar.Axia.*` |
| **وحدة التحكم** | تطبيق صفحة واحدة مبني بـ React + TypeScript. لا يحتفظ بأي حالة تتجاوز الجلسة ولا يفرض أي قيود؛ إنه مجرد واجهة ميسّرة فوق API. | `frontend/` |
| **الدليل** | خادم Active Directory أو OpenLDAP أو أي خادم LDAP آخر خاص بك. توجد الحسابات والمجموعات والوحدات وأجهزة الكمبيوتر هناك وهناك فقط. | لديك |
| **قاعدة البيانات** | PostgreSQL، أو SQLite لنسخة واحدة صغيرة. تحفظ ما لا يوجد في الدليل: اتصالات الأدلة الإضافية، وتعيينات الأدوار، وصلاحيات الأدوار، وإعدادات حدود المعدل، وسجل التدقيق. تُنشأ وتُرحّل عند بدء التشغيل الأول. | خادم PostgreSQL؛ أو، في حالة SQLite، ملف بجانب API أو على وحدة تخزين |

لا ينسخ التطبيق كائنات الدليل إلى قاعدة بياناته أبدًا. كل قائمة وكل عملية بحث هي استعلام LDAP حيّ؛ وكل تغيير يُكتب مباشرةً إلى الدليل.

## المفاهيم

### الدليل (المزوّد)

*الدليل* هو خادم LDAP واحد، أو مجموعة واحدة من خوادم تجاوز الفشل، مع base DN وحساب ربط. يُسمّيه الكود وواجهة API *مزوّدًا* (provider). هناك ثلاثة مصادر يمكن أن يأتي منها:

1. **الدليل الافتراضي**: قسم `Ldap` في الإعدادات. يوجد دائمًا دليل افتراضي؛ وأي طلب لا يحدّد دليلًا يستخدمه.
2. **الأدلة المخزّنة في قاعدة البيانات**: تُنشأ عبر `POST /api/v1/providers` أو شاشة *LDAP providers* في وحدة التحكم. تُشفَّر كلمات مرور الربط الخاصة بها باستخدام `Encryption:Key`.
3. **الأدلة المصرّح عنها في الإعدادات** ضمن `Ldap:Providers:{id}`، وغالبًا ما تُستخدم في عمليات النشر النصية.

يختار الطلب الدليل باستخدام ترويسة `X-LDAP-Provider-Id`. راجع [الأدلة](directories.md).

### نوع المزوّد

كيف يتحدث API مع الدليل:

- **`StandardLdap`** (الافتراضي والموصى به): بروتوكول LDAP v3 القياسي (RFC 4511) عبر مكتبة Novell LDAP. يعمل مع Active Directory وOpenLDAP وeDirectory، على أي نظام تشغيل، عبر LDAPS أو StartTLS.
- **`ActiveDirectory`**: يستخدم `System.DirectoryServices`. يعمل على Windows فقط، ويرفض API البدء به على الأنظمة الأخرى، كما يدير عددًا أقل من أنواع الكائنات: تعيد المجموعات `501 Not Implemented`. يُفضَّل استخدام `StandardLdap` حتى مع AD.

### الجلسة

تسجيل الدخول هو عملية *bind* في LDAP باستخدام اسم الدخول وكلمة المرور الخاصّين بالمستخدم أمام الدليل المختار. إذا نجح الربط، يُصدر API رمز JWT bearer. يسجّل الرمز:

- إدخال الدليل (الـ DN الخاص به) الذي أثبت صحة كلمة المرور؛
- الدليل الذي سجّل الدخول إليه.

يُنفَّذ كل طلب لاحق *بصفته ذلك الإدخال، وفي ذلك الدليل*. وأي طلب يحدّد دليلًا مختلفًا في `X-LDAP-Provider-Id` يُرفض بدلًا من خدمته من دليل آخر.

تستمر صلاحية الرموز لمدة `Jwt:ExpiresInMinutes` (60 دقيقة افتراضيًا) ولا يمكن إبطالها. لا يوجد تسجيل خروج من جانب الخادم ولا رمز تحديث، ولكن الحساب الذي يُعطَّل في الدليل يفقد جلسته خلال 30 ثانية. راجع [SECURITY.md](https://github.com/Nelsar/Axia/blob/main/SECURITY.md#known-limitations).

### الأدوار والصلاحيات

- **الصلاحية** هي عملية محمية واحدة، على سبيل المثال `users.create` أو `groups.manage`. الكتالوج ثابت في الشيفرة البرمجية؛ ويضم 17 صلاحية. راجع [التحكم في الوصول](access-control.md#permissions).
- **الدور** هو مجموعة مُسمّاة من الصلاحيات: `Admin`، و`UserCreator`، و`UserEditor`، و`UserDeleter`، و`User`. مجموعة الأدوار ثابتة؛ وما يحتويه كل دور قابل للتعديل، باستثناء `Admin` الذي يمتلك كل الصلاحيات دائمًا.
- **تعيين الدور** يمنح دورًا لأعضاء مجموعة دليل واحدة، تُحدَّد بواسطة الـ DN الخاص بها.

تُحسَب الصلاحيات عند كل طلب (وتُخزَّن مؤقتًا لمدة 30 ثانية) انطلاقًا من عضوية المجموعات الحالية للإدخال المُسجّل دخوله. ولا تُقرأ أبدًا من الرمز، لذا فإن إزالة شخص ما من مجموعة يسري مفعولها خلال نصف دقيقة دون تسجيل خروجه.

أي حساب لا ينتمي إلى أي مجموعة معيّنة يسجّل الدخول بدور `User`، الذي يملك صلاحية القراءة فقط.

### معرّفات الإدخالات

يُشار إلى المستخدمين والمجموعات والوحدات وأجهزة الكمبيوتر في API عبر `id` (معرّف GUID). لا يُخزَّن هذا المعرّف في أي مكان، بل يُشتقّ من الإدخال نفسه (وبالنسبة للمجموعات والوحدات وأجهزة الكمبيوتر، من الـ DN)، لذا **فإنه يتغير عند إعادة تسمية الإدخال أو نقله**. العميل الذي يحتفظ بمعرّف عبر عملية إعادة تسمية يحصل على `404` وينبغي له إعادة جلب القائمة.

### سجل التدقيق

كل عملية تسجيل دخول، وكل محاولة لتغيير الدليل أو إعدادات التطبيق، تُكتب في سجل التدقيق: من قام بها، وعلى ماذا، وهل سُمح بها، ومتى. ويشمل ذلك المحاولات المرفوضة. راجع [الميزات ← سجل التدقيق](features.md#audit-log).

## بنية الشيفرة البرمجية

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

تتم عمليات التحقق من الصلاحيات في طبقة Application، قبل تنفيذ حالة الاستخدام، وليس في المتحكمات. لا يمكن الوصول إلى أي معالج دون اجتياز التحقق، وهناك اختبار يتحقق من ذلك لكل حالة استخدام محمية. راجع [التطوير](development.md).
