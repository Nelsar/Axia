---
title: Локальный тестовый каталог
parent: Русский
nav_order: 4
lang: ru
description: >-
  OpenLDAP для разработки, по структуре напоминающий домен Active Directory, с ~1500 учётных
  записей, ~2000 компьютеров и ~110 групп, для тестирования Nelsar.Axia на вашем компьютере.
---

# Локальный тестовый каталог

[`deploy/dev`](https://github.com/Nelsar/Axia/tree/main/deploy/dev) — это OpenLDAP для разработки
и ручного тестирования. В нём достаточно данных, чтобы списки, пагинация и поиск вели себя так же,
как при работе с реальным доменом, а его структура там, где это важно для приложения, воспроизводит
Active Directory.

Это **не** каталог из быстрого старта. Быстрый старт запускает всё в Docker и обращается к
своему каталогу по LDAPS внутри сети Docker. Этот же каталог опубликован на вашей машине, чтобы к
нему мог подключаться API, запущенный из IDE или через `dotnet run`.

## Запуск, остановка, сброс

```bash
docker compose -f deploy/dev/docker-compose.ldap.yml up -d --wait     # запуск (при первом запуске загружаются данные, ~40 с)
docker compose -f deploy/dev/docker-compose.ldap.yml down             # остановка с сохранением данных
docker compose -f deploy/dev/docker-compose.ldap.yml down -v          # остановка и удаление всех данных
```

В Linux без членства в группе `docker` добавляйте `sudo` перед каждой командой.

Данные загружаются только при **первом запуске пустого каталога**. Чтобы применить изменения в любом
из LDIF-файлов, выполните `down -v` и запустите его снова.

| | |
| --- | --- |
| Адрес | `ldap://127.0.0.1:389`, обычный LDAP без TLS |
| Базовый DN | `dc=example,dc=org` |
| Администратор каталога | `cn=admin,dc=example,dc=org` / `adminpassword` |
| Администратор конфигурации (`cn=config`) | `cn=admin,cn=config` / `config` (по умолчанию в образе) |
| Пароль всех учётных записей | `Axia-Demo-1` |

TLS отключён намеренно. В сертификате из быстрого старта указано имя хоста `openldap`, по которому
процесс вне Docker не может к нему обратиться, а проверку сертификатов в API ослабить нельзя.
Настройте API с параметром `Ldap:Security=None` для этого каталога; см.
[Установка, вариант 3](installation.md#path-3-from-source-against-the-local-test-directory).

Тот же файл запускает PostgreSQL для собственного состояния API, на который уже указывает
пример конфигурации Development:

| | |
| --- | --- |
| Адрес | `127.0.0.1:5432` |
| База данных, пользователь | `nelsar_axia` / `nelsar_axia` |
| Пароль | `nelsar-axia-dev` |

Команда `up -d --wait postgres` запускает его отдельно — для API, направленного на ваш собственный
каталог. `down -v` удаляет его данные вместе с данными каталога.

## Что внутри

Файлы загружаются в алфавитном порядке имён:

| Файл | Загружается как | Содержимое |
| --- | --- | --- |
| [`ad-schema.ldif`](https://github.com/Nelsar/Axia/blob/main/deploy/dev/ad-schema.ldif) | `40-ad-schema` | Классы `user`, `computer` и `group` из AD и атрибуты, используемые API (`sAMAccountName`, `userPrincipalName`, `userAccountControl`, `dNSHostName`, `operatingSystem`, `operatingSystemVersion`, `groupType`, `managedBy`, `adminCount`, `lastLogonTimestamp`, …), с собственными OID из AD. |
| [`ad-memberof.ldif`](https://github.com/Nelsar/Axia/blob/main/deploy/dev/ad-memberof.ldif) | `45-ad-memberof` | Направляет оверлей `memberOf` на `group`/`member`, как это поддерживается в AD. |
| [`../quickstart/bootstrap.ldif`](https://github.com/Nelsar/Axia/blob/main/deploy/quickstart/bootstrap.ldif) | `50-demo` | Демо-аккаунты и ролевые группы из быстрого старта. |
| [`test-data.ldif`](https://github.com/Nelsar/Axia/blob/main/deploy/dev/test-data.ldif) | `60-test` | Учётная запись и группа UserDeleter, дополнительные подразделения (OU) и типы групп, с которыми работает API: `groupOfNames`, `groupOfUniqueNames`, `posixGroup`, вложенная группа. |
| [`bulk-users.ldif`](https://github.com/Nelsar/Axia/blob/main/deploy/dev/bulk-users.ldif) | `70-bulk` | 300 учётных записей в стиле OpenLDAP (`inetOrgPerson`) в `ou=staff`, с группой для каждого отдела. |
| [`ad-data.ldif`](https://github.com/Nelsar/Axia/blob/main/deploy/dev/ad-data.ldif) | `80-ad-data` | Домен со структурой AD в `ou=Corp`. См. ниже. |

Итого после чистого запуска: около 1525 учётных записей, 2056 учётных записей компьютеров, 20
принтеров, 110 групп и 74 организационных подразделения.

### Учётные записи, входящие с ролью

| Логин | Роль | Группа |
| --- | --- | --- |
| `admin.demo` | Admin | `cn=axia-admins,ou=groups,dc=example,dc=org` (защищённая) |
| `creator.demo` | UserCreator | `cn=axia-creators,ou=groups,…` (`groupOfUniqueNames`) |
| `editor.demo` | UserEditor | `cn=axia-editors,ou=groups,…` |
| `deleter.demo` | UserDeleter | `cn=axia-deleters,ou=groups,…` |
| `user.demo` | User | нет |

Все остальные учётные записи входят с ролью `User`.

### Домен со структурой AD (`ou=Corp`)

```
ou=Corp,dc=example,dc=org
├── ou=Users
│   └── ou=Almaty | Astana | Shymkent | Karaganda
│       └── ou=IT | Finance | Sales | HR | Marketing | Support | Logistics | Legal | Management
├── ou=Disabled Users          уволенные, userAccountControl 514
├── ou=Service Accounts        учётные записи adm.* (adminCount=1) и svc.*
├── ou=Computers
│   ├── ou=Workstations
│   │   └── ou=Almaty | Astana | Shymkent | Karaganda     ALA-WS-00001, ALA-NB-00002, …
│   ├── ou=Servers
│   │   └── ou=Domain Controllers | File | Database | Web | Application | Remote Desktop
│   └── ou=Printers            записи устройств (RFC 4519), не компьютеры AD
└── ou=Groups
    ├── ou=Security            DL-VPN-Users, DL-Share-*-RW/RO, GG-Workstations-*, GG-Servers, …
    ├── ou=Distribution        All Staff, Managers, Sales Team, … (с mail)
    ├── ou=Departments         GG-<dept>-<office>, GG-<dept> (вложенные), GG-Office-*
    ├── cn=Domain Admins       adminCount=1
    ├── cn=Enterprise Admins   adminCount=1
    ├── cn=Server Operators    adminCount=1
    ├── cn=Domain Users        все включённые учётные записи
    └── cn=Domain Computers    все учётные записи компьютеров
```

**Учётные записи** содержат `cn` в качестве отображаемого имени (как в AD), `sAMAccountName` (`first.last`,
не более 20 символов), `userPrincipalName` и `mail` (`first.last@example.org`), `title`,
`department`, `company`, `employeeID`, `l`, `telephoneNumber`, `mobile`, `manager` и
`lastLogonTimestamp`. Около 4% отключены (`userAccountControl` 514) и находятся в
`ou=Disabled Users`.

**Компьютеры** содержат `sAMAccountName` с завершающим символом `$`, `dNSHostName`, `operatingSystem` и
`operatingSystemVersion` (Windows 10/11, Windows Server 2019/2022, Ubuntu, RHEL, macOS),
`userAccountControl` (4096 — рабочая станция, 8192 — контроллер домена, +2 при отключении, отключено около 6%),
`managedBy` (владелец), `location` и `lastLogonTimestamp`.

**Группы** представляют собой объекты AD `group` с атрибутами `sAMAccountName` и `groupType` (глобальная,
локальная для домена или универсальная; группа безопасности или рассылки), некоторые с `managedBy` или `mail`.
Среди них есть вложенные группы (`GG-<dept>` содержит офисные группы; `All Staff` содержит группы отделов)
и одна пустая группа `DL-Empty-Legacy`.

Любая из этих учётных записей может войти по `sAMAccountName`, `userPrincipalName` или `mail`, при условии
что `Ldap:UserSearchFilter` включает эти атрибуты (фильтр по умолчанию их включает).

### Отличия от настоящего Active Directory

Цель этого каталога — протестировать приложение в работе, а не эмулировать AD. Что работает иначе:

- **`userAccountControl` не контролируется самим каталогом.** OpenLDAP хранит этот флаг, но не
  реагирует на него, поэтому отключённая учётная запись всё равно проходит привязку (bind).
  Приложение считывает флаг самостоятельно, поэтому учётной записи всё равно отказывается в доступе (`401`),
  и она теряет текущую сессию; Active Directory отклоняет привязку ещё до этого.
- **Компьютеры содержат атрибут `sn`.** Класс `person` в OpenLDAP требует его наличия, а в AD — нет.
  Из-за этого **создание компьютера через API завершается ошибкой при работе с этим каталогом** (`502`,
  «The directory rejected the creation of the entry»): API записывает набор атрибутов AD, в котором нет `sn`.
  Просмотр списков, редактирование, включение, отключение, перемещение и удаление компьютеров работают.
- **`memberOf` отслеживает только `group`/`member`.** Оверлей может отслеживать только один класс.
  Поэтому `memberOf` отсутствует для групп `groupOfUniqueNames` (`axia-creators`, `it-staff`). API также
  читает членство из самих групп, так что на ролях это не сказывается.
- **Пароли хранятся в `userPassword`** и задаются через операцию LDAP Password Modify. AD использует
  `unicodePwd`.
- **Нет `objectGUID` / `objectSid`**, нет `whenCreated`, нет Global Catalog.
- **Ограничения на размер выборки не действуют**: API выполняет привязку под root DN базы данных,
  для которого OpenLDAP отменяет ограничения.

## Повторная генерация данных

Оба генератора используют фиксированный seed, поэтому каждый раз создают один и тот же файл, если не указать иное.

```bash
python3 deploy/dev/generate-ad-data.py                                  # 1200 пользователей, 2000 компьютеров
python3 deploy/dev/generate-ad-data.py --users 5000 --computers 10000   # больше записей
python3 deploy/dev/generate-bulk-users.py --count 500                   # учётные записи в ou=staff
```

Затем выполните `down -v` и `up`, чтобы загрузить данные. Чтобы вместо этого добавить сгенерированный
файл в уже запущенный каталог:

```bash
ldapadd -x -H ldap://127.0.0.1 -D cn=admin,dc=example,dc=org -w adminpassword -c -f deploy/dev/ad-data.ldif
```

Проверка состояния (healthcheck) в compose ожидает появления `cn=Domain Computers,ou=Groups,ou=Corp,dc=example,dc=org` —
последней записи, которую создаёт генератор, — поэтому `--wait` завершается только после загрузки всех данных.

## Полезные запросы

```bash
# все отключённые объекты: пользователи и компьютеры (побитовое И из AD работает и в OpenLDAP)
ldapsearch -x -LLL -H ldap://127.0.0.1 -D cn=admin,dc=example,dc=org -w adminpassword \
  -b ou=Corp,dc=example,dc=org -E pr=500/noprompt '(userAccountControl:1.2.840.113556.1.4.803:=2)' dn

# группы одной учётной записи
ldapsearch -x -LLL -H ldap://127.0.0.1 -D cn=admin,dc=example,dc=org -w adminpassword \
  -b dc=example,dc=org '(sAMAccountName=alexei.rakhimov)' memberOf

# подсчёт компьютеров (с пагинацией, чтобы результат не обрезался по лимиту сервера)
ldapsearch -x -LLL -H ldap://127.0.0.1 -D cn=admin,dc=example,dc=org -w adminpassword \
  -b dc=example,dc=org -E pr=500/noprompt '(objectClass=computer)' dn | grep -c '^dn:'
```

## Samba AD

Для того, что проявляет себя только в настоящем Active Directory — учётных записей, созданных как
`user` в AD, групп безопасности, `unicodePwd`, политики паролей, защищённых групп, определяемых по SID, —
в том же файле описан контроллер домена Samba под отдельным профилем, поэтому он запускается только по запросу:

```bash
docker compose -f deploy/dev/docker-compose.ldap.yml --profile samba up -d samba
docker compose -f deploy/dev/docker-compose.ldap.yml cp samba:/export/ca.crt samba-ca.crt
```

Первый запуск выполняет инициализацию (provisioning) домена и занимает около минуты
(`docker compose … logs -f samba` выведет `Provisioned AXIA.TEST.`).

| | |
| --- | --- |
| Адрес | `ldaps://127.0.0.1:1636`, с сертификатом для `127.0.0.1` и `localhost` от скопированного выше ЦС |
| Домен, базовый DN | `AXIA.TEST`, `DC=axia,DC=test` |
| Администратор | `Administrator@axia.test` / `Axia-Admin-1` |
| Учётные записи | `admin.demo`, `creator.demo`, `editor.demo`, `user.demo` в `axia-admins`, `axia-creators`, `axia-editors`; `it.admin` в Domain Admins без `adminCount` (Samba оставляет в таком виде каждого администратора, созданного после инициализации); `disabled.demo` — отключена. Пароль везде `Axia-Demo-1`. |

Чтобы направить API на этот контроллер, укажите в `appsettings.Development.json`:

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

В качестве учётной записи привязки там указан Administrator домена, чего никогда не следует делать в реальном
развёртывании; см. [Развёртывание в продакшене → Учётная запись привязки](production.md#the-bind-account).
