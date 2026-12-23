---
title: "دليل الاختبار المحلي"
parent: "العربية"
nav_order: 4
lang: ar
dir: rtl
description: >-
  دليل OpenLDAP تطويري على نمط نطاق Active Directory، يحتوي على ~1,500 حساب
  و~2,000 جهاز كمبيوتر و~110 مجموعات، لتجربة Nelsar.Axia على جهازك.
---

# دليل الاختبار المحلي

[`deploy/dev`](https://github.com/Nelsar/Axia/tree/main/deploy/dev) هو خادم OpenLDAP للتطوير والاختبار اليدوي. يحتوي على بيانات كافية لجعل قوائم العرض وترقيم الصفحات والبحث تتصرف بالطريقة نفسها التي تتصرف بها مع نطاق فعلي، كما أنه مصمّم على نمط Active Directory حيثما يهمّ ذلك التطبيق.

وهو **ليس** الدليل المستخدم في البدء السريع. فالبدء السريع يشغّل كل شيء داخل Docker ويصل إلى دليله عبر LDAPS داخل شبكة Docker. أما هذا الدليل فيُنشر على جهازك بحيث تتمكن واجهة API التي تُشغَّل من بيئة التطوير المتكاملة (IDE) أو عبر `dotnet run` من الوصول إليه.

## البدء والإيقاف وإعادة التعيين

```bash
docker compose -f deploy/dev/docker-compose.ldap.yml up -d --wait     # بدء التشغيل (التشغيل الأول يحمّل البيانات، ~40 ثانية)
docker compose -f deploy/dev/docker-compose.ldap.yml down             # إيقاف مع الاحتفاظ بالبيانات
docker compose -f deploy/dev/docker-compose.ldap.yml down -v          # إيقاف وحذف كل شيء
```

على نظام Linux، إذا لم تكن عضوًا في مجموعة `docker`، فاسبِق كل أمر بـ `sudo`.

تُحمَّل البيانات فقط عند **التشغيل الأول لدليل فارغ**. لتطبيق أي تعديل على أيٍّ من ملفات LDIF، نفّذ `down -v` ثم ابدأ التشغيل مجددًا.

| | |
| --- | --- |
| العنوان | `ldap://127.0.0.1:389`، اتصال LDAP عادي، بدون TLS |
| Base DN | `dc=example,dc=org` |
| مسؤول الدليل | `cn=admin,dc=example,dc=org` / `adminpassword` |
| مسؤول الإعدادات (`cn=config`) | `cn=admin,cn=config` / `config` (القيمة الافتراضية للصورة) |
| كلمة مرور كل حساب | `Axia-Demo-1` |

تم تعطيل TLS عمدًا. فشهادة البدء السريع تُسمّي المضيف `openldap`، وهو اسم لا تصل إليه العملية التي تعمل خارج Docker، ولا يمكن تخفيف التحقق من الشهادات في API. اضبط API بالإعداد `Ldap:Security=None` لهذا الدليل؛ راجع [التثبيت، المسار 3](installation.md#path-3-from-source-against-the-local-test-directory).

يشغّل الملف نفسه خادم PostgreSQL لحالة API الخاصة، وهو ما تشير إليه إعدادات مثال التطوير مسبقًا:

| | |
| --- | --- |
| العنوان | `127.0.0.1:5432` |
| قاعدة البيانات، المستخدم | `nelsar_axia` / `nelsar_axia` |
| كلمة المرور | `nelsar-axia-dev` |

يشغّل `up -d --wait postgres` هذا الخادم وحده، لاستخدامه مع API موجّهة إلى دليل خاص بك. ويحذف `down -v` بياناته إلى جانب بيانات الدليل.

## ما يحتويه الدليل

تُحمَّل الملفات بترتيب الأسماء:

| الملف | يُحمَّل باسم | المحتويات |
| --- | --- | --- |
| [`ad-schema.ldif`](https://github.com/Nelsar/Axia/blob/main/deploy/dev/ad-schema.ldif) | `40-ad-schema` | فئات `user` و`computer` و`group` الخاصة بـ AD والسمات التي تستخدمها API (`sAMAccountName` و`userPrincipalName` و`userAccountControl` و`dNSHostName` و`operatingSystem` و`operatingSystemVersion` و`groupType` و`managedBy` و`adminCount` و`lastLogonTimestamp`، …)، مع معرّفات OID الخاصة بـ AD نفسها. |
| [`ad-memberof.ldif`](https://github.com/Nelsar/Axia/blob/main/deploy/dev/ad-memberof.ldif) | `45-ad-memberof` | يوجّه تراكب `memberOf` إلى `group`/`member`، بالطريقة نفسها التي يديرها AD. |
| [`../quickstart/bootstrap.ldif`](https://github.com/Nelsar/Axia/blob/main/deploy/quickstart/bootstrap.ldif) | `50-demo` | حسابات البدء السريع التجريبية ومجموعات الأدوار. |
| [`test-data.ldif`](https://github.com/Nelsar/Axia/blob/main/deploy/dev/test-data.ldif) | `60-test` | حساب ومجموعة UserDeleter، والمزيد من الوحدات، وأشكال المجموعات التي تقرؤها API: `groupOfNames` و`groupOfUniqueNames` و`posixGroup` ومجموعة متداخلة. |
| [`bulk-users.ldif`](https://github.com/Nelsar/Axia/blob/main/deploy/dev/bulk-users.ldif) | `70-bulk` | 300 حساب بنمط OpenLDAP (`inetOrgPerson`) في `ou=staff`، مع مجموعة لكل قسم. |
| [`ad-data.ldif`](https://github.com/Nelsar/Axia/blob/main/deploy/dev/ad-data.ldif) | `80-ad-data` | نطاق على نمط AD تحت `ou=Corp`. انظر أدناه. |

الإجماليات بعد بدء تشغيل جديد: نحو 1,525 حسابًا، و2,056 حساب جهاز كمبيوتر، و20 طابعة، و110 مجموعات، و74 وحدة تنظيمية.

### الحسابات التي تسجّل الدخول بدور

| اسم الدخول | الدور | المجموعة |
| --- | --- | --- |
| `admin.demo` | Admin | `cn=axia-admins,ou=groups,dc=example,dc=org` (محمية) |
| `creator.demo` | UserCreator | `cn=axia-creators,ou=groups,…` (`groupOfUniqueNames`) |
| `editor.demo` | UserEditor | `cn=axia-editors,ou=groups,…` |
| `deleter.demo` | UserDeleter | `cn=axia-deleters,ou=groups,…` |
| `user.demo` | User | لا يوجد |

كل حساب آخر يسجّل الدخول بصلاحية `User`.

### النطاق على نمط AD (`ou=Corp`)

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

تحمل **الحسابات** السمة `cn` بوصفها اسم العرض (كما يفعل AD)، و`sAMAccountName` (`first.last`، بحد أقصى 20 حرفًا)، و`userPrincipalName` و`mail` (`first.last@example.org`)، و`title`، و`department`، و`company`، و`employeeID`، و`l`، و`telephoneNumber`، و`mobile`، و`manager`، و`lastLogonTimestamp`. نحو 4% منها معطّلة (`userAccountControl` 514) وتقع ضمن `ou=Disabled Users`.

تحمل **أجهزة الكمبيوتر** السمة `sAMAccountName` متبوعة بعلامة `$` في نهايتها، و`dNSHostName`، و`operatingSystem` و`operatingSystemVersion` (Windows 10/11 وWindows Server 2019/2022 وUbuntu وRHEL وmacOS)، و`userAccountControl` (4096 لمحطة العمل، و8192 لوحدة تحكم النطاق، و+2 عند التعطيل، ونحو 6% منها معطّلة)، و`managedBy` (المالك)، و`location`، و`lastLogonTimestamp`.

**المجموعات** هي كائنات `group` الخاصة بـ AD مع `sAMAccountName` و`groupType` (عالمية أو محلية للنطاق أو شاملة؛ أمان أو توزيع)، وبعضها يحتوي على `managedBy` أو `mail`. وتشمل مجموعات متداخلة (تحتوي `GG-<dept>` على مجموعات المكاتب؛ وتحتوي `All Staff` على مجموعات الأقسام) ومجموعة فارغة واحدة هي `DL-Empty-Legacy`.

يمكن لأيٍّ من هذه الحسابات تسجيل الدخول باستخدام `sAMAccountName` أو `userPrincipalName` أو `mail`، بشرط أن يتضمّن `Ldap:UserSearchFilter` تلك السمات (وهو ما يتضمّنه عامل التصفية الافتراضي).

### مواطن الاختلاف عن Active Directory الحقيقي

الهدف هو اختبار التطبيق عمليًا، وليس محاكاة AD بالكامل. الأمور التي تتصرف بشكل مختلف:

- **لا يفرض الدليل السمة `userAccountControl`.** يخزّن OpenLDAP هذا العلم لكنه لا يتصرف بناءً عليه، لذا يظل بإمكان الحساب المعطّل تنفيذ عملية bind. يتولى التطبيق قراءة العلم بنفسه، لذلك يُرفض الحساب (`401`) ويفقد أي جلسة يملكها؛ أما Active Directory فيرفض عملية bind قبل ذلك.
- **تحمل أجهزة الكمبيوتر السمة `sn`.** تتطلبها فئة `person` في OpenLDAP، بينما لا يتطلبها AD. وبسبب ذلك، **يفشل إنشاء جهاز كمبيوتر عبر API مع هذا الدليل** (`502`، `"The directory rejected the creation of the entry"`): تكتب API مجموعة سمات AD التي لا تحتوي على `sn`. أما العرض والتعديل والتمكين والتعطيل والنقل وحذف أجهزة الكمبيوتر فكلها تعمل.
- **يتتبّع `memberOf` العلاقة `group`/`member` فقط.** لا يمكن للتراكب تتبّع سوى فئة واحدة. ولذلك تغيب `memberOf` عن مجموعات `groupOfUniqueNames` (`axia-creators`، `it-staff`). تقرأ API العضوية من المجموعات نفسها أيضًا، لذا لا تتأثر الأدوار.
- **كلمات المرور هي `userPassword`**، وتُضبط عبر عملية LDAP Password Modify. بينما يستخدم AD السمة `unicodePwd`.
- **لا توجد `objectGUID` / `objectSid`**، ولا `whenCreated`، ولا Global Catalog.
- **لا تنطبق حدود الحجم**: تنفّذ API عملية bind بصفتها root DN لقاعدة البيانات، وهو ما يستثنيه OpenLDAP من الحدود.

## إعادة توليد البيانات

يستخدم كلا المولّدين بذرة ثابتة، لذا ينتجان الملف نفسه في كل مرة ما لم يُطلب خلاف ذلك.

```bash
python3 deploy/dev/generate-ad-data.py                                  # 1,200 مستخدم، 2,000 جهاز كمبيوتر
python3 deploy/dev/generate-ad-data.py --users 5000 --computers 10000   # حجم أكبر
python3 deploy/dev/generate-bulk-users.py --count 500                   # حسابات ou=staff
```

بعد ذلك نفّذ `down -v` ثم `up` لتحميل البيانات. ولإضافة ملف مُولَّد إلى دليل قيد التشغيل بدلًا من ذلك:

```bash
ldapadd -x -H ldap://127.0.0.1 -D cn=admin,dc=example,dc=org -w adminpassword -c -f deploy/dev/ad-data.ldif
```

ينتظر فحص الصحة الخاص بـ compose ظهور `cn=Domain Computers,ou=Groups,ou=Corp,dc=example,dc=org`، وهو آخر إدخال يكتبه المولّد، لذلك لا يعود `--wait` إلا بعد تحميل كل شيء.

## استعلامات مفيدة

```bash
# كل ما هو معطّل، من مستخدمين وأجهزة كمبيوتر (قاعدة bitwise-AND الخاصة بـ AD تعمل في OpenLDAP أيضًا)
ldapsearch -x -LLL -H ldap://127.0.0.1 -D cn=admin,dc=example,dc=org -w adminpassword \
  -b ou=Corp,dc=example,dc=org -E pr=500/noprompt '(userAccountControl:1.2.840.113556.1.4.803:=2)' dn

# مجموعات حساب واحد
ldapsearch -x -LLL -H ldap://127.0.0.1 -D cn=admin,dc=example,dc=org -w adminpassword \
  -b dc=example,dc=org '(sAMAccountName=alexei.rakhimov)' memberOf

# عدّ أجهزة الكمبيوتر (بترقيم الصفحات، حتى لا يُقتطع عند حد الحجم للخادم)
ldapsearch -x -LLL -H ldap://127.0.0.1 -D cn=admin,dc=example,dc=org -w adminpassword \
  -b dc=example,dc=org -E pr=500/noprompt '(objectClass=computer)' dn | grep -c '^dn:'
```

## Samba AD

لما لا يُظهره إلا Active Directory حقيقي — مثل الحسابات المنشأة كفئة `user` في AD، ومجموعات الأمان، و`unicodePwd`، وسياسة كلمات المرور، والمجموعات المحمية التي يُعثر عليها عبر SID — يحتوي الملف نفسه على وحدة تحكم نطاق Samba، خلف ملف تعريف (profile) بحيث لا تبدأ إلا عند طلبها:

```bash
docker compose -f deploy/dev/docker-compose.ldap.yml --profile samba up -d samba
docker compose -f deploy/dev/docker-compose.ldap.yml cp samba:/export/ca.crt samba-ca.crt
```

يقوم التشغيل الأول بتزويد النطاق ويستغرق نحو دقيقة
(يعرض الأمر `docker compose … logs -f samba` الرسالة `Provisioned AXIA.TEST.`).

| | |
| --- | --- |
| العنوان | `ldaps://127.0.0.1:1636`، مع شهادة لـ `127.0.0.1` و`localhost` من المرجع المصدّق (CA) المنسوخ أعلاه |
| النطاق، base DN | `AXIA.TEST`، `DC=axia,DC=test` |
| Administrator | `Administrator@axia.test` / `Axia-Admin-1` |
| الحسابات | `admin.demo` و`creator.demo` و`editor.demo` و`user.demo` في `axia-admins` و`axia-creators` و`axia-editors`؛ و`it.admin` في Domain Admins بدون `adminCount`، كما يترك Samba كل مسؤول يُنشأ بعد التزويد؛ و`disabled.demo` المعطّل. كلمة مرور كل حساب هي `Axia-Demo-1`. |

لتوجيه API إليه، في `appsettings.Development.json`:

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

حساب الربط هنا هو Administrator الخاص بالنطاق، وهو ما لا ينبغي لأي نشر فعلي استخدامه أبدًا؛ راجع [الإنتاج ← حساب الربط](production.md#the-bind-account).
