---
title: "العمليات"
parent: "العربية"
nav_order: 11
lang: ar
dir: rtl
description: >-
  تشغيل Nelsar.Axia: التسجيل وشحن السجلات، وقاعدة البيانات والترحيلات، وذاكرات التخزين المؤقت، والنسخ الاحتياطية.
---

# العمليات

تشغيل نسخة من التطبيق: السجلات، وقاعدة البيانات، وذاكرات التخزين المؤقت، والنسخ الاحتياطية.

## التسجيل

سجلات مهيكلة عبر Serilog. يتم تفعيل المصارف (Sinks) وتعطيلها ضمن `Observability`
([المرجع](configuration.md#observability)).

| المصرف | الافتراضي | التنسيق |
| --- | --- | --- |
| Console (stdout) | مفعّل | JSON مضغوط؛ أسطر مقروءة مع `Console:Json=false` |
| File | مفعّل | JSON مضغوط، `logs/axia-YYYYMMDD.json`، 14 يومًا، 128 MB لكل ملف |
| Logstash (مدخل HTTP) | معطّل | دفعات JSON |
| Grafana Loki | معطّل | واجهة push API مع تسميات ثابتة |

### ما يتضمنه الحدث

يحمل كل حدث `Application`، واسم الجهاز، وأثناء الطلب معرّف `CorrelationId`. يُكتب حدث ملخص واحد
لكل طلب HTTP (الطريقة، والمسار، والحالة، والمدة). تسجّل حالات الاستخدام بدايتها ونتيجتها ومدتها،
وكذلك كل قرار تفويض.

### ما يُستبعد من السجل

- **الأسرار**: الخصائص التي تشبه أسماؤها سرًا (`password`، `secret`، `token`، `key`، …)
  يتم تنقيحها قبل وصولها إلى أي مصرف.
- **الحسابات**: يتم إخفاء أسماء الدخول والأسماء المميّزة (DNs) في السجل التشخيصي (`a***@example.org`). أما سجل التدقيق
  فيسجّل الجهات الفاعلة كاملةً؛ لأن ذلك هو الغرض منه.
- **SQL**: تُقيَّد عبارات EF Core عند مستوى Warning.

### تتبع طلب واحد

تحتوي كل استجابة على ترويسة `X-Correlation-ID`. ابحث عنها في السجلات:

```bash
grep '"CorrelationId":"8de46f75c14170e54aef7a3b7da50aae"' logs/axia-*.json | jq .
```

في Kibana: `CorrelationId:"8de46f75…"`. في Loki: `{app="nelsar-axia"} |= "8de46f75…"`.

يمكن للعميل إرسال معرّفه الخاص في `X-Correlation-ID` (نص قصير من حروف وأرقام) لربط سجلات API
بسجلاته الخاصة.

### شحن السجلات

```bash
# ELK: إما عبر متابعة Filebeat لمجلد logs/، أو مباشرةً إلى مدخل HTTP في Logstash
Observability__Logstash__Enabled=true
Observability__Logstash__Uri=http://logstash:8080
#   input { http { port => 8080 codec => json } }

# Grafana Loki
Observability__Loki__Enabled=true
Observability__Loki__Uri=http://loki:3100
Observability__Loki__Labels__app=nelsar-axia
Observability__Loki__Labels__env=prod
```

تخزّن وحدات الشحن السجلات مؤقتًا في الذاكرة وتسقط أقدم الأحداث بدلًا من إبطاء API عندما يكون
الهدف متوقفًا. أبقِ مصرف الملفات مفعّلًا كنسخة احتياطية.

### مستويات التسجيل

`Serilog:MinimumLevel` (راجع [الإعدادات](configuration.md#serilog)). لإلقاء نظرة أدق على حركة LDAP،
ارفع `Nelsar.Axia` إلى `Debug`:

```bash
Serilog__MinimumLevel__Override__Nelsar.Axia=Debug
```

## تحذيرات تستحق التنبيه

| الرسالة | المعنى |
| --- | --- |
| `Directory … is reached over plain LDAP because its security is set to None` | كلمات المرور تعبر الشبكة كنص واضح. |
| `Role mapping … names its group as '…' and grants … to nobody` | تعيين قديم بالاسم، تم تجاهله. |
| `Error enumerating LDAP users/computers/… after N entries` | تم قطع القائمة؛ وتُبلّغ على أنها غير مكتملة. عادةً بسبب حد الحجم أو الوقت في الخادم. |
| `Request named provider …, which is neither an active row nor a configured section` | يطلب العميل دليلًا غير موجود. |
| `No available LDAP endpoints found for …` | تعذّر الوصول إلى جميع مضيفي الدليل. |
| `… refused after …` (Warning) مع صلاحية | حاول شخص ما تنفيذ إجراء غير مسموح له به؛ راجع سجل التدقيق. |
| `Nelsar.Axia.Api terminated unexpectedly` (Fatal) | فشل بدء التشغيل؛ يوضح الاستثناء السبب. |

## قاعدة البيانات

PostgreSQL، أو SQLite، بحسب ما يحدده `Database:Provider`، عبر `ConnectionStrings:DefaultConnection`؛ راجع
[الإعدادات](configuration.md#database-and-connectionstrings). الجداول متطابقة في كليهما.

| الجدول | ما يحتويه |
| --- | --- |
| `Providers` | الأدلة المضافة عبر API، مع كلمات مرور الربط المشفرة |
| `RoleMappings` | المجموعة ← الدور |
| `RolePermissions` | الدور ← الصلاحية |
| `RateLimitSettings` | الحدود لكل سياسة |
| `AuditEvents` | سجل التدقيق (مفهرس حسب الوقت) |
| `UserLookups` | خريطة id ← address، لإمكانية إرجاع معرّف المستخدم إلى إدخاله |
| `__EFMigrationsHistory` | الترحيلات المطبقة. في SQLite، يُستخدم `__EFMigrationsLock` المجاور له كقفل أثناء تطبيقها؛ بينما يقفل PostgreSQL جدول السجل نفسه. |
| `LdapConfigurations`, `LdapAttributeMappings` | قديمة. يُكتب صف واحد عند أول تشغيل؛ ولا يقرأه شيء. |

عند كل بدء تشغيل يقوم API، بالترتيب، بما يلي:

1. التحقق من صحة إعدادات `Database` و`Jwt` و`Encryption` و`Ldap` و`RoleMappings`.
2. تطبيق الترحيلات المعلّقة — مجموعة قاعدة البيانات نفسها — تحت قفل الترحيل، حتى لا تقوم
   نسختان تبدآن في الوقت نفسه بتطبيقها معًا.
3. بذر البيانات الناقصة: تعيينات الأدوار من `RoleMappings:GroupDns` (فقط إذا كان الجدول فارغًا)،
   وسياسات حد المعدل الناقصة، وصلاحيات الأدوار الافتراضية (فقط إذا كان الجدول فارغًا)، وصف
   `LdapConfigurations` القديم غير المستخدم.
4. تحويل التعيينات العامة التي لا تزال مكتوبة بالاسم إلى الأسماء المميّزة (DNs) المضبوطة.
5. تسجيل كل تعيين متبقٍ مكتوب بالاسم.
6. رفض المتابعة بدون وجود تعيين Admin باستخدام DN.

لا تستبدل عملية البذر أبدًا ما غيّره المسؤول.

### النسخ الاحتياطي والاستعادة

احتفظ بنسخة احتياطية من `Encryption:Key` مع كل نسخة احتياطية: بدونه، تصبح كلمات مرور الربط المخزنة في النسخة الاحتياطية
غير قابلة للقراءة. بيانات الدليل نفسه ليست في قاعدة البيانات هذه؛ انسخ الدليل احتياطيًا بوسائله
الخاصة.

**PostgreSQL**: استخدم `pg_dump` أثناء عمل API، و`pg_restore` في قاعدة بيانات فارغة للاستعادة.

```bash
pg_dump --format=custom --file="/backups/nelsar-axia-$(date +%F).dump" "host=db.internal dbname=nelsar_axia user=nelsar_axia"
pg_restore --dbname="host=db.internal dbname=nelsar_axia user=nelsar_axia" --no-owner /backups/nelsar-axia-2026-10-20.dump
```

في البدء السريع: `docker compose exec postgres pg_dump -U nelsar_axia --format=custom nelsar_axia > nelsar-axia.dump`.

**SQLite**: قاعدة البيانات هي ملف واحد (بالإضافة إلى `-wal`/`-shm` أثناء عمل API). انسخها احتياطيًا
بشكل متسق باستخدام النسخ الاحتياطي الخاص بـ SQLite، أو أوقف API وانسخ الملف:

```bash
sqlite3 /data/nelsar-axia.db ".backup '/backups/nelsar-axia-$(date +%F).db'"
```

لاستعادة أي منهما، أوقف API، وأعد قاعدة البيانات، ثم شغّله. تتولى الترحيلات ترقية النسخ الاحتياطية الأقدم
إلى الإصدار الحالي.

### الانتقال إلى قاعدة بيانات أخرى

ينسخ الأمر `copy-database` كل جدول من قاعدة بيانات إلى أخرى، أيًا كان المحركان.
وهذه هي الطريقة التي ينتقل بها نشرٌ بدأ على SQLite — كما كانت كل النسخ قبل 0.3 — إلى PostgreSQL.

ينسخ الأمر إلى قاعدة البيانات التي تم ضبط API عليها، وتُقرأ بالطريقة التي يقرأها بها API، لذا فإن
الخطوات هي: اضبط قاعدة البيانات الجديدة، ثم انسخ، ثم ابدأ التشغيل.

1. أوقف API. انسخ قاعدة البيانات القديمة احتياطيًا.
2. أنشئ قاعدة بيانات PostgreSQL فارغة وحسابًا يملكها.
3. وجّه الإعدادات إليها — `Database__Provider=PostgreSql` و`ConnectionStrings__DefaultConnection`
   الخاصة بها — ولكن لا تشغّل API بعد: فعند أول تشغيل له يقوم ببذر
   قاعدة البيانات، والنسخ لا يتم إلا في قاعدة بيانات فارغة.
4. شغّل الصورة مع `copy-database`، مع تحديد قاعدة البيانات القديمة، وبنفس الإعدادات:

   ```bash
   docker run --rm --env-file axia.env -v /srv/nelsar-axia/data:/old:ro \
     ghcr.io/nelsar/axia-api:x.y.z copy-database --from-provider Sqlite --from "Data Source=/old/nelsar-axia.db"
   ```

   من الشيفرة المصدرية: `dotnet Nelsar.Axia.Api.dll copy-database --from-provider Sqlite --from "Data Source=…"`.

5. شغّل API. سيجد جداوله مرحّلة ومملوءة، ولن يبذر شيئًا.

ما يفعله، وما يرفضه:

- تُترك قاعدة البيانات القديمة كما هي. يُنسخ ملف SQLite، مع ملف `-wal` الخاص به إذا ترك الإيقاف
  واحدًا، إلى مجلد مؤقت، ويُقرأ من هناك ثم تُحذف النسخة، بحيث لا يُفتح الملف الأصلي أبدًا
  ويمكن وصله للقراءة فقط. أي مسار SQLite غير موجود يُعد خطأً بدلًا من إنشاء
  ملف فارغ جديد.
- يرفض قاعدة بيانات قديمة متأخرة عن مخطط هذا الإصدار. شغّل هذا الإصدار عليها مرة واحدة،
  باستخدام `Database:Provider` الخاص بها، مما يحدّثها، ثم انسخ.
- يرفض هدفًا يحتوي بالفعل على صفوف في أي جدول.
- ينسخ كل شيء في معاملة واحدة ويتحقق من عدد الصفوف في كل جدول مقابل قاعدة البيانات القديمة
  قبل الاعتماد، بحيث يترك الفشلُ الهدفَ فارغًا كما كان.
- تُنسخ كلمات مرور الربط كما هي مخزنة، مشفرة، لذا تحتاج قاعدة البيانات الجديدة إلى
  `Encryption:Key` نفسه.

الأمر نفسه ينقل قاعدة البيانات عائدًا إلى SQLite، أو بين خادمي PostgreSQL.

**البدء السريع**، من الإصدار 0.2 أو أقدم: توجد قاعدة بيانات SQLite الخاصة به في وحدة التخزين
`nelsar-axia_api-data`، التي لم يعد البدء السريع يصلها. لجلب سجل التدقيق الخاص بها معك، قبل أول
`docker compose up` للإصدار الجديد:

```bash
docker compose up -d --wait postgres
docker compose run --rm -v nelsar-axia_api-data:/old:ro api copy-database --from-provider Sqlite --from "Data Source=/old/nelsar-axia.db"
docker compose up -d
```

### الاحتفاظ بسجل التدقيق

لا يوجد تقليم تلقائي. ينمو الجدول بصف واحد لكل تسجيل دخول ولكل تغيير. لتقليصه،
على PostgreSQL:

```sql
DELETE FROM "AuditEvents" WHERE "Timestamp" < '2025-01-01';
```

على SQLite، حيث يكون الطابع الزمني نصًا بتوقيت UTC:

```bash
sqlite3 /data/nelsar-axia.db "DELETE FROM AuditEvents WHERE Timestamp < '2025-01-01'; VACUUM;"
```

صدّر البيانات أولًا إذا كان يجب عليك الاحتفاظ بالسجل التاريخي.

## ذاكرات التخزين المؤقت

كل ما يخزنه API مؤقتًا، ولكم من الوقت. أي تغيير يُجرى خارج API (مباشرةً في
قاعدة البيانات، أو في الدليل) يصبح مرئيًا بعد هذه المهلة على الأكثر.

| ما يُخزّن | مدة الصلاحية (TTL) |
| --- | --- |
| صلاحيات المستدعي (من عضوية المجموعات والتعيينات) | 30 ثانية |
| تحليل الدليل (أي مضيف من أي دليل يُستخدم) | 30 ثانية؛ الإخفاقات 5 ثوانٍ |
| إعدادات حد المعدل | 30 ثانية |
| عمليات البحث id → entry للمستخدم | 30 دقيقة منزلقة |

لا يوجد تخزين مؤقت لكائنات الدليل: القوائم وعمليات البحث تسأل الدليل دائمًا.

## السعة

- تقرأ القوائم على مستوى الدليل بالكامل (مقسّمة إلى صفحات بحجم `UserSearchPageSize`) وتقسّم
  النتيجة إلى صفحات للعميل. مع عشرات الآلاف من الإدخالات تستغرق القائمة عدة ثوانٍ؛ ويعيد كل طلب
  صفحة تنفيذ القراءة.
- تعمل المهام المجمعة واحدة تلو الأخرى في عامل خلفية، صفًا تلو الآخر.
- نسخة واحدة؛ يتم التوسع عموديًا.

## إعادة التشغيل

إعادة التشغيل آمنة: تبقى الرموز صالحة (فهي موقّعة، وليست مخزنة)، والإعدادات موجودة في قاعدة البيانات.
**المهام المجمعة المنتظِرة في الطابور تُفقد**: تجيب نقاط نهاية حالتها بـ `404` بعد ذلك. اترك المهام الجارية
تنتهي أولًا.
