---
title: "استكشاف الأخطاء وإصلاحها"
parent: "العربية"
nav_order: 12
lang: ar
dir: rtl
description: >-
  حالات رفض بدء تشغيل Nelsar.Axia، وإخفاقات تسجيل الدخول، والقوائم غير المعتادة، مع أسبابها.
---

# استكشاف الأخطاء وإصلاحها

ابحث عن العرض، ثم عن السبب. لأي طلب فاشل، يعثر معرّف `X-Correlation-ID` في الاستجابة على
كل سطر سجل أنتجه: راجع [العمليات ← تتبع طلب واحد](operations.md#following-one-request).

## لا يبدأ تشغيل API

تُسمّي الأسطر الأخيرة من السجل الإعداد المعني. الحالات الشائعة:

### لا يوجد تعيين دور يمنح دور Admin

```
[ERR] Role mapping … names its group as 'Administrators' and grants Admin to nobody: mappings by name are ignored. …
[FTL] … No role mapping grants the Admin role by distinguished name, so nobody could administer this application. …
```

**السبب.** لا يوجد تعيين يُسمّي مجموعة Admin باستخدام DN. إما أن `RoleMappings:GroupDns:Admin` غير
مضبوط، أو أن قاعدة البيانات تحتوي على تعيينات من إصدار أقدم تُسمّي المجموعات باستخدام CN (`Administrators`)،
وهو ما يتم تجاهله.

**الحل.** اضبط قيمة DN الفعلية لمجموعة Admin وأعد التشغيل:

```bash
RoleMappings__GroupDns__Admin="CN=Axia-Admins,OU=Groups,DC=corp,DC=example,DC=com"
```

عند التشغيل التالي، تُحوَّل التعيينات العامة بالاسم للأدوار التي تدرجها إلى قيم DN هذه، لمرة واحدة.

**تحقق من صحة قيمة DN.** يتحقق API من التنسيق، وليس من وجود المجموعة فعليًا. تُحفظ قيمة DN الخاطئة
في قاعدة البيانات، ويبدأ API العمل، ولن يتمكن أحد من إدارته. للعثور على قيمة DN الخاصة بمجموعة:

```bash
# Active Directory (PowerShell)
Get-ADGroup Axia-Admins | Select-Object DistinguishedName
# أي دليل LDAP
ldapsearch -H ldaps://dc01.corp.example.com -D 'svc-axia@corp.example.com' -W \
  -b 'DC=corp,DC=example,DC=com' '(cn=Axia-Admins)' dn
```

**هل حفظت قيمة DN خاطئة؟** أصلحها عبر شخص يمتلك `roles.manage`، أو في قاعدة البيانات:

```bash
sqlite3 nelsar-axia.db "SELECT Id, GroupName, RoleName FROM RoleMappings;"
sqlite3 nelsar-axia.db "UPDATE RoleMappings SET GroupName='cn=axia-admins,ou=groups,dc=example,dc=org' WHERE RoleName='Admin';"
```

في قاعدة بيانات التطوير، يمكنك أيضًا حذف الملف وترك API يعيد إنشائه.

**ملاحظة حول العناصر النائبة.** العنصر النائب مثل `"<DN of the admins group>"` آمن: لأنه ليس
قيمة DN، فيُرفض بدء التشغيل قبل كتابة أي شيء. أما قيمة DN مختلقة ولكنها صحيحة التنسيق فليست آمنة.

### `RoleMappings:GroupDns:X is '…', which is not a distinguished name`

يجب أن تكون القيمة DN كاملاً (`CN=…,OU=…,DC=…`)، وليس اسم مجموعة.

### `Jwt:Key …` / `Encryption:Key …`

مفقود، أو قيمة نائبة (`CHANGE_ME…`)، أو قصير جدًا، أو (بالنسبة إلى `Encryption:Key`) ليس بصيغة base64 بطول 16 أو 24
أو 32 بايت. التوليد:

```bash
openssl rand -base64 48   # Jwt:Key
openssl rand -base64 32   # Encryption:Key
```

### `Ldap:Security is Ldaps … and Ldap:Port is 389`

إعدادات تعود إلى ما قبل أن يصبح LDAPS هو الوضع الافتراضي. اختر: المنفذ 636 (LDAPS)، أو `Security: StartTls`
على 389، أو `Security: None` (LDAP عادي غير مشفّر، حيث تكون كلمات المرور مقروءة عبر الشبكة).

### مزوّد `ActiveDirectory` على Linux/macOS

يتطلب `ProviderType=ActiveDirectory` نظام Windows. استخدم `StandardLdap`، فهو يعمل مع AD.

### يبدو أن `appsettings.Development.json` يتم تجاهله

لا يُقرأ إلا عندما يكون `ASPNETCORE_ENVIRONMENT=Development`. يضبط ملف التشغيل `http` هذا المتغير؛
بينما يعمل ملف `https` بوضع **Production**. وتشغيل `dotnet run` بدون ملف تشغيل يستخدم الملف الأول (`http`).

### المنفذ قيد الاستخدام بالفعل

تعمل نسخة أخرى من API (`ss -ltnp | grep 5063`)، أو أن المنفذ 8080/5500 الخاص بوحدة التحكم محجوز.

## فشل تسجيل الدخول

| الاستجابة | السبب المحتمل |
| --- | --- |
| `401` | كلمة مرور خاطئة، أو لا يوجد حساب يطابق اسم الدخول. يظهر الاثنان بالطريقة نفسها عمدًا. تحقق من اسم الدخول باستخدام `ldapsearch` عبر مرشح البحث. |
| `401` أو `502` لكل حساب | تحقق من حساب الربط (`Ldap:AdminUsername`/`AdminPassword`): يتم البحث عن اسم الدخول بواسطته قبل ربط المستخدم نفسه. يحتوي السجل على خطأ الدليل. |
| `429` "Too many requests" | حد `auth-login`: 5 محاولات في الدقيقة لكل عنوان. أو `auth-login-account`: 5 محاولات تسجيل دخول فاشلة لهذا الحساب خلال 15 دقيقة من أي مكان. انتظر مدة `Retry-After`، أو ارفع الحد ضمن *تحديد المعدل*. خلف وكيل غير مدرج في `ReverseProxy`، يتشارك الجميع حصة عنوان واحدة. |
| `502` "…no server configured" | القيمة `Ldap:Server` فارغة والطلب لم يحدد أي دليل. |
| `502` تعذّر الوصول | مشكلة في الشبكة أو جدار الحماية، أو مضيف/منفذ خاطئ، أو فشل مصافحة TLS. |
| `400` بخصوص الدليل | يُسمّي `X-LDAP-Provider-Id` دليلاً غير معروف أو غير نشط. |
| يسجّل الدخول، ولكن بصلاحية `User` فقط | لا يطابق أي تعيين دور مجموعات الحساب. تحقق من أن قيمة DN في التعيين هي للمجموعة التي ينتمي إليها الحساب **مباشرةً** (لا يُتتبع التداخل)، ومن أن عضوية المجموعة مرئية: يعرض `GET /api/v1/users/{id}` الحقل `groups`. |

### أخطاء TLS

- **الشهادة غير موثوقة**: المرجع المصدق (CA) للدليل غير موجود في مخزن المضيف. اضبط
  `Ldap:TrustedCaCertificatePath` على ملف PEM الخاص بالمرجع المصدق.
- **عدم تطابق الاسم**: يجب أن يكون `Ldap:Server` اسمًا مذكورًا في الشهادة. الاتصال عبر عنوان IP بشهادة
  صادرة لـ `dc01.corp.example.com` سيفشل؛ استخدم الاسم.
- **فشل StartTLS**: الخادم لا يقدّمه على 389، أو أن شهادته تفشل في الفحوصات نفسها.
- لا يمكن تعطيل التحقق. لبيئة اختبار بدون TLS، استخدم `Security: None` مع دليل على
  المضيف نفسه فقط.

## تبدو القوائم غير صحيحة

### 1,000 إدخال بالضبط، `isComplete: false`

يُظهر السجل `Error enumerating LDAP … after 1000 entries. Size Limit Exceeded`. هناك سببان
محتملان:

- **الحد الخاص بالتطبيق نفسه.** تُرسل مكتبة LDAP حد حجم افتراضي قدره 1000 مع كل عملية بحث،
  ويطبّقه الخادم على القائمة المرقّمة بأكملها. الإصدارات التي تتضمن `PagedSearchConstraints` في
  `StandardLdapProvider` ترفع هذا الحد؛ أما الإصدارات الأقدم فتوقف كل قائمة عند 1000. قم بالتحديث.
- **حد الخادم لحساب الربط.** ارفعه (في OpenLDAP عبر `olcLimits … size.prtotal`، وفي AD عبر
  `MaxPageSize` / `MaxResultSetSize`) أو خفّض `UserSearchPageSize`.

### عدد إدخالات أقل من المتوقع، `isComplete: false`

أوقف الدليل البحث: حد زمني، أو حد للحجم، أو انقطاع الاتصال. يحتوي السجل
على خطأ LDAP.

### مجموعة مفقودة

لا تُدرج إدخالات `posixGroup` في القوائم (لكنها لا تزال تُستخدم للأدوار). تُدرج فقط إدخالات `group` و`groupOfNames`
و`groupOfUniqueNames` الواقعة تحت الـ base DN.

### تعرض مربعات لوحة المعلومات "API unavailable" للمجموعات أو الوحدات

مشكلة معروفة: تطلب لوحة المعلومات 1,000 إدخال في الصفحة لعدّها، بينما الحد الأقصى في API
هو 200، فيجيب برمز `400` (`Page size must be between 1 and 200` في السجل). صفحات المجموعات
والوحدات التنظيمية نفسها تعمل بشكل طبيعي.

## رفض التغييرات

| الاستجابة | السبب |
| --- | --- |
| `403` | تفتقر إلى الصلاحية، أو أن الهدف محمي: يمتلك صلاحيات أكثر منك، أو ينتمي إلى إحدى مجموعات Active Directory المحمية أو يحمل `adminCount`، أو مُدرج في `DirectoryProtection:ProtectedGroups`، أو هو حساب الربط نفسه. يوضح سطر السجل الخاص بالرفض السبب الدقيق. |
| `409` | موجود بالفعل؛ أو حذف وحدة لا تزال تحتوي على إدخالات؛ أو بريد إلكتروني مستخدم من قبل حساب آخر. |
| `502` "The directory rejected …" | رفض الدليل عملية الكتابة. الأسباب الشائعة: افتقار حساب الربط إلى الصلاحية (تفويض/ACL)؛ مخالفة المخطط (مثل إنشاء كمبيوتر على OpenLDAP، حيث يتطلب `person` وجود `sn`)؛ كلمة مرور ترفضها سياسة الدليل؛ منفذ Global Catalog، وهو للقراءة فقط. |
| `502` عند تغيير كلمة المرور مع AD | يقبل AD السمة `unicodePwd` فقط عبر اتصال مشفّر: استخدم `Ldaps`. |
| `404` بعد إعادة التسمية | تُشتق المعرّفات من DN؛ أعد سرد القائمة للحصول على المعرّف الجديد. |
| `501` | المجموعات على مزوّد `ActiveDirectory` في Windows؛ استخدم `StandardLdap`. |

## المهام المجمعة

- **الحالة `404`**: أُعيد تشغيل API؛ المهام الموضوعة في الطابور تعيش في الذاكرة وتُفقد عند إعادة التشغيل.
- **فشل الصفوف برسالة "not found for update"**: يجب أن يعثر حقل `email` في صف التحديث على الحساب.
- **فشل كل صف برسالة صلاحية**: تحتوي الدفعة على صفوف إنشاء وتفتقر إلى
  `users.create`، أو صفوف تحديث وتفتقر إلى `users.update`.

## دليل الاختبار المحلي (`deploy/dev`)

- **`permission denied … docker.sock`**: مستخدمك ليس في مجموعة `docker`. استخدم `sudo`، أو أضف
  المستخدم إلى المجموعة (`sudo usermod -aG docker $USER`، ثم سجّل الدخول مجددًا).
- **تغييرات البيانات لا تظهر**: تُحمَّل ملفات LDIF فقط عند أول تشغيل لدليل فارغ:
  `down -v`، ثم `up`.
- **حساب معطّل ينجح في الربط عبر `ldapsearch` لكنه لا يستطيع تسجيل الدخول**: هذا متوقع. لا يتصرف OpenLDAP
  بناءً على `userAccountControl`؛ بينما يقرؤها API ويرفض الحساب.
- المزيد في [دليل الاختبار المحلي](local-directory.md#where-it-differs-from-real-active-directory).

## الاختبارات

يفشل الاختبار `SigningIn_ToADirectoryWithNoServer_IsAGatewayFailure_NotAnUnexpectedError` عندما يضبط
ملف `Nelsar.Axia.Api/appsettings.json` المحلي لديك القيمة `Ldap:Server`: يتوقع الاختبار عدم وجود خادم افتراضي،
ويقرأ مضيف الاختبار ذلك الملف. لا تحتوي بيئة CI على هذا الملف. شغّل الاختبارات بعد إبعاد الملف جانبًا، أو تجاهل
ذلك الاختبار محليًا.
