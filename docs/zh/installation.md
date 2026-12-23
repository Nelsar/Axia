---
title: 安装
parent: 中文
nav_order: 3
lang: zh
description: >-
  Nelsar.Axia 的环境要求与依赖项，以及获取运行实例的三种方式：Docker 快速入门、从源码连接您的目录运行，或连接本地测试目录运行。
---

# 安装

获取运行实例的三种方式，按从最快捷到最贴近真实环境的顺序排列：

1. [Docker 快速入门](#方式-1docker-快速入门)：一条命令即可启动 API、控制台和一个演示用 OpenLDAP。适合快速体验。
2. [从源码连接您的目录](#方式-2从源码连接您的目录)：从工作树运行 API 和控制台，并连接到您已有的 AD 或 LDAP 服务器。
3. [从源码连接本地测试目录](#方式-3从源码连接本地测试目录)：同样从源码运行，但连接 Docker 中模拟 AD 结构的临时 OpenLDAP。适合开发使用。

生产环境部署请参阅单独页面：[生产环境部署](production.md)。在 Windows 上还提供无须 Docker、将其安装为服务的 MSI 安装包：[Windows 安装程序](installation-windows.md)。

## 环境要求

### 各方式所需组件

| | 快速入门 | 从源码运行 | 本地测试目录 |
| --- | --- | --- | --- |
| 带 Compose v2 的 Docker Engine | **需要** | — | **需要** |
| .NET SDK 10 | — | **需要** | **需要** |
| Node.js 22（或 20.19+）和 npm | — | **需要** | **需要** |
| 可访问的 LDAP / AD 服务器 | — | **需要** | —（已提供） |
| PostgreSQL | —（已提供） | **需要**，或 SQLite，或 `deploy/dev` 中的实例 | —（已提供） |
| OpenLDAP 客户端工具（`ldapsearch`、`ldapadd`） | — | 可选 | 可选，用于手动查询调试 |
| Python 3 | — | — | 仅用于重新生成测试数据 |
| `openssl` | — | 用于生成密钥 | 用于生成密钥 |

本项目构建和测试所用的组件版本：

| 依赖项 | 版本 | 说明 |
| --- | --- | --- |
| .NET SDK | 10.0 (10.0.112) | `global.json` 未锁定具体补丁版本；任意 10.0 SDK 均可。 |
| ASP.NET Core 运行时 | 10.0 | 用于在未安装 SDK 的环境中运行已发布的构建产物。 |
| Node.js | 22（20.19+ 可用） | Vite 8 需要 20.19 或 22.12 及以上版本。CI 和控制台的 Docker 镜像基于 Node 22 构建。 |
| Docker / Compose | Compose v2（`docker compose`，而非 `docker-compose`） | |
| OpenLDAP 镜像（快速入门、开发环境） | `osixia/openldap:1.5.0` | |
| PostgreSQL | 17（快速入门、开发环境和 CI 中使用 `postgres:17-alpine`） | 任意受支持的版本均可。 |
| nginx 镜像（控制台容器） | `nginxinc/nginx-unprivileged:1.27-alpine` | |

### 操作系统

- **Linux、macOS、Windows**：当 API 使用 `ProviderType=StandardLdap` 时均可正常运行。
- **仅限 Windows**：`ProviderType=ActiveDirectory`。在其他任何操作系统上，API 使用该配置时会拒绝启动。`StandardLdap` 同样可以与 Active Directory 正常通信，也是推荐的选择。

### API 依赖的库

由 `dotnet restore` 自动还原；此处列出以便您了解实际运行的组件。

| 包 | 用途 |
| --- | --- |
| `Novell.Directory.Ldap.NETStandard` 3.6 | 用于 `StandardLdap` 提供程序的 LDAP 客户端 |
| `System.DirectoryServices`（及 `.AccountManagement`）10.0 | 仅限 Windows 的 `ActiveDirectory` 提供程序 |
| `Npgsql.EntityFrameworkCore.PostgreSQL` 10.0 | PostgreSQL 数据库支持 |
| `Microsoft.EntityFrameworkCore.Sqlite` 10.0 | SQLite 数据库支持 |
| `Microsoft.AspNetCore.Authentication.JwtBearer` 10.0 | Bearer 令牌认证 |
| `MediatR` 12、`FluentValidation` 12 | 用例管道与参数校验 |
| `Serilog.AspNetCore` 10、`Serilog.Sinks.Http`、`Serilog.Sinks.Grafana.Loki` | 结构化日志记录与日志转发 |
| `Swashbuckle.AspNetCore` 6.6 | Swagger UI（仅限 Development 环境） |

控制台技术栈：React 19、TypeScript 7、Vite 8。运行时无其他依赖。

### 网络端口

| 来源 | 目标 | 端口 | 用途 |
| --- | --- | --- | --- |
| 浏览器 | 控制台 | 5500（开发环境）/ 8080（容器环境） | Web 界面 |
| 浏览器 | API | 5063（开发环境） | 开发环境下控制台直接调用 API；容器部署中则由 nginx 代理 `/api/` |
| API | 目录服务 | 636（LDAPS，默认）、389（StartTLS 或明文）、3268/3269（全局编录，只读） | 所有目录操作 |
| API | PostgreSQL | 5432 | API 自身状态存储；使用 SQLite 时无需此连接 |
| API | Logstash / Loki | 按配置端口 | 仅在开启日志转发时使用 |

API 不会发起其他出站连接。

## 方式 1：Docker 快速入门

仅需带 Compose v2 的 Docker，无需其他任何工具。

```bash
git clone https://github.com/Nelsar/Axia.git
cd Axia
docker compose up
```

首次启动会从 GitHub Container Registry 拉取已发布的 API 和控制台镜像（支持 amd64 和 arm64）。执行 `docker compose up --build` 则会改为从本地签出的代码构建镜像，这需要几分钟；当 `docker-compose.yml` 中指定的版本尚未发布时，也会自动走本地构建。当 API 输出 `Now listening on` 日志后，打开 <http://localhost:8080>。

所有演示账号的密码均为 `Axia-Demo-1`：

| 登录名 | 角色 |
| --- | --- |
| `admin.demo` | Admin |
| `creator.demo` | UserCreator |
| `editor.demo` | UserEditor |
| `user.demo` | User |

`docker compose up` 会启动以下服务（参见 [`docker-compose.yml`](https://github.com/Nelsar/Axia/blob/main/docker-compose.yml)）：

| 服务 | 作用 |
| --- | --- |
| `init` | 在其他服务之前运行。为目录服务生成 CA 和证书、生成 API 的 `Jwt__Key` 和 `Encryption__Key` 以及数据库密码，并存入 Docker 卷。仅生成缺失的项目，因此在重启之间保持不变。 |
| `openldap` | 加载来自 [`deploy/quickstart/bootstrap.ldif`](https://github.com/Nelsar/Axia/blob/main/deploy/quickstart/bootstrap.ldif) 演示数据的 OpenLDAP，仅启用 LDAPS，不向宿主机暴露端口。 |
| `postgres` | PostgreSQL 17，作为 API 的数据库，数据保存在 `db-data` 卷中。不向宿主机暴露端口。 |
| `api` | API 服务：`ghcr.io/nelsar/axia-api`，或使用 `--build` 时基于工作树构建。通过 LDAPS 连接目录服务并校验证书。 |
| `console` | `ghcr.io/nelsar/axia-console`：nginx 在 `127.0.0.1:8080` 上提供构建后的控制台静态页面，并将 `/api/` 反向代理到 API。这是唯一向宿主机暴露端口的服务。 |

可通过 `CONSOLE_PORT=9090 docker compose up` 更改端口，通过 `AXIA_VERSION=x.y.z docker compose up` 指定镜像版本。

`docker compose down` 会停止服务；`docker compose down -v` 还会一并删除目录服务数据、证书、密钥以及数据库。

0.2 及更早版本的快速入门将数据库保存在 `api-data` 卷中的 SQLite 内，该卷现已不再使用；新版本会以空库启动。如需迁移旧数据，请参阅[迁移到其他数据库](operations.md#moving-to-another-database)。

快速入门中的目录服务仅可在 Docker 内部访问。若要从源码运行 API 并连接本机上的目录服务，请使用方式 3。

## 方式 2：从源码连接您的目录

### 1. 获取代码并还原依赖

```bash
git clone https://github.com/Nelsar/Axia.git
cd Axia
dotnet restore
npm --prefix frontend ci
```

### 2. 创建配置文件

API 会读取 `Nelsar.Axia.Api/appsettings.json`，在 Development 环境下还会叠加读取 `appsettings.Development.json`。由于这两个文件都包含敏感信息，仓库中并未提交它们。请从示例文件复制创建：

```bash
cp Nelsar.Axia.Api/appsettings.json.example Nelsar.Axia.Api/appsettings.json
cp Nelsar.Axia.Api/appsettings.Development.json.example Nelsar.Axia.Api/appsettings.Development.json
```

### 3. 生成两个密钥

```bash
openssl rand -base64 48   # Jwt:Key: 令牌签名密钥，至少 32 字节
openssl rand -base64 32   # Encryption:Key: 用于加密存储绑定密码的 AES 密钥
```

将第一个结果填入 `Jwt:Key`，将第二个结果填入 `Encryption:Key`。如果其中任一密钥缺失、长度不足、格式有误或仍为示例文件中的占位符，API 将拒绝启动。

> `Encryption:Key` 一旦投入使用，请务必妥善保留。数据库中存储的目录绑定密码均使用该密钥加密；更换密钥后，所有已存密码都将无法读取，直到重新输入为止。

### 4. 配置数据库

Development 示例配置默认指向 `deploy/dev` 中的 PostgreSQL，只需 Docker 即可启动：

```bash
docker compose -f deploy/dev/docker-compose.ldap.yml up -d --wait postgres
```

如需使用您自己的数据库服务器，请在 `appsettings.Development.json` 中修改 `ConnectionStrings:DefaultConnection`。若不想使用任何数据库服务器，可使用 SQLite：

```jsonc
"Database": { "Provider": "Sqlite" },
"ConnectionStrings": { "DefaultConnection": "Data Source=nelsar-axia-dev.db" }
```

API 会在首次启动时自动创建数据表。请参阅[配置说明](configuration.md#database-and-connectionstrings)。

### 5. 指向您的目录服务

编辑 `Ldap` 配置节。通过 LDAPS 连接 Active Directory 的示例：

```jsonc
"Ldap": {
  "Server": "dc01.corp.example.com",        // 必须与域控制器证书中的名称匹配
  "Security": "Ldaps",                       // 默认值；端口 636
  "BaseDn": "DC=corp,DC=example,DC=com",
  "AdminUsername": "svc-axia@corp.example.com",
  "AdminPassword": "…",
  "ProviderType": "StandardLdap"
}
```

通过 389 端口的 StartTLS 连接 OpenLDAP 的示例：

```jsonc
"Ldap": {
  "Server": "ldap.example.org",
  "Security": "StartTls",
  "BaseDn": "dc=example,dc=org",
  "AdminUsername": "cn=axia,ou=services,dc=example,dc=org",
  "AdminPassword": "…"
}
```

如果目录服务的证书由本机尚未信任的内部 CA 签发，请添加 `"TrustedCaCertificatePath": "/path/to/ca.pem"`。证书校验无法关闭。

所有配置项的详细说明见[配置参考](configuration.md#ldap)。绑定账号需要具备的权限请参阅[生产环境部署 → 绑定账号](production.md#the-bind-account)。

### 6. 指定管理员角色映射

在至少有一个目录组（以完整 DN 指定）映射到 Admin 角色之前，API 不会启动：

```jsonc
"RoleMappings": {
  "GroupDns": {
    "Admin":       "CN=Axia-Admins,OU=Groups,DC=corp,DC=example,DC=com",
    "UserCreator": "CN=Axia-Creators,OU=Groups,DC=corp,DC=example,DC=com",
    "UserEditor":  "CN=Axia-Editors,OU=Groups,DC=corp,DC=example,DC=com",
    "UserDeleter": "CN=Axia-Deleters,OU=Groups,DC=corp,DC=example,DC=com"
  }
}
```

仅 `Admin` 为必填项。请填写目录组的真实 DN；API 只校验 DN 格式，不检查该组是否存在。如果填错了 DN，API 仍能正常启动，但没有任何人拥有管理权限。请参阅[故障排查](troubleshooting.md#no-role-mapping-grants-the-admin-role)。

在 OpenLDAP 上，还需列出其成员负责管理目录本身的组，这样就只有应用管理员（Admin）才能修改这些组（AD 会自行标记此类受保护组）：

```jsonc
"DirectoryProtection": { "ProtectedGroups": [ "cn=axia-admins,ou=groups,dc=example,dc=org" ] }
```

### 7. 运行 API

```bash
dotnet run --project Nelsar.Axia.Api --launch-profile http
```

`http` 启动配置文件会设置 `ASPNETCORE_ENVIRONMENT=Development` 并监听 <http://localhost:5063>。首次启动时，API 会在数据库中创建数据表、应用迁移并写入默认初始数据。在 Development 环境下，Swagger UI 位于 <http://localhost:5063/swagger>。

`https` 启动配置文件会以 **Production** 模式运行：它不会加载 `appsettings.Development.json`，也不会提供 Swagger。

### 8. 运行控制台

```bash
npm --prefix frontend run dev
```

打开 <http://localhost:5500>。控制台默认请求 `http://localhost:5063` 上的 API；登录页面上提供了一个 **API 地址** 输入框用于修改该地址。API 无需额外配置即可允许来自任意回环端口的浏览器请求。该输入框仅在开发服务器上存在：Docker 镜像中的控制台始终请求其自身同源下的 API。

### 9. 登录

使用您目录中的账号登录：根据 `Ldap:UserSearchFilter` 的配置，可使用登录名（`uid`、`sAMAccountName`）、`userPrincipalName` 或电子邮件地址。映射到 Admin 的组成员将获得 Admin 角色。在添加更多映射之前，其他所有用户都将获得 `User` 角色。

## 方式 3：从源码连接本地测试目录

[`deploy/dev`](https://github.com/Nelsar/Axia/tree/main/deploy/dev) 中提供了一个用于开发的 OpenLDAP：它以明文 LDAP 暴露在 `127.0.0.1:389` 上，除了快速入门中的演示账号外，还包含一个按 Active Directory 结构构建的域，其中约有 1,500 个账号、2,000 台计算机和 110 个组——同时在 `127.0.0.1:5432` 上运行了一个 PostgreSQL 用于存储 API 自身状态。关于其中的具体内容，请参阅[本地测试目录](local-directory.md)。

1. 完成方式 2 中的第 1–3 步（代码、配置文件、密钥）。
2. 启动目录服务及其配套数据库：

   ```bash
   docker compose -f deploy/dev/docker-compose.ldap.yml up -d --wait
   ```

   在 Linux 上，如果当前用户不在 `docker` 组中，请在命令前加上 `sudo`。首次启动会加载所有测试数据，大约需要 40 秒；`--wait` 会在加载完成后返回。

3. 在 `appsettings.Development.json` 中将 API 指向该目录：

   ```jsonc
   "Ldap": {
     "Server": "localhost",
     "Port": 389,
     "Security": "None",
     "BaseDn": "dc=example,dc=org",
     "AdminUsername": "cn=admin,dc=example,dc=org",
     "AdminPassword": "adminpassword",
     "UserSearchFilter": "(&(objectClass=person)(|(uid={0})(sAMAccountName={0})(userPrincipalName={0})(mail={0})))",
     "ProviderType": "StandardLdap"
   },
   "RoleMappings": {
     "GroupDns": {
       "Admin":       "cn=axia-admins,ou=groups,dc=example,dc=org",
       "UserCreator": "cn=axia-creators,ou=groups,dc=example,dc=org",
       "UserEditor":  "cn=axia-editors,ou=groups,dc=example,dc=org",
       "UserDeleter": "cn=axia-deleters,ou=groups,dc=example,dc=org"
     }
   },
   "DirectoryProtection": {
     "ProtectedGroups": [ "cn=axia-admins,ou=groups,dc=example,dc=org" ]
   }
   ```

   `Security: None` 表示明文 LDAP。此处之所以可接受，仅因为目录服务位于同一台机器上；API 会在每次建立连接时对此记录一条警告日志。

4. 执行方式 2 中的第 7–8 步。使用 `admin.demo` / `Axia-Demo-1` 登录。

## 验证是否正常运行

- `http://localhost:5063/swagger` 可正常加载（仅限 Development 环境）。
- 使用目录账号请求 `POST /api/v1/auth/login` 会返回 `200` 及令牌：

  ```bash
  curl -s -X POST http://localhost:5063/api/v1/auth/login \
       -H 'Content-Type: application/json' \
       -d '{"email":"admin.demo","password":"Axia-Demo-1"}'
  ```

  虽然字段名为 `email`，但它接受任何能够匹配搜索过滤器的登录名。
- 控制台的仪表板会显示已登录的用户名和角色。

如果 API 在启动时中止，最后一行日志会指出有问题的配置项。请参阅[故障排查](troubleshooting.md)。
