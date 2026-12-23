---
title: 本地测试目录
parent: 中文
nav_order: 4
lang: zh
description: 一个按 Active Directory 域结构搭建的开发用 OpenLDAP，包含约 1,500 个账号、2,000 台计算机和 110 个组，供您在本机上试用 Nelsar.Axia。
---

# 本地测试目录

[`deploy/dev`](https://github.com/Nelsar/Axia/tree/main/deploy/dev) 是一个用于开发和手动测试的 OpenLDAP 实例。它包含足够的数据，使列表、分页和搜索的行为与真实域环境一致，并在应用所需之处按照 Active Directory 的结构来组织。

它**不是**快速入门中所用的目录。快速入门在 Docker 中运行所有组件，并通过 Docker 网络内的 LDAPS 访问其目录。而此目录会暴露在您的本机上，以便从 IDE 或通过 `dotnet run` 启动的 API 能够访问它。

## 启动、停止与重置

```bash
docker compose -f deploy/dev/docker-compose.ldap.yml up -d --wait     # 启动（首次启动会加载数据，约 40 秒）
docker compose -f deploy/dev/docker-compose.ldap.yml down             # 停止，保留数据
docker compose -f deploy/dev/docker-compose.ldap.yml down -v          # 停止并删除所有数据
```

在 Linux 上，如果当前用户不在 `docker` 组中，请在每条命令前加上 `sudo`。

数据仅在**空目录首次启动时**加载。若修改了任意 LDIF 文件并希望生效，请先执行 `down -v`，然后再重新启动。

| | |
| --- | --- |
| 地址 | `ldap://127.0.0.1:389`，明文 LDAP，无 TLS |
| Base DN | `dc=example,dc=org` |
| 目录管理员 | `cn=admin,dc=example,dc=org` / `adminpassword` |
| 配置管理员（`cn=config`） | `cn=admin,cn=config` / `config`（镜像默认值） |
| 所有账号的密码 | `Axia-Demo-1` |

此处有意关闭了 TLS。快速入门的证书将主机名签发为 `openldap`，Docker 外部的进程无法以该名称访问它，且 API 中的证书校验无法放宽。请为此目录将 API 配置为 `Ldap:Security=None`；参见[安装，方式 3](installation.md#方式-3从源码连接本地测试目录)。

同一个 Compose 文件还会启动一个用于存储 API 自身状态的 PostgreSQL，Development 示例配置已默认指向该实例：

| | |
| --- | --- |
| 地址 | `127.0.0.1:5432` |
| 数据库与用户名 | `nelsar_axia` / `nelsar_axia` |
| 密码 | `nelsar-axia-dev` |

如果您的 API 指向的是自己的目录，可以通过 `up -d --wait postgres` 单独启动该数据库。执行 `down -v` 时会将其数据与目录数据一并删除。

## 包含的数据

各文件按文件名顺序加载：

| 文件 | 加载名称 | 内容 |
| --- | --- | --- |
| [`ad-schema.ldif`](https://github.com/Nelsar/Axia/blob/main/deploy/dev/ad-schema.ldif) | `40-ad-schema` | AD 的 `user`、`computer` 和 `group` 类以及 API 使用的属性（`sAMAccountName`、`userPrincipalName`、`userAccountControl`、`dNSHostName`、`operatingSystem`、`operatingSystemVersion`、`groupType`、`managedBy`、`adminCount`、`lastLogonTimestamp` 等），保留 AD 自身的 OID。 |
| [`ad-memberof.ldif`](https://github.com/Nelsar/Axia/blob/main/deploy/dev/ad-memberof.ldif) | `45-ad-memberof` | 将 `memberOf` overlay 指向 `group`/`member`，模拟 AD 的维护方式。 |
| [`../quickstart/bootstrap.ldif`](https://github.com/Nelsar/Axia/blob/main/deploy/quickstart/bootstrap.ldif) | `50-demo` | 快速入门中的演示账号和角色组。 |
| [`test-data.ldif`](https://github.com/Nelsar/Axia/blob/main/deploy/dev/test-data.ldif) | `60-test` | 一个 UserDeleter 账号和组、更多组织单位，以及 API 会读取的各种组类型：`groupOfNames`、`groupOfUniqueNames`、`posixGroup` 和一个嵌套组。 |
| [`bulk-users.ldif`](https://github.com/Nelsar/Axia/blob/main/deploy/dev/bulk-users.ldif) | `70-bulk` | 位于 `ou=staff` 下的 300 个 OpenLDAP 风格（`inetOrgPerson`）账号，每个部门对应一个组。 |
| [`ad-data.ldif`](https://github.com/Nelsar/Axia/blob/main/deploy/dev/ad-data.ldif) | `80-ad-data` | 位于 `ou=Corp` 下的 AD 风格域。见下文。 |

全新启动后的总数：约 1,525 个账号、2,056 个计算机账号、20 台打印机、110 个组和 74 个组织单位。

### 带有角色登录的账号

| 登录名 | 角色 | 所属组 |
| --- | --- | --- |
| `admin.demo` | Admin | `cn=axia-admins,ou=groups,dc=example,dc=org`（受保护） |
| `creator.demo` | UserCreator | `cn=axia-creators,ou=groups,…`（`groupOfUniqueNames`） |
| `editor.demo` | UserEditor | `cn=axia-editors,ou=groups,…` |
| `deleter.demo` | UserDeleter | `cn=axia-deleters,ou=groups,…` |
| `user.demo` | User | 无 |

其他所有账号均以 `User` 角色登录。

### AD 风格的域（`ou=Corp`）

```
ou=Corp,dc=example,dc=org
├── ou=Users
│   └── ou=Almaty | Astana | Shymkent | Karaganda
│       └── ou=IT | Finance | Sales | HR | Marketing | Support | Logistics | Legal | Management
├── ou=Disabled Users          离职人员，userAccountControl 514
├── ou=Service Accounts        adm.*（adminCount=1）和 svc.* 账号
├── ou=Computers
│   ├── ou=Workstations
│   │   └── ou=Almaty | Astana | Shymkent | Karaganda     ALA-WS-00001, ALA-NB-00002, …
│   ├── ou=Servers
│   │   └── ou=Domain Controllers | File | Database | Web | Application | Remote Desktop
│   └── ou=Printers            device 条目（RFC 4519），非 AD 计算机
└── ou=Groups
    ├── ou=Security            DL-VPN-Users, DL-Share-*-RW/RO, GG-Workstations-*, GG-Servers, …
    ├── ou=Distribution        All Staff, Managers, Sales Team, …（带 mail 属性）
    ├── ou=Departments         GG-<dept>-<office>, GG-<dept>（嵌套）, GG-Office-*
    ├── cn=Domain Admins       adminCount=1
    ├── cn=Enterprise Admins   adminCount=1
    ├── cn=Server Operators    adminCount=1
    ├── cn=Domain Users        所有已启用的账号
    └── cn=Domain Computers    所有计算机账号
```

**账号**以 `cn` 作为显示名称（与 AD 一致），包含 `sAMAccountName`（`first.last`，最多 20 个字符）、`userPrincipalName` 和 `mail`（`first.last@example.org`）、`title`、`department`、`company`、`employeeID`、`l`、`telephoneNumber`、`mobile`、`manager` 以及 `lastLogonTimestamp`。约 4% 的账号处于禁用状态（`userAccountControl` 514）并位于 `ou=Disabled Users`。

**计算机**包含带尾随 `$` 的 `sAMAccountName`、`dNSHostName`、`operatingSystem` 和 `operatingSystemVersion`（Windows 10/11、Windows Server 2019/2022、Ubuntu、RHEL、macOS）、`userAccountControl`（工作站为 4096，域控制器为 8192，禁用时 +2，约 6% 处于禁用状态）、`managedBy`（所有者）、`location` 和 `lastLogonTimestamp`。

**组**是带有 `sAMAccountName` 和 `groupType`（全局、本地域或通用；安全组或通讯组）的 AD `group` 对象，其中部分带有 `managedBy` 或 `mail`。其中包含嵌套组（`GG-<dept>` 包含各个办公地点的组；`All Staff` 包含各部门组）以及一个空组 `DL-Empty-Legacy`。

只要 `Ldap:UserSearchFilter` 包含这些属性（默认过滤器已包含），上述任意账号都可以通过 `sAMAccountName`、`userPrincipalName` 或 `mail` 登录。

### 与真实 Active Directory 的差异

此目录的目的是测试应用程序，而非完整模拟 AD。以下方面的行为有所不同：

- **目录本身不强制执行 `userAccountControl`。** OpenLDAP 会存储该标志位但不会据此拦截操作，因此被禁用的账号仍能完成绑定。应用程序会自行读取该标志位，所以该账号仍会被拒绝（`401`）并失去已有会话；而在 Active Directory 中，绑定阶段就会被直接拒绝。
- **计算机条目带有 `sn`。** OpenLDAP 的 `person` 类要求该属性，而 AD 不需要。因此，**针对此目录通过 API 创建计算机会失败**（`502`，“The directory rejected the creation of the entry”）：API 写入的是 AD 的属性集，其中不包含 `sn`。计算机的列表查看、编辑、启用、禁用、移动和删除均可正常工作。
- **`memberOf` 仅跟踪 `group`/`member`。** 该 overlay 只能跟踪一种对象类，因此 `groupOfUniqueNames` 组（`axia-creators`、`it-staff`）不会生成 `memberOf`。由于 API 也会直接从组本身读取成员关系，角色判定不受影响。
- **密码属性为 `userPassword`**，通过 LDAP Password Modify 扩展操作设置。AD 使用的是 `unicodePwd`。
- **没有 `objectGUID` / `objectSid`**，没有 `whenCreated`，也没有全局编录（Global Catalog）。
- **大小限制不生效**：API 使用数据库的 root DN 进行绑定，OpenLDAP 会豁免其结果集大小限制。

## 重新生成数据

两个生成器均使用固定种子，因此除非另有指定，每次都会生成相同的文件。

```bash
python3 deploy/dev/generate-ad-data.py                                  # 1,200 个用户，2,000 台计算机
python3 deploy/dev/generate-ad-data.py --users 5000 --computers 10000   # 更大规模的数据集
python3 deploy/dev/generate-bulk-users.py --count 500                   # ou=staff 下的账号
```

然后执行 `down -v` 和 `up` 以加载新数据。如果希望将生成的文件直接添加到运行中的目录：

```bash
ldapadd -x -H ldap://127.0.0.1 -D cn=admin,dc=example,dc=org -w adminpassword -c -f deploy/dev/ad-data.ldif
```

Compose 的健康检查会等待 `cn=Domain Computers,ou=Groups,ou=Corp,dc=example,dc=org`（生成器写入的最后一个条目），因此 `--wait` 会在所有数据加载完成后才返回。

## 常用查询

```bash
# 所有已禁用的用户和计算机（AD 的按位与规则在 OpenLDAP 中同样适用）
ldapsearch -x -LLL -H ldap://127.0.0.1 -D cn=admin,dc=example,dc=org -w adminpassword \
  -b ou=Corp,dc=example,dc=org -E pr=500/noprompt '(userAccountControl:1.2.840.113556.1.4.803:=2)' dn

# 单个账号所属的组
ldapsearch -x -LLL -H ldap://127.0.0.1 -D cn=admin,dc=example,dc=org -w adminpassword \
  -b dc=example,dc=org '(sAMAccountName=alexei.rakhimov)' memberOf

# 统计计算机数量（采用分页查询，避免被服务器的大小限制截断）
ldapsearch -x -LLL -H ldap://127.0.0.1 -D cn=admin,dc=example,dc=org -w adminpassword \
  -b dc=example,dc=org -E pr=500/noprompt '(objectClass=computer)' dn | grep -c '^dn:'
```

## Samba AD

对于只有真实 Active Directory 才会体现的特性——以 AD `user` 类创建的账号、安全组、`unicodePwd`、密码策略以及按 SID 查找的受保护组——同一个 Compose 文件中还包含一个 Samba 域控制器，它配置在 profile 下，仅在显式请求时才会启动：

```bash
docker compose -f deploy/dev/docker-compose.ldap.yml --profile samba up -d samba
docker compose -f deploy/dev/docker-compose.ldap.yml cp samba:/export/ca.crt samba-ca.crt
```

首次启动会初始化域，大约需要一分钟（执行 `docker compose … logs -f samba` 看到 `Provisioned AXIA.TEST.` 即表示完成）。

| | |
| --- | --- |
| 地址 | `ldaps://127.0.0.1:1636`，使用上述复制出来的 CA 为 `127.0.0.1` 和 `localhost` 签发的证书 |
| 域与 Base DN | `AXIA.TEST`，`DC=axia,DC=test` |
| 管理员 | `Administrator@axia.test` / `Axia-Admin-1` |
| 账号 | `admin.demo`、`creator.demo`、`editor.demo`、`user.demo` 分别位于 `axia-admins`、`axia-creators`、`axia-editors`；`it.admin` 位于 Domain Admins 且不带 `adminCount`（Samba 对初始化之后创建的每位管理员都是如此）；`disabled.demo` 处于禁用状态。所有账号密码均为 `Axia-Demo-1`。 |

要将 API 指向该目录，请在 `appsettings.Development.json` 中配置：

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

此处使用的绑定账号是域的 Administrator，真实部署中绝不应这样做；参见[生产环境部署 → 绑定账号](production.md#绑定账号)。
