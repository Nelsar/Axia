---
title: 目录
parent: 中文
nav_order: 7
lang: zh
description: >-
  使用 Nelsar.Axia 管理 Active Directory 和 OpenLDAP：LDAPS 和 StartTLS、同时使用多个目录、故障转移以及读取和写入的内容。
---

# 目录

本页说明应用程序如何连接到 Active Directory 和 LDAP 服务器、如何同时与多个目录协作，以及它会读取和写入哪些内容。在将应用指向生产环境之前，了解最后一部分尤为重要。

## 支持的目录

| 目录 | 读取、搜索、登录 | 管理 | 说明 |
| --- | --- | --- | --- |
| **OpenLDAP** | 是 | 用户、组、组织单位、计算机（配合类 AD 架构） | |
| **Active Directory** | 是 | 用户、组、组织单位、计算机 | 账号和组分别创建为 AD 原生的 `user` 和安全 `group`。 |
| **Samba AD** | 是 | 同 Active Directory | 在 CI 中针对 Samba 4.22 进行测试。参见 [Samba AD](#samba-ad)。 |
| **Novell eDirectory** | 是 | 同 OpenLDAP | 测试较少。 |
| 其他 LDAP v3 服务器 | 可能支持 | 可能支持 | 任何支持 `person` 条目、简单绑定和 RFC 2696 分页的服务器。 |

## 提供程序类型

| | `StandardLdap` | `ActiveDirectory` |
| --- | --- | --- |
| 库 | Novell LDAP (RFC 4511) | `System.DirectoryServices` |
| 操作系统 | 任意 | **仅限 Windows**；在其他系统上将拒绝启动 |
| 目录 | AD、Samba AD、OpenLDAP、eDirectory | AD |
| 连接安全性 | LDAPS、StartTLS、None | LDAPS、None（不支持 StartTLS） |
| 组 | 完整支持 | `501 Not Implemented` |
| 推荐 | **是** | 否 |

除非另有说明，本页其余部分均针对 `StandardLdap`。

## 连接安全性

| `Security` | 端口 | 网络传输方式 |
| --- | --- | --- |
| `Ldaps`（默认） | 636 | 从第一个字节起即使用 TLS。 |
| `StartTls` | 389 | 明文连接通过 StartTLS 升级；若升级失败则直接失败，绝不回退。 |
| `None` | 389 | 明文 LDAP。**每次登录时的用户密码，以及每次连接时的绑定密码，都会以可读明文在网络中传输。** 每次都会记录为警告日志。 |

登录过程使用用户的密码执行简单绑定。这就是为什么在这里 TLS 比大多数 LDAP 客户端更为重要。

**证书始终会进行验证。** 服务器的证书必须链接到主机信任的 CA 或 `Ldap:TrustedCaCertificatePath` 中指定的 CA，并且证书中必须包含 API 所连接的主机名。没有任何设置可以跳过这两项检查中的任何一项。若要在不安装到系统全局的情况下信任内部 CA：

```jsonc
"Ldap": { "TrustedCaCertificatePath": "/etc/nelsar-axia/corp-ca.pem" }
```

该文件可以包含 CA 证书，对于自签名服务器也可以包含服务器自身的证书。同一份文件适用于所有 `StandardLdap` 目录，包括存储在数据库中的目录。

不检查证书吊销状态（CRL/OCSP）。参见 [SECURITY.md](https://github.com/Nelsar/Axia/blob/main/SECURITY.md#known-limitations)。

**Active Directory** 需要其域控制器上配有用于 LDAPS 的证书（AD CS，或 API 主机信任的任何 CA）。AD 仅允许通过加密连接修改密码（`unicodePwd`），因此对 AD 使用 `Security=None` 会导致设置密码失败。

**全局编录（Global Catalog）** 端口 3268 和 3269 可用于读取。由于全局编录是只读的，所有写入操作都会被拒绝并返回相应提示消息。

## 多个目录

单个实例可以同时服务多个目录：例如两个 AD 林、AD 加 OpenLDAP，或者一个测试目录与一个生产目录。

### 目录的来源

| 来源 | 管理方式 | 绑定密码 | 是否显示在登录选择器中 |
| --- | --- | --- | --- |
| `Ldap` 配置节 | 配置文件 | 配置文件 / 环境变量 | 作为 "default"（无 id） |
| 数据库行 | `/api/v1/providers`，控制台 → *LDAP 提供程序* | 使用 `Encryption:Key` 加密 | 当处于活动状态时显示 |
| `Ldap:Providers:{id}` 配置节 | 配置文件 | 配置文件 / 环境变量 | 否 |

数据库中的目录包含以下字段：名称、主机、端口、安全性、提供程序类型、故障转移主机、基础 DN、绑定账号与密码、用户搜索筛选器、页大小以及活动标志。非活动目录无法使用或选择。

全新的数据库中没有任何目录行：在添加目录之前，仅存在默认目录。（API 首次启动时还会在遗留的 `LdapConfigurations` 表中写入一行，指向 `localhost:389`。没有任何功能会读取它；它不是目录，也不会在任何地方显示。）

### 按请求选择目录

`X-LDAP-Provider-Id` 请求头通过数据库行的 GUID 或 `Ldap:Providers:{id}` 的键名来指定目录。

- **无请求头**：使用默认目录（`Ldap` 配置节）。
- **登录时**：该请求头选择用于验证凭据的目录。当存在多个可选目录时，控制台会显示一个选择器（它读取 `GET /api/v1/providers/selectable`，该接口允许匿名访问并受速率限制，仅返回 id 和名称）。
- **登录后**：令牌会绑定到其登录时所用的目录。指定其他目录的请求会被拒绝，绝不会由另一个目录来提供服务。省略该请求头则没有问题。

错误状态相互区分：

| 情况 | 状态码 |
| --- | --- |
| 未知或未启用的目录 id | `400` |
| 目录配置错误（例如端口与安全性设置冲突） | `502` |
| 目录的所有主机均不可达 | `502` |

### 故障转移

目录的*故障转移主机*（以逗号分隔）会在主主机之后按顺序尝试，每次进行 2 秒的 TCP 连接探测。首个响应的主机将被使用。该结果会缓存 30 秒；连接失败则会缓存 5 秒，以避免在每次请求时重复探测不可用的目录。

更改目录的主机、端口或故障转移主机**需要重新输入其绑定密码**。否则，已存储的密码可能会被发送到新地址所指向的目标。将安全性切换为 `None` 时同样需要重新输入：否则已存储的密码将在未加密的情况下通过网络传输。在 `Ldaps` 和 `StartTls` 之间切换，或启用加密时，则不需要重新输入。

在 LDAPS 出现之前创建的目录会由 `AddProviderSecurity` 迁移设置为 `None`，以保持其继续可用。控制台会将其标记为*未加密*。

## 应用程序读取的内容

### 账号

- 账号是指任何具有 `objectClass=person` 且**不是** `computer` 或 `contact` 的条目。所有用户查询、列表展示和写入操作都会排除计算机和联系人。
- 登录时会在基础 DN 下查找登录名，依次尝试：`Ldap:UserSearchFilter`（将 `{0}` 替换为转义后的登录名），然后是等于该登录名的 `mail`、`userPrincipalName`、`sAMAccountName` 和 `uid`；对于 `user@domain` 形式的登录名，还会尝试将 `@` 之前的部分作为 `sAMAccountName` 或 `uid` 进行匹配。最后一步适用于没有 `userPrincipalName` 属性、通过隐式 UPN 绑定的 AD 账号。找到的第一个账号条目即为随后用于密码绑定的目标。如果两个账号共用同一个登录名或邮箱地址，最先找到的条目会生效，因此请保持这些值的唯一性。
- 读取的属性：`cn`、`displayName`、`mail`、`uid`、`sAMAccountName`、`userPrincipalName`、`memberOf`、`objectClass`、`adminCount`、`objectSid`。
- `GET /api/v1/users/{id}/attributes` 会返回条目的所有属性，其中凭据类属性（密码、LAPS）仅列出属性名，不返回其值。

### 组成员资格

无论是用于角色判定还是界面展示，成员资格都会从双向读取，因此即使是没有 `memberof` overlay 的目录也能正常工作：

| 组对象类 | 成员属性 | 匹配依据 |
| --- | --- | --- |
| AD `group`、`groupOfNames` | `member` | 账号 DN |
| `groupOfUniqueNames` | `uniqueMember` | 账号 DN |
| `posixGroup` | `memberUid` | 账号登录名 |
| 任意 | 账号自身的 `memberOf` | 组 DN |

**不追踪嵌套组。** 请直接映射账号所属的组。

`memberUid` 记录的是登录名而非条目引用，因此在删除账号后它仍会保留在组中。如果某个 `posixGroup` 仍包含该登录名，则创建使用该登录名的账号会被拒绝并返回 `409`，否则新账号一经登录就会自动加入该组并获得其角色。请先从组中移除该登录名，或使用其他邮箱地址。

### 列表查询

全目录范围的列表查询（所有用户、组、组织单位、计算机）使用 RFC 2696 分页结果，页大小为 `UserSearchPageSize`（500）。它们会读取整个目录并对结果分页后返回给客户端。当目录在中途停止返回列表时，已读取的页面仍会返回，同时附带 `isComplete: false`，而不是将其当作完整集合展示。常见原因包括服务器端的大小或时间限制，或连接中断。

### 计算机

具有 `objectClass=computer`（AD）或 `objectClass=device`（RFC 4519，OpenLDAP 常用于打印机和设备）的条目。对于 `device` 条目，操作系统和启用状态会报告为空/`null`，不会进行猜测。

## 应用程序写入的内容

所有写入操作均使用绑定账号执行。可分辨名称（DN）和筛选器值均会进行转义。

### 密码

始终以目录自身进行哈希处理的方式设置密码，绝不作为明文属性写入。具体方式根据目录的根 DSE 自动检测：

| 目录声明的能力 | 方式 |
| --- | --- |
| AD 能力 | 替换 `unicodePwd`（需要加密连接） |
| Password Modify 扩展操作（RFC 3062） | Password Modify |
| 均不支持 | 拒绝：不写入密码 |

如果创建新账号后其密码被拒绝（例如不符合密码策略），这个创建到一半的账号会被再次删除。

### 新账号

`POST /api/v1/users`、批量创建行以及自助注册都会先写入账号，然后再设置其密码。写入哪种账号由目录的根 DSE 决定：Windows 或 Samba 的 Active Directory 会在 `supportedCapabilities` 中予以声明。

在 Active Directory 中：

```
dn: CN=<name>,<Ldap:BaseDn>
objectClass: top, person, organizationalPerson, user
cn, displayName: <name>
sn: <last word of name>
mail: <e-mail>
sAMAccountName: <local part of the e-mail>
```

AD 创建时默认处于禁用状态；设置密码后，`userAccountControl` 会变为 `512`（`NORMAL_ACCOUNT`：已启用，需要密码）。登录名必须是有效的 `sAMAccountName`——最多 20 个字符，且不能包含 `" / \ [ ] : ; | = , + * ? < >` 中的任何字符——否则在执行任何写入前就会被拒绝并返回 `400`。如果基础 DN 中已存在同名条目，则返回 `409`。

在其他目录中：

```
dn: uid=<local part of the e-mail>,<Ldap:BaseDn>
objectClass: top, person, organizationalPerson, inetOrgPerson
cn, displayName: <name>
sn: <last word of name>
mail: <e-mail>
uid: <local part>
```

- 新账号始终创建在**基础 DN** 下，而不是所选的 OU 中。之后请使用目录自带的工具将其移动到目标位置。
- 如果密码被拒绝，或账号无法启用，创建到一半的条目会被再次删除。

### 账号变更

| 变更 | 属性 |
| --- | --- |
| 姓名 | `displayName` |
| 电子邮箱 | 仅修改 `mail`。RDN 和 `uid` 保持不变，因此登录名不会改变。 |
| 密码 | 同上 |
| 删除 | 删除该条目 |

操作账号时始终通过 DN 定位，绝不会再次按登录名或邮箱地址进行搜索。

### 组

- 在 Active Directory 中创建组时，会写入 `objectClass: top, group`，包含 `cn`、`sAMAccountName`（与组名相同）、`groupType: -2147483646`（即全局安全组，与 AD 自带工具创建的组一致）以及成员列表。在其他目录中则写入 `objectClass: top, groupOfNames`，包含 `cn` 和成员列表。无论哪种情况，都至少需要一名成员，如果提供了 `description` 也会一并写入。
- 重命名 AD 组会修改其 `cn`，而不会修改其 `sAMAccountName`（Windows 2000 之前的名称）。
- 重命名、移动、修改描述和成员资格均适用于 AD `group` 以及 `groupOfNames` 和 `groupOfUniqueNames`。保存成员资格时会用提交的列表**整体替换**原有成员。

### 组织单位

写入 `objectClass: top, organizationalUnit`，包含 `ou` 和 `description`。重命名和移动属于 LDAP ModDN 操作。如果试图删除仍包含条目的组织单位，目录会拒绝该操作并报告为 `409`；不会执行递归删除。

### 计算机

创建时采用 AD 的结构：

```
objectClass: top, person, organizationalPerson, user, computer
cn: <name>
sAMAccountName: <name>$
userAccountControl: 4096           (WORKSTATION_TRUST_ACCOUNT)
description, dNSHostName           (when given)
```

这会*预置*一个机器在加入域时可以认领的账号，并不会将机器直接加入域。在 OpenLDAP 中，架构里必须存在 `computer` 类，且 OpenLDAP 的 `person` 要求填写 `sn`（此处不会写入该属性），因此**针对 OpenLDAP 创建计算机会失败**（`502`）。其余操作均可正常使用。

启用和禁用操作会翻转 `userAccountControl` 的 `0x2` 位，其他标志位保持不变。重命名会更新 `cn` 和 `sAMAccountName`。**删除计算机账号会吊销已加入机器的信任关系**，该机器必须重新加入域。

### 永不更改的内容

- 绑定账号本身（`Ldap:AdminUsername`），任何人都不能修改。
- 任何高权限对象——在 Active Directory 中包括通过 SID 查找到的受保护组、无论嵌套多少层的受保护组成员，或任何带有 `adminCount=1` 的对象；或 `DirectoryProtection:ProtectedGroups` 中的组及其成员——除非调用者拥有全部权限。

参见[访问控制](access-control.md#受保护的目标)。

## 准备目录

### Active Directory

1. 在域控制器上启用 LDAPS，并使用名称与 API 连接地址相匹配的证书。
2. 为绑定准备一个服务账号（参见[生产环境部署 → 绑定账号](production.md#绑定账号)），不要使用 Domain Admin。
3. 为各角色创建安全组（例如 `Axia-Admins`、`Axia-Editors`）。将人员直接放入这些组中；系统不会追踪嵌套组。
4. 将 `RoleMappings:GroupDns:Admin` 设置为管理员组的 DN。
5. `UserSearchFilter`：默认值即可正常工作。无论筛选器如何设置，API 本身都会将计算机和联系人排除在登录范围之外。
6. 将 `UserSearchPageSize` 设置为不大于 AD 的 `MaxPageSize`（1000）。

### Samba AD

对 API 而言，通过 `ProviderType: StandardLdap` 连接的 Samba 域控制器等同于 Active Directory：上述步骤以及本页中关于 AD 的所有说明均适用。不同之处如下：

1. **使用 LDAPS 或 StartTLS。** Samba 默认拒绝通过明文 LDAP 进行简单绑定（`ldap server require strong auth = yes`），因此 `Security: None` 会在绑定阶段失败；请保持该默认配置。
2. **证书。** Samba 首次启动时会在 `/var/lib/samba/private/tls/` 中生成一个自签名证书，且仅包含服务器自身名称。要么使用该名称连接并通过 `Ldap:TrustedCaCertificatePath` 信任其 `ca.pem`，要么——更好的做法是——为 Samba 配置由你的 CA 签发的证书，并在其中包含 API 可能使用的所有名称（在 `smb.conf` 中配置 `tls certfile`、`tls keyfile`、`tls cafile`）。
3. **委派**与 Windows AD 一样，通过 `samba-tool dsacl set` 或连接到 Samba DC 的 Windows ADUC 进行设置。绑定账号同样不应是 Domain Admin。
4. **没有 SDProp。** Samba 永远不会为域创建之后新增的管理员设置 `adminCount`（[Samba Bug 13954](https://bugzilla.samba.org/show_bug.cgi?id=13954)）。API 并不依赖该属性：受保护的组通过 SID 查找，其成员通过 AD 的成员资格链规则查找，这两者 Samba 均能正确响应。
5. **重置密码**不会立即使旧密码失效：Samba 会在 `old password allowed period` 分钟（默认为 60）内继续接受旧密码。
6. `ProviderType: ActiveDirectory`（Windows 的 `System.DirectoryServices`）未针对 Samba 进行过测试；请使用 `StandardLdap`。

[`deploy/dev/samba`](https://github.com/Nelsar/Axia/tree/main/deploy/dev/samba) 会构建一个带有演示账号的 Samba 域控制器；CI 会在每个拉取请求上针对它运行 `SambaAdTests`。参见[本地测试目录](local-directory.md#samba-ad)。

### OpenLDAP

1. 配置 TLS（`olcTLSCertificateFile` 等）以及 `Security: Ldaps` 或 `StartTls`。
2. 准备一个通过 ACL 对其所管理的子树拥有写入权限的绑定账号。生产环境中应避免以数据库的 root DN 进行绑定：它会绕过 ACL 和各种限制。
3. 启用 Password Modify 扩展操作（`slapd` 默认已启用），使密码由服务器进行哈希处理。
4. 角色组（`groupOfNames` 最简单）。
5. 在 `DirectoryProtection:ProtectedGroups` 中列出其成员负责管理目录的组，以及 Admin 组。
6. 如需支持计算机账号，需要包含 AD `computer` 类的架构。[`deploy/dev/ad-schema.ldif`](https://github.com/Nelsar/Axia/blob/main/deploy/dev/ad-schema.ldif) 即提供了一个示例。请注意上文提到的 `sn` 限制。
