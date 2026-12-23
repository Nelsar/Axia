---
title: 生产环境部署
parent: 中文
nav_order: 5
lang: zh
description: 为真实用户部署 Nelsar.Axia：容器镜像、密钥、反向代理与 TLS、绑定账号、持久化、升级以及检查清单。
---

# 生产环境部署

如何为真实用户运行 Nelsar.Axia。请先阅读
[SECURITY.md](https://github.com/Nelsar/Axia/blob/main/SECURITY.md)（尤其是其中的已知限制）：此实例持有一个能够修改你目录的凭据。

## 部署架构

```
            HTTPS                         HTTP (private)                LDAPS
 browser ─────────► reverse proxy ──┬──► console (nginx, static) 
                    (TLS, :443)     └──► API (:8080) ──────────────────────────► directory
                                              │
                                              ├──► PostgreSQL (TLS)
                                              └──  /app/logs
```

- **单一 API 实例。** 批量任务、速率限制计数器和登录失败次数都保存在进程内，因此第二个实例会各自维护一套计数。请只运行一个实例并配置重启策略，而不是使用多个副本。如今阻碍多实例扩展的已不再是数据库。
- **PostgreSQL** 用于存储 API 自身状态。对于单个小型实例，SQLite 仍然适用；参见[配置](configuration.md#database-and-connectionstrings)。
- **控制台与 API 同源**（`https://axia.example.com/` 和 `…/api/`），这样浏览器不需要 CORS。快速入门中的 nginx 就是这样构建的，也是最容易正确配置的方案。
- **在代理处终止 TLS**，内部使用纯 HTTP，并将代理地址列入 `ReverseProxy:KnownProxies`。
- **通过 LDAPS 连接目录**，并验证其证书。

## 镜像

每次发布都会基于发布标签构建并向 GitHub Container Registry 推送这两个镜像，支持 `linux/amd64` 和 `linux/arm64`。最新版本可在[发布页面](https://github.com/Nelsar/Axia/releases)查看。

```bash
docker pull ghcr.io/nelsar/axia-api:x.y.z
docker pull ghcr.io/nelsar/axia-console:x.y.z
```

相同的镜像也以 `nelsar/axia-api` 和 `nelsar/axia-console` 发布在 Docker Hub 上，标签完全一致；任选其一即可。

| 标签 | 指向 |
| --- | --- |
| `x.y.z` | 始终指向该特定版本。在生产环境中请固定此标签——或固定摘要（digest）。 |
| `x.y` | `x.y` 系列的最新补丁版本。 |
| `latest` | 最新发布的版本。 |

固定版本后，只有在你阅读[变更日志](https://github.com/Nelsar/Axia/blob/main/CHANGELOG.md)并决定升级时才会进行升级：在 1.0 之前，次版本（minor version）升级可能需要额外操作，具体内容会在对应条目中说明。每个镜像都附带构建来源证明（build provenance）和 SBOM；执行 `docker buildx imagetools inspect ghcr.io/nelsar/axia-api:x.y.z` 即可查看。

你也可以从已审查的提交自行构建——两个 Dockerfile 均位于仓库中：

```bash
docker build -t nelsar-axia-api:$(git rev-parse --short HEAD) .
docker build -t nelsar-axia-console:$(git rev-parse --short HEAD) frontend
```

| 镜像 | 基础镜像 | 监听端口 | 说明 |
| --- | --- | --- | --- |
| API | `mcr.microsoft.com/dotnet/aspnet:10.0` | `8080` | `ASPNETCORE_ENVIRONMENT` 默认为 Production。镜像内不含 `appsettings.json`；请通过环境变量或挂载文件进行配置。 |
| Console | `nginxinc/nginx-unprivileged:1.27-alpine` | `8080` | 构建时启用了 `VITE_API_SAME_ORIGIN=true`：它会向自身所在源发起 API 请求。其 [`nginx.conf`](https://github.com/Nelsar/Axia/blob/main/frontend/nginx.conf) 会将 `/api/` 代理到 `http://api:8080`——因此在控制台所在的网络中，API 必须以 `api` 作为名称响应请求，或者你需要将自定义的 `nginx.conf` 挂载覆盖 `/etc/nginx/conf.d/default.conf`——并且会发送仅允许自身源的 `Content-Security-Policy`（禁止内联脚本，禁止来自其他源的脚本、样式、字体或 API）、`X-Frame-Options: DENY`、`X-Content-Type-Options`、`Referrer-Policy`、`Cross-Origin-Opener-Policy`、`Permissions-Policy` 以及 `Strict-Transport-Security`（在前端终止 TLS 后生效）。 |

如果控制台与 API 部署在不同的源上，请在构建时不要设置 `VITE_API_SAME_ORIGIN`（此时默认值为 `http://localhost:5063`，可在登录界面更改），并将其源添加到 `Cors:AllowedOrigins` 中。

## 配置

API 的最小生产环境配置：

```bash
ASPNETCORE_ENVIRONMENT=Production

# 密钥：来自你的密钥存储，切勿放在镜像中的文件里
Jwt__Key=…                      # openssl rand -base64 48
Encryption__Key=…               # openssl rand -base64 32；妥善保留，见下文
Ldap__AdminPassword=…
ConnectionStrings__DefaultConnection="Host=db.internal;Database=nelsar_axia;Username=nelsar_axia;Password=…;SSL Mode=VerifyFull"

Database__Provider=PostgreSql

Ldap__Server=dc01.corp.example.com
Ldap__BaseDn=DC=corp,DC=example,DC=com
Ldap__AdminUsername=svc-axia@corp.example.com
# Ldap__Security=Ldaps          （默认值）
Ldap__TrustedCaCertificatePath=/run/secrets/corp-ca.pem   # 若该 CA 不在镜像的信任库中

RoleMappings__GroupDns__Admin=CN=Axia-Admins,OU=Groups,DC=corp,DC=example,DC=com
RoleMappings__GroupDns__UserEditor=CN=Axia-Helpdesk,OU=Groups,DC=corp,DC=example,DC=com

Observability__File__Path=/app/logs/axia-.json

ReverseProxy__KnownProxies__0=10.0.0.7
Jwt__Issuer=axia.example.com
Jwt__Audience=axia.example.com
```

完整配置说明请参见[配置参考](configuration.md)。

### 密钥

| 密钥 | 说明 |
| --- | --- |
| `Jwt:Key` | 任何持有该密钥的人都可以为任意账号签发令牌。轮换该密钥会使所有用户退出登录，这本身是无害的。 |
| `Encryption:Key` | 用于加密存储在数据库中的各目录绑定密码。**丢失或更改该密钥会导致所有已存储的绑定密码无法读取**；届时必须为每个目录重新输入密码。请随数据库一起备份该密钥。 |
| `Ldap:AdminPassword` | 绑定账号的密码。见下文。 |
| `ConnectionStrings:DefaultConnection` 中的数据库密码 | 持有该密码的人可以篡改角色映射、权限以及审计日志。 |
| 其他目录的绑定密码 | 通过 API/控制台输入；以加密形式存储。 |

请使用你所在平台的密钥管理机制（Docker/Kubernetes secrets，或通过 vault agent 写入环境变量）。快速入门展示了一种做法：由一个 `init` 容器将密钥写入卷中，入口脚本在启动前读取这些密钥，从而使其绝不会出现在 `docker inspect` 的输出中。

如果密钥缺失、长度过短或为占位符，API 将拒绝启动。

### 持久化

| 位置 | 存储内容 | 丢失后的影响 |
| --- | --- | --- |
| 数据库 | 目录、角色映射、角色权限、速率限制、审计日志 | 设置将恢复为配置中的默认值；**审计日志将丢失** |
| 容器内的 `/app/logs`（通过 `Observability:File:Path` 指定） | 滚动 JSON 日志 | 日志将丢失（除非已外发收集） |

请按照[运维指南](operations.md#backup-and-restore)所述备份数据库。将日志目录挂载为卷；镜像本身并未声明该卷。如果使用 SQLite，数据库文件同样需要挂载卷——`/data` 即为此而设。

API 以 .NET 镜像的非特权用户（uid **1654**）运行，而非 root。挂载到上述任一路径的命名卷在初始时即归该用户所有。如果是宿主机目录，或是由之前以 root 运行的版本创建的卷，必须先移交所有权：

```bash
sudo chown -R 1654 /srv/nelsar-axia/data /srv/nelsar-axia/logs
```

快速入门中的 `init` 容器每次启动时都会为其自身的卷执行此操作。

## 反向代理与 TLS

任意代理均可使用，只需遵循以下规则：

1. 在代理处终止 TLS；保持 `Https:RedirectToHttps` 为关闭状态。
2. 转发 `X-Forwarded-For` 和 `X-Forwarded-Proto` 请求头，并将代理的地址列入 `ReverseProxy:KnownProxies`（或将其网段列入 `KnownNetworks`）。否则所有用户将共享同一个速率限制桶，且审计日志记录的将是代理的地址。
3. 将 `/api/` 代理到 API，其余所有请求代理到控制台（或直接提供控制台的静态文件服务）。

位于两个容器前端的 nginx 配置示例：

```nginx
server {
    listen 443 ssl http2;
    server_name axia.example.com;
    ssl_certificate     /etc/ssl/axia.crt;
    ssl_certificate_key /etc/ssl/axia.key;

    location /api/ {
        proxy_pass http://axia-api:8080;
        proxy_set_header Host $host;
        proxy_set_header X-Forwarded-For $proxy_add_x_forwarded_for;
        proxy_set_header X-Forwarded-Proto $scheme;
    }
    location / {
        proxy_pass http://axia-console:8080;
    }
}
```

在非 Development 环境下，API 会发送 HSTS 响应头，且 Swagger 默认关闭。

如果必须由 API 自身持有证书（无代理），请配置 Kestrel（设置 `ASPNETCORE_URLS=https://+:8443` 及证书）并将 `Https:RedirectToHttps=true`。

## 绑定账号

所有操作均通过 `Ldap:AdminUsername` 执行。该账号在目录中的权限决定了所有使用该应用的用户的权限上限，因此**只应授予实例所需的最小权限**。切勿使用 Domain Admin，也切勿使用 OpenLDAP root DN。

### Active Directory

使用专用的非交互式服务账号（例如 `svc-axia`），并设置长随机密码。在应用管理的 OU 上进行委派（在 ADUC 中使用 *Delegate Control*，或使用 `dsacls`），仅勾选实际使用的权限：

| 功能 | 在受管 OU 上的委派权限 |
| --- | --- |
| 读取任意信息 | 默认的 *Authenticated Users* 读取权限即可满足 |
| 编辑用户 | 对用户对象写入 `displayName`、`mail` |
| 重置密码 | 对用户对象授予 *Reset Password* |
| 创建 / 删除用户 | 创建/删除 *User*（及 *inetOrgPerson*）对象 |
| 组管理 | 写入 `member`、`description`；创建/删除 *Group* 对象 |
| 组织单位 | 创建/删除 *organizationalUnit* 对象 |
| 计算机 | 创建/删除 *Computer* 对象；写入 `userAccountControl`、`description`、`dNSHostName` |
| 移动条目 | 在源 OU 中删除，并在目标 OU 中创建 |

受保护账号（`adminCount=1`）受 AdminSDHolder 控制，它会覆盖普通委派权限；除非调用方拥有此处的全部权限，否则应用将拒绝操作这些账号——即便如此，绑定账号也必须对它们拥有显式权限。

该账号必须能够读取 root DSE（默认情况下即具备该权限）：应用会读取它以确定设置密码的方式。

### OpenLDAP

使用专用条目（例如 `cn=axia,ou=services,dc=example,dc=org`），并通过 ACL 仅在需要的位置授予写权限，例如：

```
olcAccess: to dn.subtree="ou=people,dc=example,dc=org"
  by dn.exact="cn=axia,ou=services,dc=example,dc=org" write
  by self read
  by users read
  by * none
olcAccess: to dn.subtree="ou=groups,dc=example,dc=org"
  by dn.exact="cn=axia,ou=services,dc=example,dc=org" write
  by users read
  by * none
```

此外，还需要为匿名绑定（用于登录）授予对 `userPassword` 的 `auth` 访问权限，并启用 Password Modify 扩展操作（默认已开启）。如果目录中的条目数量超过服务器默认限制，请注意为该账号调整结果集大小限制（`olcLimits: dn.exact="cn=axia,…" size.prtotal=unlimited`）。

将授予管理员身份的组添加到 `DirectoryProtection:ProtectedGroups`。

## 运行多个目录

通过控制台（*LDAP providers*）或 `POST /api/v1/providers` 添加目录。每个目录都有各自的绑定账号和密码（加密存储），以及各自的安全设置。请为所有目录使用 LDAPS。角色映射可以限定在单个目录范围内。参见[目录](directories.md#several-directories)。

## 升级

1. 阅读 [README](https://github.com/Nelsar/Axia#readme) 中当前版本与目标版本之间的所有升级说明。部分升级需要先配置某项设置（例如 `RoleMappings:GroupDns:Admin`），新构建版本才能启动。
2. **备份数据库**（参见[运维指南](operations.md#backup-and-restore)）。
3. 部署新镜像。数据库迁移会在启动时、API 接受请求之前在锁的保护下自动应用。
4. 观察启动日志。如果启动被拒绝，日志会指明需要修改的设置。

除了恢复备份外，数据库没有其他降级途径。

## 检查清单

向用户开放访问之前：

- [ ] 基于已审查的提交构建；`dotnet test` 已通过。
- [ ] `ASPNETCORE_ENVIRONMENT=Production`（关闭 Swagger，开启 HSTS）。
- [ ] 已生成 `Jwt:Key` 和 `Encryption:Key` 并作为密钥存储，且已备份 `Encryption:Key`。
- [ ] `Jwt:Issuer`/`Audience` 已设置为当前部署的名称；`Jwt:ExpiresInMinutes` 在可接受范围内尽可能短。
- [ ] 每个目录均使用 `Ldaps` 或 `StartTls`，且证书经过验证。
- [ ] 绑定账号为专用的最小权限账号，而非 Domain Admin 或 root DN。
- [ ] `RoleMappings:GroupDns:Admin` 通过 DN 指定了一个规模较小且真实存在的组。
- [ ] 在 OpenLDAP 上，`DirectoryProtection:ProtectedGroups` 已列出所有管理员组。
- [ ] `Auth:AllowSelfRegistration` 为 `false`。
- [ ] `Cors` 为空（同源）或精确列出控制台的源；`AllowAnyOrigin` 为 `false`。
- [ ] 在代理处终止 TLS；`ReverseProxy:KnownProxies` 已列出该代理。
- [ ] `Database:Provider` 为 `PostgreSql`，当数据库位于其他主机时通过 TLS 连接（`SSL Mode=VerifyFull`）；已配置数据库定期备份，并与 `Encryption:Key` 一同妥善保管。
- [ ] 日志目录已挂载为卷。
- [ ] 日志已输出到可被查看的位置（文件 + 日志收集器）。
- [ ] 已检查并确认速率限制设置（`/api/v1/rate-limit-settings`）。
- [ ] 已阅读并接受 README 中的 *not in scope* 列表和 SECURITY.md 中的已知限制：不支持令牌吊销、不对目录证书进行吊销检查、仅支持单实例。
