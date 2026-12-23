---
title: 配置参考
parent: 中文
nav_order: 6
lang: zh
description: Nelsar.Axia 的所有配置项、默认值以及 API 拒绝启动的条件。
---

# 配置参考

API 读取的所有配置项、它们的默认值，以及在何种情况下会拒绝启动。

## 如何读取配置

遵循标准 ASP.NET Core 配置顺序，后面的配置源会覆盖前面的配置源：

1. `Nelsar.Axia.Api/appsettings.json`
2. `Nelsar.Axia.Api/appsettings.{Environment}.json`，例如 `appsettings.Development.json`
3. 启动 API 时通过 `--SettingsFile <path>` 指定的文件
4. 环境变量
5. 命令行参数

上述两个 JSON 文件都不在代码仓库中；请从它们旁边的 `.example` 文件复制创建。这些文件支持 `//` 注释。

**`--SettingsFile`** 将配置保存在二进制文件所在目录之外，这正是安装版本所需要的：[Windows 安装程序](installation-windows.md)会使用 `--SettingsFile "%ProgramData%\Nelsar.Axia\appsettings.json"` 启动服务。如果指定了文件但文件不存在，则会停止启动。`Nelsar.Axia.Api init-settings <path> [Section:Key=value]…` 可以新建配置文件——生成新的 `Jwt:Key` 和 `Encryption:Key`、使用 SQLite、将数据库和日志放在配置文件旁、使用端口 8080——或更新现有配置文件：它会补充缺失的配置项、写入指定的设置，并保留其他所有内容（尤其是上述密钥）不变。它在重写文件时不会保留 `//` 注释。`copy-database` 命令也支持 `--SettingsFile`。

**环境变量**使用双下划线表示每一层嵌套，并使用索引表示数组元素：

```bash
Ldap__Server=dc01.corp.example.com
RoleMappings__GroupDns__Admin="CN=Axia-Admins,OU=Groups,DC=corp,DC=example,DC=com"
Cors__AllowedOrigins__0=https://axia.example.com
DirectoryProtection__ProtectedGroups__0="cn=axia-admins,ou=groups,dc=example,dc=org"
```

**环境名称**来自 `ASPNETCORE_ENVIRONMENT`（默认为 `Production`）。它决定了是否读取 `appsettings.Development.json`、是否提供 Swagger（仅限 Development）以及是否发送 HSTS（除 Development 外的所有环境）。

**容器镜像中绝不包含 `appsettings.json`。** `.dockerignore` 会将其以及数据库和日志排除在镜像之外，以免其中的机密信息随镜像传播。请通过环境变量或挂载文件来配置容器。

**启动时会检查配置。** 大多数错误会在 API 接受请求之前阻止其启动，并输出一条指出具体配置项和修复方法的日志。参见[阻止启动的原因](#阻止启动的原因)。

## 快速索引

| 章节 | 是否必填 | 用途 |
| --- | --- | --- |
| [`Jwt`](#jwt) | **是**（`Key`） | 令牌签名 |
| [`Encryption`](#encryption) | **是**（`Key`） | 加密存储的绑定密码 |
| [`Ldap`](#ldap) | 实际使用中**是** | 默认目录 |
| [`RoleMappings`](#rolemappings) | **是**（`GroupDns:Admin`） | 哪些组获得哪个角色 |
| [`DirectoryProtection`](#directoryprotection) | OpenLDAP 上需要 | 仅允许 Admin 修改的组 |
| [`Database`](#database-与-connectionstrings) | **是**（`Provider`） | 使用哪种数据库 |
| [`ConnectionStrings`](#database-与-connectionstrings) | 使用 PostgreSQL 时**是** | 数据库位置 |
| [`Auth`](#auth) | 否 | 自助注册 |
| [`Cors`](#cors) | 控制台不在 localhost 时需要 | 允许哪些网站调用 API |
| [`ReverseProxy`](#reverseproxy) | 位于代理后端时需要 | 信任哪些代理的 `X-Forwarded-*` 请求头 |
| [`Https`](#https) | 由 API 持有证书时需要 | HTTP → HTTPS 重定向 |
| [`Console`](#console) | 否 | 由 API 自身托管控制台 |
| [`Observability`](#observability) | 否 | 日志接收器与关联 ID |
| [`Serilog`](#serilog) | 否 | 日志级别 |

## `Jwt`

| 键 | 默认值 | 说明 |
| --- | --- | --- |
| `Jwt:Key` | 无，**必填** | Bearer 令牌的 HMAC-SHA256 签名密钥。至少 32 字节（UTF-8）。可使用 `openssl rand -base64 48` 生成。 |
| `Jwt:Issuer` | `Nelsar.Axia.Api` | 写入每个令牌并在验证时要求匹配。 |
| `Jwt:Audience` | `Nelsar.Axia.Api` | 同上，用于受众（audience）声明。 |
| `Jwt:ExpiresInMinutes` | `60` | 令牌有效期。令牌无法吊销，因此这是被盗令牌保持可用的最长时间。在目录中禁用账号会在 30 秒内更快地结束其会话（参见[访问控制](access-control.md#sessions-and-tokens)）。 |

启动时会被拒绝的情况：缺少密钥、密钥包含 `CHANGE_ME`（公开示例中的占位符）、密钥少于 32 字节、`Issuer` 或 `Audience` 为空、有效期少于一分钟。

更改密钥会使所有用户退出登录：现有令牌将不再有效。

## `Encryption`

| 键 | 默认值 | 说明 |
| --- | --- | --- |
| `Encryption:Key` | 无，**必填** | 16、24 或 32 字节 AES 密钥的 Base64 编码。用于通过 AES-GCM 加密存储在数据库中的目录绑定密码。可使用 `openssl rand -base64 32` 生成。 |

启动时会被拒绝的情况：缺失、仍为 `CHANGE_ME` 占位符、不是有效的 Base64，或长度不正确。

目前没有密钥轮换流程。更换密钥后，所有已存储的绑定密码都将无法读取；受影响的目录会报告该错误（而不会崩溃），直到重新输入每个密码为止。

## `Ldap`

默认目录，供所有未指定其他目录的请求使用。

| 键 | 默认值 | 说明 |
| --- | --- | --- |
| `Ldap:Server` | 空 | 主机名或地址。对于 LDAPS 和 StartTLS，必须与服务器证书中的名称匹配。留空表示没有默认目录（所有目录均来自数据库）；此时未指定目录的登录请求会返回 `502` "no server configured"。 |
| `Ldap:Security` | `Ldaps` | `Ldaps`（从第一个字节起使用 TLS）、`StartTls`（先建立明文连接再升级；升级失败时会中止而不会以未加密方式继续），或 `None`（纯文本 LDAP；所有密码均以可读形式在网络中传输；每次连接都会记录警告日志）。 |
| `Ldap:Port` | `Ldaps` 为 `636`；`StartTls`/`None` 为 `389` | 使用标准端口时留空即可。与安全模式冲突的端口会阻止启动（例如 LDAPS 使用 389，StartTLS/None 使用 636）。`3268`/`3269`（Global Catalog）可被接受但为**只读**：所有写入操作均会被拒绝。 |
| `Ldap:TrustedCaCertificatePath` | 空 | 除了操作系统信任库外，额外信任的 CA（或自签名服务器自身证书）的 PEM 或 DER 文件。适用于所有 `StandardLdap` 目录，包括存储在数据库中的目录。主机名仍会被校验；无法关闭证书验证。文件不可读会阻止启动。 |
| `Ldap:BaseDn` | 空 | 搜索的起始位置，也是**创建新账号的位置**（参见[目录](directories.md#what-the-application-writes)）。 |
| `Ldap:AdminUsername` | 空 | 绑定账号：一个 DN（`cn=admin,dc=example,dc=org`），或对于 AD 使用 UPN（`svc-axia@corp.example.com`）。所有操作都通过该账号执行。永远无法通过本应用修改此账号；该保护机制通过 DN 或其登录属性来识别它，因此请避免使用 `DOMAIN\name` 格式——AD 虽然接受该格式，但保护机制无法将其匹配。 |
| `Ldap:AdminPassword` | 空 | 该账号的密码。在生产环境中请勿将其写入文件：请使用 `Ldap__AdminPassword`。 |
| `Ldap:UserSearchFilter` | `(&(objectClass=person)(\|(uid={0})(sAMAccountName={0})(userPrincipalName={0})(mail={0})))` | 登录时首先尝试使用该过滤器查找输入的登录名。`{0}` 会被替换为转义后的登录名。默认值涵盖 OpenLDAP（`uid`）、AD（`sAMAccountName`、`userPrincipalName`）和电子邮箱。当未找到结果时，API 还会分别单独尝试 `mail`、`userPrincipalName`、`sAMAccountName` 和 `uid`（参见[目录](directories.md#accounts)），因此仅缩小此过滤器本身并不能阻止用户通过这些属性登录。 |
| `Ldap:ProviderType` | `StandardLdap` | `StandardLdap`（任意操作系统、任意 LDAP v3 目录）或 `ActiveDirectory`（仅限 Windows；在其他系统上启动时会被拒绝；不支持组管理）。 |
| `Ldap:UserSearchPageSize` | `500` | 全目录列表的分页大小（RFC 2696 分页结果）。请保持不大于服务器自身的限制（AD 的 `MaxPageSize` 默认为 1000）。 |
| `Ldap:ConnectTimeoutSeconds` | `10` | 等待目录接受连接的最长时间（包含 TLS 握手）。范围 1 到 300；超出范围会阻止启动。适用于所有目录，包括数据库中的目录；`Ldap:Providers:{id}` 节可以单独设置自己的值。 |
| `Ldap:OperationTimeoutSeconds` | `30` | 等待目录响应单次操作（绑定、搜索分页、写入）的最长时间，同时也是每次搜索传递给服务器的时间限制。范围 1 到 300。适用范围同上。未在规定时间内响应的目录会被报告为不可用（`502`）。 |

### `Ldap:Providers:{id}`

在配置中而非数据库中声明的额外目录，通过 `X-LDAP-Provider-Id: {id}` 请求头选择。每个目录接受与 `Ldap` 相同的键，外加：

| 键 | 说明 |
| --- | --- |
| `Ldap:Providers:{id}:Servers` | 以逗号分隔的主机列表，按顺序尝试（故障转移）。未设置时回退到 `Server`。 |

这些目录仅在有请求指定它时才会被检查；配置损坏时会在请求时报错，而不会在启动时检查。控制台的目录选择器仅列出存储在数据库中的目录。

## `RoleMappings`

| 键 | 默认值 | 说明 |
| --- | --- | --- |
| `RoleMappings:GroupDns:{Role}` | 无；**`Admin` 为必填** | 目录组的完整 DN，其成员将获得 `{Role}`。可用角色：`Admin`、`UserCreator`、`UserEditor`、`UserDeleter`。 |
| `RoleMappings:AllowMappingsByName` | `false` | 仅按 CN 命名组的旧版映射是否仍然生效。**请保持关闭**：此类映射会匹配目录中任何位置的所有同名组。 |

每次启动时：

- **全新数据库**：为 `GroupDns` 中的每一项创建一个全局映射。
- **现有数据库**：对于此处列出的角色，如果仍存在按名称编写的全局映射，则会将其**一次性**转换为此处给出的 DN 并保存。此后更改 `GroupDns` 不会移动已经是 DN 的映射；请在*角色映射*界面或通过 API 进行编辑。
- 每次启动时，仍按名称编写的每个映射都会记录一条错误日志。
- 如果没有任何映射按 DN 授予 Admin 角色（除非开启了 `AllowMappingsByName`），**将拒绝启动**。

启动时会被拒绝的情况：未知的角色名称，或不是格式正确 DN 的值。

API 只检查每个值是否为格式正确的 DN，而不检查该组是否存在。错误的 DN 可以正常启动，但不会向任何人授予该角色。

## `DirectoryProtection`

| 键 | 默认值 | 说明 |
| --- | --- | --- |
| `DirectoryProtection:ProtectedGroups` | `[]` | 受保护组的 DN 列表；只有持有**全部**权限的调用方才能修改这些组及其成员。 |

Active Directory（无论是 Windows 还是 Samba）不需要在此处配置：应用程序会通过 SID 识别其受保护的组——Domain Admins、Enterprise Admins、Administrators 等——并保护这些组及其成员（无论嵌套多少层）。OpenLDAP 不会对这些组做任何标记，因此请在此列出授予目录管理员权限的组，以及映射到 Admin 角色的组。

## `Database` 与 `ConnectionStrings`

API 用于存放不存储在目录中的数据：连接的目录信息、角色映射、角色权限、速率限制以及审计日志。

| 键 | 默认值 | 说明 |
| --- | --- | --- |
| `Database:Provider` | 无，**必填** | `PostgreSql` 或 `Sqlite`，不区分大小写。 |
| `ConnectionStrings:DefaultConnection` | 使用 `PostgreSql` 时**必填**；使用 `Sqlite` 时为 `Data Source=nelsar-axia.db` | 连接字符串，格式遵循对应提供程序驱动的要求。 |

**PostgreSQL** 是正式部署时推荐使用的数据库。任何受支持的 PostgreSQL 版本均可；快速入门和 CI 使用的是版本 17。数据库账号需要权限在首次启动以及后续升级包含迁移时在数据库中创建表：

```bash
Database__Provider=PostgreSql
ConnectionStrings__DefaultConnection="Host=db.internal;Database=nelsar_axia;Username=nelsar_axia;Password=…;SSL Mode=VerifyFull"
```

只要数据库服务器位于另一台主机上，就应使用 `SSL Mode=VerifyFull`。除非连接字符串明确指定（`GSS Encryption Mode=Prefer`），否则不启用 GSS 加密：API 镜像中未携带 Kerberos 库，否则驱动会在每次新建连接时尝试查找该库。

**SQLite** 将所有内容保存在单个文件中，不需要数据库服务器。单元测试在 SQLite 上运行，对于单个小型实例或在无数据库服务器的情况下从源码运行 API，它仍是一个可行选择。相对路径相对于工作目录：

```bash
Database__Provider=Sqlite
ConnectionStrings__DefaultConnection="Data Source=/data/nelsar-axia.db"
```

不存在默认数据库提供程序。0.3 之前的版本会在未指定的情况下默认使用 SQLite，因此为旧版本编写的配置文件可能只指定了 SQLite 文件而未指定提供程序。为了避免猜测，API 会停止启动并提示：设置为 `Sqlite` 以继续使用该文件，或先将其复制到 PostgreSQL——参见[迁移到其他数据库](operations.md#moving-to-another-database)。

数据库迁移会在启动时自动应用，每种数据库使用各自独立的一套迁移脚本。

## `Auth`

| 键 | 默认值 | 说明 |
| --- | --- | --- |
| `Auth:AllowSelfRegistration` | `false` | `POST /api/v1/auth/register` 是否为未认证的调用方创建目录账号。默认为关闭，且建议保持关闭：该端点前只有速率限制器防护。管理员应通过 `POST /api/v1/users` 创建账号。 |

## `Cors`

控制哪些网站可以从浏览器调用 API。

| 键 | 默认值 | 说明 |
| --- | --- | --- |
| `Cors:AllowedOrigins` | `[]` | 纯源地址：`https://host[:port]`，不能包含路径、末尾斜杠或通配符。**留空表示仅允许回环地址**（`localhost`、`127.0.0.1`，任意端口）。指定任何源都会替换回环默认值；如果两者都需要，请同时列出。 |
| `Cors:AllowAnyOrigin` | `false` | 允许所有网站。列表中出现 `*` 会被拒绝；此开关是唯一途径，以确保这是经过慎重决定的选择。 |

启动时会被拒绝的情况：包含路径、末尾斜杠、通配符或为空的条目。

CORS 决定哪些网页可以在浏览器中读取响应。它不是网络层控制，对非浏览器客户端不起任何作用。

当控制台与 API 同源托管时（例如快速入门中的 nginx），完全不会涉及 CORS。

## `ReverseProxy`

| 键 | 默认值 | 说明 |
| --- | --- | --- |
| `ReverseProxy:KnownProxies` | `[]` | 其 `X-Forwarded-For` 和 `X-Forwarded-Proto` 请求头可信的代理 IP 地址列表。 |
| `ReverseProxy:KnownNetworks` | `[]` | 同上，采用 CIDR 网段表示（`10.0.0.0/8`）。 |

在指定代理之前，所有请求看起来都来自代理的 IP 地址：所有人共享同一个速率限制桶，审计日志中也只会记录代理的地址。如果把并非真实代理的地址列入其中，调用方就可以自行伪造速率限制桶。

## `Https`

| 键 | 默认值 | 说明 |
| --- | --- | --- |
| `Https:RedirectToHttps` | `false` | 将纯 HTTP 请求重定向到 HTTPS。如果位于终止 TLS 的代理后端，请保持关闭——因为代理通过 HTTP 与 API 通信，开启会导致重定向循环。当由 API 自身持有证书时请开启。 |

除 Development 外的所有环境都会发送 HSTS。

API 按 ASP.NET Core 的配置进行监听：`ASPNETCORE_URLS` 或 `ASPNETCORE_HTTP_PORTS`（容器镜像默认使用 `8080` 端口），或开发环境中的启动配置（`5063`）。

## `Console`

| 键 | 默认值 | 说明 |
| --- | --- | --- |
| `Console:Path` | 未设置 | 存放已构建控制台（`index.html` 和 `assets/`）的目录。相对路径相对于 API 二进制文件所在的目录。 |

未设置时，如果 API 二进制文件旁存在包含 `index.html` 的 `wwwroot` 目录，API 会同时提供控制台服务；否则仅提供 API——容器镜像和开发环境检出树中没有该目录，因此行为保持不变。一旦设置了此项，该目录中就必须包含控制台文件，否则会停止启动。

由 API 直接提供控制台服务可将整个应用运行在单个进程和单个端口上，无需 nginx——适用于安装包或 Windows 服务场景。控制台文件会返回与控制台镜像中 nginx 相同的响应头（`Content-Security-Policy`、`Cross-Origin-Opener-Policy`、`Permissions-Policy` 等）；`/api/` 下的所有路径保留 API 自身的响应头。`/assets/` 下的文件以内容哈希命名，可长期缓存；`index.html` 在每次加载时都会重新验证，使升级能够立即触达浏览器。

控制台必须构建为向同源调用 API，然后再随 API 一同发布：

```bash
cd frontend && VITE_API_SAME_ORIGIN=true npm run build && cd ..
dotnet publish Nelsar.Axia.Api -c Release -o publish -p:AxiaConsoleDist=../frontend/dist
```

此后 `publish/wwwroot` 即包含构建好的控制台。

作为 Windows 服务或 systemd 单元启动时，API 会向服务管理器报告状态。作为 Windows 服务运行时，其工作目录是二进制文件所在的目录，因此配置中的相对路径——如 `Observability:File:Path`、SQLite 数据库路径——均相对于该目录解析，而不是 `System32`。

## `Observability`

| 键 | 默认值 | 说明 |
| --- | --- | --- |
| `Observability:ApplicationName` | `Nelsar.Axia.Api` | 附加到每条日志事件的应用名称。 |
| `Observability:Console:Enabled` | `true` | 输出日志到 stdout。 |
| `Observability:Console:Json` | `true` | 紧凑 JSON 格式（供日志采集器使用）。设为 `false` 会输出可读文本行，并将值中的控制字符转义（`\n`、`\u001b`），防止属性值破坏换行结构；Development 示例使用了该模式。 |
| `Observability:File:Enabled` | `true` | 滚动文件接收器，紧凑 JSON 格式，每天一个文件。 |
| `Observability:File:Path` | `logs/axia-.json` | 文件名模式；日期会插入在扩展名之前。在容器中请挂载此路径。 |
| `Observability:File:RetainedFileCountLimit` | `14` | 保留日志文件的天数。 |
| `Observability:File:FileSizeLimitBytes` | `134217728` (128 MB) | 单文件大小上限；达到上限后滚动到新文件。 |
| `Observability:Logstash:Enabled` | `false` | 发送日志到 Logstash 的 HTTP 输入端。 |
| `Observability:Logstash:Uri` | 无 | 例如 `http://logstash:8080`。 |
| `Observability:Logstash:QueueLimitBytes` | `33554432` (32 MB) | 内存缓冲区；队列满时会丢弃最旧的事件，而不会阻塞 API。 |
| `Observability:Logstash:BatchSizeLimitBytes` | `5242880` (5 MB) | 每次请求的批次大小上限。 |
| `Observability:Logstash:BatchPostingLimit` | `1000` | 每次请求的事件数上限。 |
| `Observability:Logstash:PeriodSeconds` | `2` | 刷新发送间隔（秒）。 |
| `Observability:Loki:Enabled` | `false` | 发送日志到 Grafana Loki。 |
| `Observability:Loki:Uri` | 无 | 基础 URI，例如 `http://loki:3100`；会自动附加 `/loki/api/v1/push`。 |
| `Observability:Loki:Labels` | `{}` | 静态标签。请保持数量少且低基数。 |
| `Observability:Loki:Username` / `Password` / `Tenant` | 无 | 用于位于网关后的 Loki。请通过环境变量提供密码。 |
| `Observability:Correlation:HeaderName` | `X-Correlation-ID` | 用于读取传入关联 ID 的请求头名称，同时也是回传关联 ID 的响应头名称。 |

可以同时启用多个日志接收器。在启用日志转发器的同时保留文件接收器，可以确保即使转发目标不可用，日志依然保留在本地。

## `Serilog`

此处仅读取日志级别；日志接收器在 `Observability` 下选择。

```jsonc
"Serilog": {
  "MinimumLevel": {
    "Default": "Information",
    "Override": {
      "Microsoft.AspNetCore": "Warning",
      "Microsoft.EntityFrameworkCore.Database.Command": "Warning",
      "System.Net.Http.HttpClient": "Warning"
    }
  }
}
```

上述三个覆盖配置也是内置默认值。EF Core 的 SQL 日志保持在 Warning 级别，因为目录绑定 DN 和加密机密列会出现在这些 SQL 语句中。

## 未使用的键

Development 示例中的 `LdapBootstrap:EncryptedBindPasswordExample` 不会被任何组件读取。`AllowedHosts` 是 ASP.NET Core 的主机过滤配置（默认 `*`）。

## 存储在数据库中的设置

部分配置保存在数据库中，可通过 API 或控制台直接修改，无需重启：

| 设置项 | 接口位置 | 生效时间 |
| --- | --- | --- |
| 额外目录 | `/api/v1/providers` | 30 秒内（解析缓存） |
| 角色映射 | `/api/v1/role-mappings` | 30 秒内（权限缓存） |
| 各角色允许的操作 | `/api/v1/roles` | 30 秒内 |
| 速率限制 | `/api/v1/rate-limit-settings` | 30 秒内，随新时间窗口开始生效 |

## 阻止启动的原因

| 日志消息（节选） | 修复方法 |
| --- | --- |
| `Jwt:Key is not set` / `…still the placeholder…` / `…shorter than 32 bytes…` | 生成一个密钥：`openssl rand -base64 48`。 |
| `Encryption:Key is not set` / `…not valid base64` / `…decodes to N bytes…` | 生成一个密钥：`openssl rand -base64 32`。 |
| `Database:Provider is not set` | 使用 `PostgreSql` 并配置连接字符串，或使用 `Sqlite` 以保留 0.2 或更早版本的数据库。参见[数据库](#database-与-connectionstrings)。 |
| `Database:Provider is PostgreSql, and ConnectionStrings:DefaultConnection is not set` | 指定数据库服务器连接字符串。 |
| `Ldap:Security is Ldaps … and Ldap:Port is 389…` | 改用端口 636，或使用 `Security: StartTls`，或（在明确知情的情况下）使用 `None`。 |
| `Ldap:ProviderType is ActiveDirectory, which cannot use StartTls` | 改用 `Ldaps`，或使用 `StandardLdap`。 |
| `ActiveDirectory … Windows` | 在 Linux/macOS 上请使用 `StandardLdap`。 |
| `RoleMappings:GroupDns names the role 'X', which does not exist` | 可用角色为 `Admin`、`UserCreator`、`UserEditor`、`UserDeleter`。 |
| `RoleMappings:GroupDns:X is '…', which is not a distinguished name` | 请填写完整的 DN。 |
| `No role mapping grants the Admin role by distinguished name…` | 设置 `RoleMappings:GroupDns:Admin`。 |
| 列出了某个 `Cors:AllowedOrigins` 条目及其修正后的格式 | 请使用纯源地址。 |
| 与 `TrustedCaCertificatePath` 相关的问题 | 将其指向一个可读的 PEM/DER 文件。 |
| `Console:Path is '…', and '…' has no index.html` | 将其指向已构建的控制台目录（`frontend/dist`），或移除该项以仅托管 API。 |

更多信息（包括启动后的故障）请参阅[故障排除](troubleshooting.md)。
