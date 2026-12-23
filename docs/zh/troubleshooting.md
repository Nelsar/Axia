---
title: 故障排除
parent: 中文
nav_order: 12
lang: zh
description: Nelsar.Axia 启动被拒、登录失败和列表异常及其原因。
---

# 故障排除

先定位症状，再查找原因。对于任何失败的请求，响应中的 `X-Correlation-ID` 可用于查找该请求产生的所有日志行：请参阅[运维 → 追踪单个请求](operations.md#following-one-request)。

## API 无法启动

日志的最后几行会指明相关的配置项。常见原因如下：

### 没有任何角色映射授予 Admin 角色

```
[ERR] Role mapping … names its group as 'Administrators' and grants Admin to nobody: mappings by name are ignored. …
[FTL] … No role mapping grants the Admin role by distinguished name, so nobody could administer this application. …
```

**原因。** 没有任何映射通过 DN 指定 Admin 组。可能是未设置 `RoleMappings:GroupDns:Admin`，或者数据库中保留了旧版本通过 CN（`Administrators`）命名组的映射，而此类映射会被忽略。

**解决方法。** 设置 Admin 组的真实 DN 并重启：

```bash
RoleMappings__GroupDns__Admin="CN=Axia-Admins,OU=Groups,DC=corp,DC=example,DC=com"
```

下次启动时，系统会一次性将您列出的角色按名称进行的全局映射转换为这些 DN。

**确保 DN 正确。** API 仅检查格式，不检查该组是否真实存在。错误的 DN 仍会被保存到数据库中，API 会正常启动，但将没有任何人能够管理它。要查找某个组的 DN：

```bash
# Active Directory (PowerShell)
Get-ADGroup Axia-Admins | Select-Object DistinguishedName
# 任意 LDAP
ldapsearch -H ldaps://dc01.corp.example.com -D 'svc-axia@corp.example.com' -W \
  -b 'DC=corp,DC=example,DC=com' '(cn=Axia-Admins)' dn
```

**保存了错误的 DN？** 请由持有 `roles.manage` 权限的人员修复，或直接在数据库中修改：

```bash
sqlite3 nelsar-axia.db "SELECT Id, GroupName, RoleName FROM RoleMappings;"
sqlite3 nelsar-axia.db "UPDATE RoleMappings SET GroupName='cn=axia-admins,ou=groups,dc=example,dc=org' WHERE RoleName='Admin';"
```

在开发环境中，您也可以直接删除数据库文件，让 API 重新创建。

**关于占位符的说明。** 像 `"<DN of the admins group>"` 这样的占位符是安全的：它不是有效的 DN，因此 API 会在写入任何内容之前拒绝启动。而一个虚构但格式正确的 DN 并不安全。

### `RoleMappings:GroupDns:X is '…', which is not a distinguished name`

该值必须是完整的 DN（`CN=…,OU=…,DC=…`），而不能是组名。

### `Jwt:Key …` / `Encryption:Key …`

缺失、仍为占位符（`CHANGE_ME…`）、长度过短，或（对于 `Encryption:Key`）不是 16、24 或 32 字节的 base64 编码。生成命令：

```bash
openssl rand -base64 48   # Jwt:Key
openssl rand -base64 32   # Encryption:Key
```

### `Ldap:Security is Ldaps … and Ldap:Port is 389`

这是 LDAPS 成为默认选项之前的旧配置。请三选一：使用端口 636（LDAPS）、在端口 389 上使用 `Security: StartTls`，或使用 `Security: None`（明文 LDAP，密码在网络中可见）。

### Linux/macOS 上的 `ActiveDirectory` 提供程序

`ProviderType=ActiveDirectory` 需要 Windows 环境。请改用 `StandardLdap`，它同样适用于 AD。

### `appsettings.Development.json` 似乎被忽略

仅当 `ASPNETCORE_ENVIRONMENT=Development` 时才会读取该文件。`http` 启动配置文件会设置此环境变量；而 `https` 配置文件则以 **Production** 环境运行。不指定配置文件运行 `dotnet run` 时，默认使用第一个配置文件（`http`）。

### 端口已被占用

已有另一个 API 实例正在运行（`ss -ltnp | grep 5063`），或者控制台使用的 8080/5500 端口已被占用。

## 登录失败

| 响应 | 可能原因 |
| --- | --- |
| `401` | 密码错误，或没有与该登录名匹配的账号。两者刻意返回相同响应。请使用搜索过滤器通过 `ldapsearch` 检查该登录名。 |
| 所有账号均返回 `401` 或 `502` | 请检查绑定账号（`Ldap:AdminUsername`/`AdminPassword`）：在用户自身执行绑定之前，系统会先用该账号查询登录名。日志中记录了目录返回的错误。 |
| `429` "Too many requests" | 触发了 `auth-login` 限制（每个地址每分钟 5 次），或 `auth-login-account` 限制（15 分钟内该账号在任意位置连续 5 次登录失败）。请等待 `Retry-After` 指定时间，或在 *Rate limiting*（速率限制）下调高限制。如果位于未在 `ReverseProxy` 中列出的代理之后，所有用户将共用同一个地址配额桶。 |
| `502` "…no server configured" | `Ldap:Server` 为空，且请求未指定目录。 |
| `502` 无法连接 | 网络、防火墙、主机/端口错误，或 TLS 握手失败。 |
| `400` 目录相关错误 | `X-LDAP-Provider-Id` 指定了未知或未启用的目录。 |
| 可以登录，但仅具有 `User` 角色 | 没有任何角色映射匹配该账号所属的组。请确认映射中的 DN 是该账号**直接**所在的组（不会追踪嵌套组），并确认组成员关系可见：`GET /api/v1/users/{id}` 会显示 `groups`。 |

### TLS 错误

- **证书不受信任**：目录的 CA 不在主机信任存储中。请将 `Ldap:TrustedCaCertificatePath` 设置为该 CA 的 PEM 文件路径。
- **名称不匹配**：`Ldap:Server` 必须是证书中包含的名称。通过 IP 连接到为 `dc01.corp.example.com` 签发的证书会导致失败；请改用名称。
- **StartTLS 失败**：服务器未在 389 端口上提供 StartTLS，或其证书未通过上述相同检查。
- 无法禁用证书验证。在无需 TLS 的实验环境中，仅可对同一主机上的目录使用 `Security: None`。

## 列表结果异常

### 恰好返回 1,000 条记录，`isComplete: false`

日志显示 `Error enumerating LDAP … after 1000 entries. Size Limit Exceeded`。可能有两个原因：

- **应用程序自身的限制。** LDAP 库会在每次搜索时发送默认的 1000 条大小限制，服务器会将该限制应用于整个分页列表。在 `StandardLdapProvider` 中包含 `PagedSearchConstraints` 的版本已解除此限制；更早的版本会在 1000 条处截断所有列表。请更新版本。
- **服务器对绑定账号的限制。** 提高服务器端限制（OpenLDAP 的 `olcLimits … size.prtotal`，AD 的 `MaxPageSize` / `MaxResultSetSize`），或调低 `UserSearchPageSize`。

### 返回记录少于预期，`isComplete: false`

目录服务器中止了搜索：可能触发了时间限制、大小限制或连接断开。日志中记录了具体的 LDAP 错误。

### 某个组未显示

列表不会显示 `posixGroup` 条目（但它们仍可用于角色映射）。仅会列出基准 DN 下的 `group`、`groupOfNames` 和 `groupOfUniqueNames`。

### 仪表板磁贴在组或组织单位处显示 "API unavailable"

这是一个已知问题：仪表板在统计数量时会请求每页 1,000 条记录，而 API 允许的最大值为 200，因此 API 返回 `400`（日志中记录为 `Page size must be between 1 and 200`）。“组”（Groups）和“组织单位”（Organizational units）页面本身可以正常工作。

## 更改操作被拒绝

| 响应 | 原因 |
| --- | --- |
| `403` | 您缺少相应权限，或目标对象受保护：其权限高于您、位于 Active Directory 的受保护组中或带有 `adminCount`、位于 `DirectoryProtection:ProtectedGroups` 中，或是绑定账号本身。拒绝操作的日志行会说明具体原因。 |
| `409` | 对象已存在；或尝试删除仍包含条目的组织单位；或邮箱已被其他账号使用。 |
| `502` "The directory rejected …" | 目录拒绝了写入操作。常见原因包括：绑定账号缺少权限（委派/ACL）；违反架构约束（例如在 OpenLDAP 中创建计算机对象时，`person` 要求必填 `sn`）；密码不符合目录策略；或连接到了只读的 Global Catalog 端口。 |
| 在 AD 中修改密码时返回 `502` | AD 仅允许通过加密连接修改 `unicodePwd`：请使用 `Ldaps`。 |
| 重命名后返回 `404` | ID 是根据 DN 派生的；请重新获取列表以获取新的 ID。 |
| `501` | Windows `ActiveDirectory` 提供程序不支持组操作；请改用 `StandardLdap`。 |

## 批量任务

- **状态为 `404`**：API 已重启；队列中的任务保存在内存中，重启后会丢失。
- **部分行失败并提示 "not found for update"**：更新行中的 `email` 必须能够查找到对应账号。
- **每一行都因权限提示失败**：批量数据中包含创建行而您缺少 `users.create` 权限，或包含更新行而您缺少 `users.update` 权限。

## 本地测试目录（`deploy/dev`）

- **`permission denied … docker.sock`**：您的用户不在 `docker` 组中。请使用 `sudo`，或将用户添加到该组（`sudo usermod -aG docker $USER`，然后重新登录）。
- **数据更改未生效**：LDIF 文件仅在空目录首次启动时加载：请先执行 `down -v`，再执行 `up`。
- **已禁用的账号可以通过 `ldapsearch` 绑定，但无法登录**：这是预期行为。OpenLDAP 不会对 `userAccountControl` 采取拦截动作；API 会读取该属性并拒绝该账号登录。
- 更多信息请参阅[本地测试目录](local-directory.md#where-it-differs-from-real-active-directory)。

## 测试

当本地 `Nelsar.Axia.Api/appsettings.json` 中设置了 `Ldap:Server` 时，`SigningIn_ToADirectoryWithNoServer_IsAGatewayFailure_NotAnUnexpectedError` 会失败：该测试预期没有配置默认服务器，但测试宿主会读取该文件，而 CI 环境中没有此文件。请在运行测试时临时移走该文件，或在本地忽略此测试。
