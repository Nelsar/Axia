---
title: "مثبّت Windows"
parent: "العربية"
nav_order: 3.5
lang: ar
dir: rtl
description: >-
  تثبيت Nelsar.Axia على Windows من ملف MSI كخدمة بدون Docker: التثبيت غير التفاعلي، والترقيات، والنشر عبر Intune أو Configuration Manager أو Group Policy.
---

# مثبّت Windows

يعمل Nelsar.Axia كخدمة Windows انطلاقًا من حزمة MSI واحدة: واجهة API ووحدة التحكم التي يقدّمها، على منفذ واحد، دون الحاجة إلى تثبيت Docker أو nginx أو وقت تشغيل .NET مسبقًا. مخصّص لنظام Windows Server 2016 والإصدارات الأحدث، وكذلك Windows 10 و11.

يُثبَّت بالطريقة التي تتوقّعها كتالوجات البرامج — تثبيتًا صامتًا، مع تمرير إعداداته عبر سطر الأوامر، وقابلًا للترقية في مكانه — بحيث يمكن نشره يدويًا، أو عبر Group Policy، أو Configuration Manager، أو Intune، أو أي أداة تشغّل `msiexec`.

## التنزيل

يحمل كل [إصدار](https://github.com/Nelsar/Axia/releases) حزمتين، مبنيّتين من وسْم الإصدار:

| الملف | مخصّص لـ |
| --- | --- |
| `Nelsar.Axia-x.y.z-x64.msi` | معالجات Intel وAMD بمعمارية 64 بت |
| `Nelsar.Axia-x.y.z-arm64.msi` | معالجات ARM بمعمارية 64 بت |

الحزم غير موقّعة رقميًا بعد، لذا يُظهر SmartScreen تحذيرًا عند فتح أيٍّ منها من المتصفح، كما سترفضها أي سياسة لا تقبل إلا المثبّتات الموقّعة. ما تحمله كل حزمة بالفعل هو مصدر البناء (build provenance): إقرارٌ محفوظ لدى GitHub يفيد بأن هذا الملف قد بُني بواسطة سير عمل هذا المستودع انطلاقًا من وسْم الإصدار. باستخدام [GitHub CLI](https://cli.github.com/):

```powershell
gh attestation verify Nelsar.Axia-x.y.z-x64.msi --repo Nelsar/Axia
```

### عبر Chocolatey

يحتوي المجلد [`deploy/chocolatey`](https://github.com/Nelsar/Axia/tree/main/deploy/chocolatey) على حزمة [Chocolatey](https://chocolatey.org/)، باسم `nelsar-axia`، لمعالجات Intel وAMD بمعمارية 64 بت. تقوم الحزمة بتنزيل ملف MSI لإصدارها بمعمارية x64 من الإصدار، وترفضه ما لم تتطابق بصمة SHA-256 الخاصة به، وتثبّته بالطريقة [غير التفاعلية](#unattended). تمثّل معاملات الحزمة خصائص MSI:

| المعامل | الخاصية |
| --- | --- |
| `/Port:` | `PORT` |
| `/LdapServer:` | `LDAP_SERVER` |
| `/LdapBaseDn:` | `LDAP_BASEDN` |
| `/LdapUsername:` | `LDAP_USERNAME` |
| `/AdminGroup:` | `ADMIN_GROUP` |
| `/DatabaseProvider:` | `DATABASE_PROVIDER` |
| `/StartService` | `START_SERVICE=1` |

وإلى أن تُنشر في مستودع مجتمع Chocolatey، يمكنك بناؤها من نسخة محلية للمستودع، في نافذة PowerShell بصلاحيات المسؤول:

```powershell
cd deploy\chocolatey
choco pack
choco install nelsar-axia --source . -y --params "'/LdapServer:dc01.corp.example.com /LdapBaseDn:DC=corp,DC=example,DC=com /StartService'"
```

وكما هو الحال مع MSI، لا تُمرّر كلمة مرور الربط كمعامل: [أكمِل الإعداد](#finishing-the-configuration) بعد ذلك. يثبّت الأمر `choco upgrade` ملف MSI الأحدث فوق الأقدم، ويزيله الأمر `choco uninstall nelsar-axia` بالطريقة نفسها التي تتم بها [إزالة التثبيت](#uninstalling).

## أماكن الملفات والبيانات

| أين | ماذا | عند الترقية | عند إزالة التثبيت |
| --- | --- | --- | --- |
| `%ProgramFiles%\Nelsar.Axia\` | واجهة API، ووقت تشغيل .NET المرفق معها، ووحدة التحكم في `wwwroot\` | يُستبدل | يُزال |
| `%ProgramData%\Nelsar.Axia\appsettings.json` | جميع الإعدادات، بما في ذلك مفاتيح التوقيع والتشفير | يُحتفظ به | **يُحتفظ به** |
| `%ProgramData%\Nelsar.Axia\nelsar-axia.db` | قاعدة بيانات SQLite، عند استخدام SQLite | يُحتفظ به | **يُحتفظ به** |
| `%ProgramData%\Nelsar.Axia\logs\` | سجلات JSON المتجددة | يُحتفظ بها | **يُحتفظ بها** |
| الخدمة `NelsarAxia` ("Nelsar.Axia") | تبدأ تلقائيًا، وتعيد التشغيل عند الفشل | تُستبدل | تُزال |

تعمل الخدمة بحسابها الافتراضي الخاص `NT SERVICE\NelsarAxia`، وليس بصفته `LocalSystem`. ولا يمكنها الكتابة إلا في `%ProgramData%\Nelsar.Axia\` دون غيره. هذا المجلد مغلق أمام الجميع باستثناء SYSTEM وAdministrators والخدمة: إذ يحتوي `appsettings.json` على المفاتيح التي توقّع كل جلسة وتفكّ تشفير كل كلمة مرور ربط مخزّنة.

تبدأ الخدمة بالمعامل `--SettingsFile "%ProgramData%\Nelsar.Axia\appsettings.json"`. ولا تزال متغيرات البيئة تتجاوز إعدادات الملف، كما هو موضح في [الإعدادات](configuration.md#how-configuration-is-read).

## التثبيت

### تفاعليًا

شغّل ملف MSI وأكّد مطالبة رفع الصلاحيات. لا يوجد معالج تثبيت: يقوم المثبّت بتثبيت الملفات، وإنشاء `appsettings.json` بمفاتيح جديدة، وترك الخدمة **متوقفة**، لعدم وجود دليل مُعدّ بعد. بعد ذلك، [أكمِل الإعداد](#finishing-the-configuration).

### غير تفاعلي

```powershell
msiexec /i Nelsar.Axia-x.y.z-x64.msi /qn /l*v axia-install.log `
  LDAP_SERVER=dc01.corp.example.com `
  LDAP_BASEDN="DC=corp,DC=example,DC=com" `
  LDAP_USERNAME=svc-axia@corp.example.com `
  ADMIN_GROUP="CN=Axia-Admins,OU=Groups,DC=corp,DC=example,DC=com"
```

| الخاصية | ما تكتبه | القيمة الافتراضية |
| --- | --- | --- |
| `PORT` | `Urls` = `http://+:PORT` | `8080` |
| `LDAP_SERVER` | `Ldap:Server` | — |
| `LDAP_BASEDN` | `Ldap:BaseDn` | — |
| `LDAP_USERNAME` | `Ldap:AdminUsername` | — |
| `ADMIN_GROUP` | `RoleMappings:GroupDns:Admin` | — |
| `DATABASE_PROVIDER` | `Database:Provider` (`Sqlite` أو `PostgreSql`) | `Sqlite` |
| `START_SERVICE` | `1` لبدء تشغيل الخدمة عند انتهاء التثبيت | لا تبدأ |

لا تُغيّر الخاصية غير المُمرّرة شيئًا، لذا فإن تشغيل الحزمة نفسها مجددًا، أو حزمة أحدث، دون تمرير خصائص يُبقي الإعدادات كما هي. أما الخاصية المُمرّرة فتستبدل الإعداد.

**لا يُمرَّر أي سر في سطر الأوامر.** يكتب msiexec سطر الأوامر الخاص به في سجله، ويكون السجل مقروءًا لعدد أكبر من الأشخاص مقارنة بملف الإعدادات. تُضاف كلمة مرور الربط، وسلسلة اتصال PostgreSQL، إلى `appsettings.json` لاحقًا — راجع القسم التالي.

رموز الخروج هي الرموز القياسية: `0` نجاح، `3010` نجاح مع الحاجة إلى إعادة التشغيل (غير متوقع)، `1603` فشل — ويبيّن سجل `/l*v` السبب.

### إكمال الإعداد

افتح `%ProgramData%\Nelsar.Axia\appsettings.json` في محرر نصوص مُشغَّل بصلاحيات المسؤول وأضف ما لم تغطّه الخصائص — وعلى الأقل كلمة مرور الربط:

```json
{
  "Ldap": {
    "Server": "dc01.corp.example.com",
    "BaseDn": "DC=corp,DC=example,DC=com",
    "AdminUsername": "svc-axia@corp.example.com",
    "AdminPassword": "…"
  }
}
```

يمكن وضع كل إعداد وارد في [مرجع الإعدادات](configuration.md) داخل هذا الملف. أما المفاتيح التي كتبها المثبّت — `Jwt:Key` و`Encryption:Key` ومسارات قاعدة البيانات والسجلات و`Urls` — فمن الأفضل تركها كما هي؛ راجع [ما لا يجب تغييره](#what-not-to-change). ثم ابدأ الخدمة:

```powershell
Start-Service NelsarAxia
```

ثم افتح `http://<server>:8080/`. وإذا لم تستجب، فسيوضح أحدث ملف في `%ProgramData%\Nelsar.Axia\logs\` السبب؛ ومعظم أسباب رفض بدء التشغيل مُدرجة في [الإعدادات ← ما يوقف بدء التشغيل](configuration.md#what-stops-startup).

لا يفتح المثبّت جدار حماية Windows (Windows Firewall). للوصول إلى وحدة التحكم من أجهزة أخرى:

```powershell
New-NetFirewallRule -DisplayName "Nelsar.Axia" -Direction Inbound -Protocol TCP -LocalPort 8080 -Action Allow
```

### HTTPS

تتواصل الخدمة عبر HTTP غير مشفّر. ضعها خلف وكيل عكسي يتولى إنهاء TLS — مثل IIS مع Application Request Routing أو nginx أو موازن أحمال — وحدّد اسم الوكيل في `ReverseProxy:KnownProxies`، كما توضح صفحة [النشر في بيئة الإنتاج](production.md). أو زوّد Kestrel بشهادته الخاصة عبر قسم `Kestrel:Endpoints` في ملف الإعدادات واضبط `Https:RedirectToHttps`.

## الترقية

ثبّت ملف MSI الأحدث فوق الأقدم بالطريقة نفسها. تتوقف الخدمة، وتُستبدل الملفات التنفيذية، ويُحدَّث `appsettings.json` — بحيث يُضاف أي إعداد ناقص ولا يتغيّر أي إعداد موجود مسبقًا — ثم تُشغَّل الخدمة مجددًا. وتُنفَّذ ترحيلات قاعدة البيانات عند بدء تشغيلها.

اقرأ [سجل التغييرات](https://github.com/Nelsar/Axia/blob/main/CHANGELOG.md) أولًا: فقبل الإصدار 1.0، قد يتطلب الإصدار الفرعي تغيير أحد الإعدادات، ويوضح سجل التغييرات أي إعدادٍ هو. كما يُرفض تثبيت إصدار أقدم فوق إصدار أحدث.

## إزالة التثبيت

من *التطبيقات* (*Apps*) / *البرامج والميزات* (*Programs and Features*)، أو:

```powershell
msiexec /x Nelsar.Axia-x.y.z-x64.msi /qn
```

تُزال الخدمة ومجلد `%ProgramFiles%\Nelsar.Axia\`. **أما مجلد `%ProgramData%\Nelsar.Axia\` فيبقى** — إذ لا ينبغي لإزالة التثبيت أن تمحو المفاتيح وقاعدة البيانات وسجل التدقيق الخاص بها. وتعيد إعادة التثبيت استخدامها مجددًا. ولإزالتها هي الأخرى، احذف المجلد يدويًا بعد التأكد.

## النشر عبر كتالوج برامج

| | |
| --- | --- |
| أمر التثبيت | `msiexec /i Nelsar.Axia-x.y.z-x64.msi /qn` و[الخصائص](#unattended) |
| أمر إزالة التثبيت | `msiexec /x {ProductCode} /qn` |
| الاكتشاف | رمز منتج MSI (`ProductCode`)، أو `UpgradeCode` `{79655DA3-9C1A-4CDE-B8EC-50CA96C5DEF3}` مع رقم الإصدار — يتغيّر رمز المنتج مع كل إصدار، بينما لا يتغيّر رمز الترقية أبدًا |
| سياق التثبيت | النظام (لكل جهاز)؛ يتطلب صلاحيات المسؤول |
| إعادة التشغيل | لا يلزم |

تُعيّن **Group Policy** حزمة MSI دون خصائص. فتُثبَّت الخدمة وهي متوقفة وبإعدادات فارغة؛ ضع `appsettings.json` في مكانه باستخدام عنصر ملف في Group Policy Preferences أو نص بدء تشغيل (startup script) وابدأ الخدمة، أو انشرها عبر أداة تمرّر الخصائص.

**Intune**: أضف ملف MSI بصفته *Line-of-business app*، مع وضع الخصائص في وسائط سطر الأوامر. يكتشف Intune التطبيق عبر رمز المنتج.

**Configuration Manager**: نوع نشر *Windows Installer (\*.msi file)*، مع أمر التثبيت المذكور أعلاه.

## ما لا يجب تغييره

- **`Encryption:Key`.** يفكّ تشفير كلمات مرور الربط لكل دليل أُضيف عبر وحدة التحكم. وإذا تغيّر أو فُقد، فسيلزم إدخال كل كلمة مرور مجددًا. انسخه احتياطيًا مع قاعدة البيانات.
- **`Jwt:Key`.** تغييره غير ضار — إذ يُسجَّل خروج الجميع — ولكن لا يوجد سبب لذلك.
- **حساب الخدمة.** مجلد الإعدادات مفتوح لحساب `NT SERVICE\NelsarAxia` عبر معرّفه الأمني (SID)؛ وأي خدمة تعمل بحساب آخر لن تتمكن من قراءة إعداداتها الخاصة.

## بناء حزمة MSI

راجع [التطوير ← مثبّت Windows](development.md#the-windows-installer).
