---
title: Жергілікті тестілік каталог
parent: Қазақша
nav_order: 4
lang: kk
description: >-
  Nelsar.Axia жүйесін өз машинаңызда сынап көруге арналған, шамамен 1 500 тіркелгісі, 2 000
  компьютері және 110 тобы бар Active Directory домені үлгісіндегі әзірлеуге арналған OpenLDAP.
---

# Жергілікті тестілік каталог

[`deploy/dev`](https://github.com/Nelsar/Axia/tree/main/deploy/dev) — әзірлеуге және қолмен
тестілеуге арналған OpenLDAP каталогы. Онда тізімдер, беттеу (paging) және іздеу нақты домендегідей
жұмыс істеуі үшін жеткілікті деректер бар, ал қосымша үшін маңызды бөліктерінде ол Active
Directory құрылымына ұқсас етіп жасалған.

Бұл жылдам іске қосудағы каталог **емес**. Жылдам іске қосу барлығын Docker ішінде орындайды
және өз каталогына Docker желісінің ішінде LDAPS арқылы қосылады. Ал бұл каталог IDE-ден немесе
`dotnet run` арқылы іске қосылған API оған қол жеткізе алуы үшін тікелей сіздің машинаңызда
жарияланады.

## Іске қосу, тоқтату, қалпына келтіру

```bash
docker compose -f deploy/dev/docker-compose.ldap.yml up -d --wait     # іске қосу (алғашқы іске қосуда деректер жүктеледі, ~40 с)
docker compose -f deploy/dev/docker-compose.ldap.yml down             # тоқтату, деректерді сақтау
docker compose -f deploy/dev/docker-compose.ldap.yml down -v          # тоқтату және бәрін жою
```

Linux жүйесінде `docker` тобына кірмеген болсаңыз, әр команданың алдына `sudo` қосыңыз.

Деректер тек **бос каталог алғаш рет іске қосылғанда** ғана жүктеледі. LDIF файлдарының кез
келгеніне енгізілген өзгерістерді қолдану үшін `down -v` орындап, қайта іске қосыңыз.

| | |
| --- | --- |
| Мекенжайы | `ldap://127.0.0.1:389`, шифрланбаған LDAP, TLS жоқ |
| Базалық DN | `dc=example,dc=org` |
| Каталог әкімшісі | `cn=admin,dc=example,dc=org` / `adminpassword` |
| Конфигурация әкімшісі (`cn=config`) | `cn=admin,cn=config` / `config` (бейненің әдепкі мәні) |
| Барлық тіркелгілердің құпиясөзі | `Axia-Demo-1` |

TLS әдейі өшірілген. Жылдам іске қосу сертификатында хост атауы `openldap` деп көрсетілген, ал
Docker сыртындағы процесс оған бұл атаумен жүгіне алмайды және API ішінде сертификатты тексеруді
жұмсарту мүмкін емес. Бұл каталог үшін API-ді `Ldap:Security=None` параметрімен баптаңыз;
[Орнату, 3-тәсіл](installation.md#3-тәсіл-бастапқы-кодтан-жергілікті-тестілік-каталогпен)
бөлімін қараңыз.

Дәл сол файл API-дің өз күйін сақтауға арналған PostgreSQL данасын да іске қосады, оған
Development үлгі конфигурациясы бастапқыдан бағытталған:

| | |
| --- | --- |
| Мекенжайы | `127.0.0.1:5432` |
| Дерекқор, пайдаланушы | `nelsar_axia` / `nelsar_axia` |
| Құпиясөзі | `nelsar-axia-dev` |

`up -d --wait postgres` командасы API-ді өз каталогыңызға бағыттаған жағдайда оны жеке іске
қосады. `down -v` каталогпен бірге оның деректерін де жояды.

## Оның ішінде не бар

Файлдар атауының реті бойынша жүктеледі:

| Файл | Жүктелу атауы | Мазмұны |
| --- | --- | --- |
| [`ad-schema.ldif`](https://github.com/Nelsar/Axia/blob/main/deploy/dev/ad-schema.ldif) | `40-ad-schema` | AD-тің `user`, `computer` және `group` кластары мен API қолданатын атрибуттар (`sAMAccountName`, `userPrincipalName`, `userAccountControl`, `dNSHostName`, `operatingSystem`, `operatingSystemVersion`, `groupType`, `managedBy`, `adminCount`, `lastLogonTimestamp`, …), AD-тің өз OID мәндерімен. |
| [`ad-memberof.ldif`](https://github.com/Nelsar/Axia/blob/main/deploy/dev/ad-memberof.ldif) | `45-ad-memberof` | `memberOf` оверлейін AD жүргізетіндей `group`/`member` жұбына бағыттайды. |
| [`../quickstart/bootstrap.ldif`](https://github.com/Nelsar/Axia/blob/main/deploy/quickstart/bootstrap.ldif) | `50-demo` | Жылдам іске қосудың демо-тіркелгілері мен рөлдік топтары. |
| [`test-data.ldif`](https://github.com/Nelsar/Axia/blob/main/deploy/dev/test-data.ldif) | `60-test` | UserDeleter тіркелгісі мен тобы, қосымша бөлімшелер және API оқитын топ түрлері: `groupOfNames`, `groupOfUniqueNames`, `posixGroup`, кірістірілген топ. |
| [`bulk-users.ldif`](https://github.com/Nelsar/Axia/blob/main/deploy/dev/bulk-users.ldif) | `70-bulk` | `ou=staff` ішіндегі 300 OpenLDAP үлгісіндегі (`inetOrgPerson`) тіркелгі, әр бөлімге бір топтан. |
| [`ad-data.ldif`](https://github.com/Nelsar/Axia/blob/main/deploy/dev/ad-data.ldif) | `80-ad-data` | `ou=Corp` астындағы AD үлгісіндегі домен. Төменді қараңыз. |

Жаңа іске қосылғаннан кейінгі жалпы саны: шамамен 1 525 тіркелгі, 2 056 компьютер тіркелгісі, 20
принтер, 110 топ және 74 ұйымдық бөлімше.

### Рөлмен кіретін тіркелгілер

| Логин | Рөл | Топ |
| --- | --- | --- |
| `admin.demo` | Admin | `cn=axia-admins,ou=groups,dc=example,dc=org` (қорғалған) |
| `creator.demo` | UserCreator | `cn=axia-creators,ou=groups,…` (`groupOfUniqueNames`) |
| `editor.demo` | UserEditor | `cn=axia-editors,ou=groups,…` |
| `deleter.demo` | UserDeleter | `cn=axia-deleters,ou=groups,…` |
| `user.demo` | User | жоқ |

Қалған барлық тіркелгілер `User` рөлімен кіреді.

### AD үлгісіндегі домен (`ou=Corp`)

```
ou=Corp,dc=example,dc=org
├── ou=Users
│   └── ou=Almaty | Astana | Shymkent | Karaganda
│       └── ou=IT | Finance | Sales | HR | Marketing | Support | Logistics | Legal | Management
├── ou=Disabled Users          жұмыстан шыққандар, userAccountControl 514
├── ou=Service Accounts        adm.* (adminCount=1) және svc.* тіркелгілері
├── ou=Computers
│   ├── ou=Workstations
│   │   └── ou=Almaty | Astana | Shymkent | Karaganda     ALA-WS-00001, ALA-NB-00002, …
│   ├── ou=Servers
│   │   └── ou=Domain Controllers | File | Database | Web | Application | Remote Desktop
│   └── ou=Printers            құрылғы жазбалары (RFC 4519), AD компьютерлері емес
└── ou=Groups
    ├── ou=Security            DL-VPN-Users, DL-Share-*-RW/RO, GG-Workstations-*, GG-Servers, …
    ├── ou=Distribution        All Staff, Managers, Sales Team, … (mail бар)
    ├── ou=Departments         GG-<dept>-<office>, GG-<dept> (кірістірілген), GG-Office-*
    ├── cn=Domain Admins       adminCount=1
    ├── cn=Enterprise Admins   adminCount=1
    ├── cn=Server Operators    adminCount=1
    ├── cn=Domain Users        барлық қосулы тіркелгі
    └── cn=Domain Computers    барлық компьютер тіркелгісі
```

**Тіркелгілерде** көрсетілетін атау ретінде `cn` (AD-тегідей), `sAMAccountName` (`first.last`, ең
көбі 20 таңба), `userPrincipalName` және `mail` (`first.last@example.org`), `title`,
`department`, `company`, `employeeID`, `l`, `telephoneNumber`, `mobile`, `manager` және
`lastLogonTimestamp` атрибуттары бар. Шамамен 4%-ы өшірілген (`userAccountControl` 514) және
`ou=Disabled Users` ішінде орналасқан.

**Компьютерлерде** соңында `$` таңбасы бар `sAMAccountName`, `dNSHostName`, `operatingSystem` және
`operatingSystemVersion` (Windows 10/11, Windows Server 2019/2022, Ubuntu, RHEL, macOS),
`userAccountControl` (4096 жұмыс станциясы, 8192 домен контроллері, өшірілген кезде +2, шамамен
6%-ы өшірілген), `managedBy` (иесі), `location` және `lastLogonTimestamp` бар.

**Топтар** — `sAMAccountName` және `groupType` (жаһандық, жергілікті домендік немесе әмбебап;
қауіпсіздік немесе тарату тобы) атрибуттары бар AD `group` нысандары, кейбірінде `managedBy`
немесе `mail` бар. Олардың ішінде кірістірілген топтар (`GG-<dept>` кеңсе топтарын қамтиды;
`All Staff` бөлім топтарын қамтиды) және бір бос топ — `DL-Empty-Legacy` бар.

Осы тіркелгілердің кез келгені `Ldap:UserSearchFilter` ішінде тиісті атрибуттар болса (әдепкі
сүзгіде олар бар), `sAMAccountName`, `userPrincipalName` немесе `mail` арқылы кіре алады.

### Нақты Active Directory-ден айырмашылықтары

Мақсат — AD-ті эмуляциялау емес, қосымшаны тексеру. Басқаша жұмыс істейтін тұстар:

- **`userAccountControl` каталог деңгейінде тексерілмейді.** OpenLDAP бұл жалаушаны сақтайды,
  бірақ оған сүйеніп әрекет етпейді, сондықтан өшірілген тіркелгі бәрібір bind жасай алады.
  Қосымша бұл жалаушаны өзі оқиды, сондықтан тіркелгіге бәрібір рұқсат берілмейді (`401`) және
  оның барлық сеанстары жойылады; ал Active Directory bind әрекетін одан бұрын тоқтатады.
- **Компьютерлерде `sn` атрибуты бар.** Оны OpenLDAP-тың `person` класы талап етеді, ал AD талап
  етпейді. Осы себепті **осы каталогта API арқылы компьютер жасау сәтсіз аяқталады** (`502`,
  "The directory rejected the creation of the entry"): API құрамында `sn` жоқ AD атрибуттар
  жиынтығын жазады. Компьютерлер тізімін көру, өңдеу, қосу, өшіру, жылжыту және жою қалыпты
  жұмыс істейді.
- **`memberOf` тек `group`/`member` жұбын ғана қадағалайды.** Оверлей тек бір класты бақылай
  алады. Сондықтан `groupOfUniqueNames` топтары (`axia-creators`, `it-staff`) үшін `memberOf`
  болмайды. API мүшелікті топтардың өзінен де оқитындықтан, рөлдерге бұл әсер етпейді.
- **Құпиясөздер `userPassword` түрінде сақталады** және LDAP Password Modify операциясы арқылы
  орнатылады. AD `unicodePwd` қолданады.
- **`objectGUID` / `objectSid` жоқ**, `whenCreated` жоқ, Global Catalog жоқ.
- **Өлшем шектеулері қолданылмайды**: API дерекқордың root DN ретінде қосылады, ал OpenLDAP оны
  шектеулерден босатады.

## Деректерді қайта жасау

Екі генератор да бекітілген бастапқы мәнмен (seed) жұмыс істейді, сондықтан басқаша сұралмаса, әр
жолы бірдей файл жасайды.

```bash
python3 deploy/dev/generate-ad-data.py                                  # 1 200 пайдаланушы, 2 000 компьютер
python3 deploy/dev/generate-ad-data.py --users 5000 --computers 10000   # көбірек
python3 deploy/dev/generate-bulk-users.py --count 500                   # ou=staff тіркелгілері
```

Содан кейін жүктеу үшін `down -v` және `up` орындаңыз. Оның орнына жасалған файлды жұмыс істеп
тұрған каталогқа қосу үшін:

```bash
ldapadd -x -H ldap://127.0.0.1 -D cn=admin,dc=example,dc=org -w adminpassword -c -f deploy/dev/ad-data.ldif
```

Compose күйін тексеру (healthcheck) генератор жазатын соңғы жазба —
`cn=Domain Computers,ou=Groups,ou=Corp,dc=example,dc=org` пайда болғанша күтеді, сондықтан
`--wait` тек бәрі жүктеліп біткенде ғана басқаруды қайтарады.

## Пайдалы сұраулар

```bash
# өшірілген барлық нысандар: пайдаланушылар мен компьютерлер (AD-тің биттік ЖӘНЕ ережесі OpenLDAP-та да жұмыс істейді)
ldapsearch -x -LLL -H ldap://127.0.0.1 -D cn=admin,dc=example,dc=org -w adminpassword \
  -b ou=Corp,dc=example,dc=org -E pr=500/noprompt '(userAccountControl:1.2.840.113556.1.4.803:=2)' dn

# бір тіркелгінің топтары
ldapsearch -x -LLL -H ldap://127.0.0.1 -D cn=admin,dc=example,dc=org -w adminpassword \
  -b dc=example,dc=org '(sAMAccountName=alexei.rakhimov)' memberOf

# компьютерлерді санау (беттеп оқылады, сондықтан сервердің өлшем шегімен кесілмейді)
ldapsearch -x -LLL -H ldap://127.0.0.1 -D cn=admin,dc=example,dc=org -w adminpassword \
  -b dc=example,dc=org -E pr=500/noprompt '(objectClass=computer)' dn | grep -c '^dn:'
```

## Samba AD

Тек нақты Active Directory ғана көрсететін жайттар үшін — AD-тің `user` класы ретінде жасалған
тіркелгілер, қауіпсіздік топтары, `unicodePwd`, құпиясөз саясаты, SID бойынша табылатын қорғалған
топтар — дәл сол файлда арнайы профиль астындағы Samba домен контроллері бар, сондықтан ол тек
сұралған кезде ғана іске қосылады:

```bash
docker compose -f deploy/dev/docker-compose.ldap.yml --profile samba up -d samba
docker compose -f deploy/dev/docker-compose.ldap.yml cp samba:/export/ca.crt samba-ca.crt
```

Алғашқы іске қосу доменді дайындайды және шамамен бір минут алады
(`docker compose … logs -f samba` командасы `Provisioned AXIA.TEST.` жолын көрсетеді).

| | |
| --- | --- |
| Мекенжайы | `ldaps://127.0.0.1:1636`, жоғарыда көшіріп алынған CA берген `127.0.0.1` және `localhost` сертификатымен |
| Домен, базалық DN | `AXIA.TEST`, `DC=axia,DC=test` |
| Әкімші | `Administrator@axia.test` / `Axia-Admin-1` |
| Тіркелгілер | `axia-admins`, `axia-creators`, `axia-editors` топтарындағы `admin.demo`, `creator.demo`, `editor.demo`, `user.demo`; Samba орнатудан кейін жасалған әр әкімшіні қалдыратындай Domain Admins тобында `adminCount` атрибутынсыз тұрған `it.admin`; өшірілген `disabled.demo`. Барлық құпиясөз — `Axia-Demo-1`. |

API-ді оған бағыттау үшін `appsettings.Development.json` файлына қосыңыз:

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

Бұл жердегі байланыстыру тіркелгісі — домен әкімшісі, оны нақты өндірістік ортада ешқашан
қолдануға болмайды; [Өндірістік орналастыру → Байланыстыру тіркелгісі](production.md#байланыстыру-тіркелгісі)
бөлімін қараңыз.
