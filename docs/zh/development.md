---
title: 开发
parent: 中文
nav_order: 13
lang: zh
description: Nelsar.Axia 架构、构建、测试，以及测试所强制执行的开发规范。
---

# 开发

代码组织方式、构建与测试方法，以及变更需遵循的规范。[CONTRIBUTING.md](https://github.com/Nelsar/Axia/blob/main/CONTRIBUTING.md) 是面向 Pull Request 的精简版说明。

## 环境搭建

```bash
dotnet restore
npm --prefix frontend ci
cp Nelsar.Axia.Api/appsettings.json.example Nelsar.Axia.Api/appsettings.json
cp Nelsar.Axia.Api/appsettings.Development.json.example Nelsar.Axia.Api/appsettings.Development.json
docker compose -f deploy/dev/docker-compose.ldap.yml up -d --wait
```

然后按[安装，方式 3](installation.md#方式-3从源码连接本地测试目录)中的说明配置 API 以连接本地目录，并运行：

```bash
dotnet run --project Nelsar.Axia.Api --launch-profile http     # API 运行在 :5063，Swagger 位于 /swagger
npm --prefix frontend run dev                                   # 控制台运行在 :5500
```

`.claude/launch.json` 为读取该文件的工具描述了控制台的开发服务器配置。

## 架构

```
Api ──► Application ──► Domain
 │           ▲
 └──► Infrastructure ──┘        (均使用 Contracts)
```

| 项目 | 包含内容 | 允许依赖 |
| --- | --- | --- |
| `Nelsar.Axia.Domain` | 实体（`RoleMapping`、`Provider` 等）、值对象（`DistinguishedName`、`Email`、`EncryptedSecret`）、权限目录、纯领域服务（`UserPatternGenerator`） | 无 |
| `Nelsar.Axia.Contracts` | DTO、请求/响应类型、模块接口（`IUsersModule` 等）、跨层异常 | 无 |
| `Nelsar.Axia.Application` | 作为 MediatR 命令和查询实现的用例、校验器、管道行为、权限与角色解析、`PrivilegeGuard` | Domain、Contracts |
| `Nelsar.Axia.Infrastructure` | LDAP 提供程序、`DefaultLdapProviderFactory`、EF Core `AppDbContext` 与 `AxiaDatabase`、AES-GCM 加密、JWT 签发、批量任务工作器 | Application、Domain、Contracts |
| `Nelsar.Axia.Migrations.PostgreSql`、`.Sqlite` | 各数据库的迁移；参阅[数据库迁移](#数据库迁移) | Infrastructure |
| `Nelsar.Axia.Api` | 控制器、中间件（关联 ID、提供程序请求头、异常处理程序）、CORS、速率限制、Serilog 配置、启动引导 | 全部 |

`LayerBoundaryTests` 负责强制检查这些层间依赖边界。

### 请求处理路径

```
HTTP ─► CorrelationIdMiddleware ─► CORS ─► 速率限制器 ─► JWT 认证 ─► ProviderHeaderMiddleware
     ─► 控制器 ([Authorize(Policy = permission)]) ─► 模块 (IUsersModule …) ─► MediatR
     ─► LoggingBehaviour ─► AuditBehaviour ─► AuthorizationBehaviour ─► ValidationBehaviour
     ─► 处理器 ─► PrivilegeGuard (用于账号/组写入) ─► ILdapService ─► 提供程序 ─► 目录
```

- **授权**特意进行两次检查：控制器策略，以及根据请求的 `IRequirePermission.RequiredPermission` 执行的 `AuthorizationBehaviour`。真正起决定性作用的是后者；它同时覆盖不经过 HTTP 的请求（排队的批量任务，以提交该任务的用户身份运行）。
- **审计**位于授权之外，因此被拒绝的尝试也会被记录。命令通过 `IAuditedCommand` 接入审计；有测试要求每条命令都必须接入。
- **错误**均为领域异常（`DomainValidationException` → 400、`DomainNotFoundException` → 404、`DomainConflictException` → 409、`PermissionDeniedException` → 403、`DirectoryUnavailableException` → 502、`FeatureNotImplementedException` → 501），由 `GlobalExceptionHandler` 统一映射。控制器不捕获异常。

### 目录访问

`ILdapService`（Application）→ `ILdapProviderFactory` 为请求选择提供程序（请求头、会话、缓存）→ `StandardLdapProvider`（Novell）或 `ActiveDirectoryProvider`（System.DirectoryServices）。所有与目录实现相关的细节都封装在提供程序中：过滤器、转义、属性名称、密码写入模式、分页。

### 前端

React 19 + TypeScript（strict 模式）+ Vite。逻辑放在 hooks 中，界面标记放在展示型组件中，串联逻辑放在容器组件中。`src/api/dto.ts` 中的 DTO 手动与 `Nelsar.Axia.Contracts` 保持一致。详细信息请参阅 [frontend/README.md](https://github.com/Nelsar/Axia/blob/main/frontend/README.md)。

## 构建与测试

CI 运行以下检查：

```bash
dotnet build Nelsar.Axia.sln -warnaserror
dotnet test
npm --prefix frontend run build      # 类型检查 + 生产构建
```

构建必须零警告。CI 还会端到端运行 Docker 快速入门流程、执行 CodeQL 扫描，并在存在已知高危漏洞公告的依赖时使构建失败。

除单元测试外，测试套件（xUnit，约 780 个测试）还覆盖以下方面：

| 领域 | 示例 |
| --- | --- |
| 架构 | `LayerBoundaryTests` |
| 每个用例的授权 | `PermissionAuthorizationTests`、`UseCaseAuthorizationTests`、`BulkPermissionTests`、`PrivilegeGuardTests` |
| 目录隔离 | `MultiDomainIntegrationTests`、`SelectableProvidersTests`、`DefaultLdapProviderFactoryTests` |
| 安全设置 | `DeploymentHardeningTests`、`CorsPolicyTests`、`ReverseProxyOptionsTests`、`DirectoryTlsTests`、`JwtSettingsTests` |
| 日志输出内容 | `LogMaskingTests`、`ObservabilityTests`、`SecretAndFilterTests` |
| HTTP 行为 | `*ControllerIntegrationTests`（通过 `ApiTestFactory`，环境为 `Testing`） |
| 翻译文本 | `ResourceMessageTests` |
| 数据库：提供程序配置、各自迁移及数据库间迁移 | `DatabaseTests`（SQLite）、`PostgreSqlTests`（真实服务器；除非 `AXIA_TEST_POSTGRES` 指定了实例否则跳过，CI 中会设置） |
| 针对真实 Active Directory：以 AD 原生方式创建账号和组、登录、密码策略、无 `adminCount` 时的保护 | `SambaAdTests`（位于 `deploy/dev/samba` 的 Samba DC；除非 `AXIA_TEST_SAMBA` 指定了实例否则跳过，CI 中会设置）、`ProtectedSecurityIdentifiersTests` |

如需在本地针对 `deploy/dev` 中的服务器或该账号有权创建数据库的任意其他服务器运行 PostgreSQL 测试：

```bash
AXIA_TEST_POSTGRES="Host=localhost;Username=nelsar_axia;Password=nelsar-axia-dev;Database=nelsar_axia" dotnet test --filter PostgreSqlTests
```

针对 `deploy/dev` 中的域控制器（参阅[本地测试目录](local-directory.md#samba-ad)）运行 Samba 测试时，请使用 `127.0.0.1` 而非 `localhost`（后者可能优先解析到 `::1`）：

```bash
AXIA_TEST_SAMBA=127.0.0.1:1636 AXIA_TEST_SAMBA_CA=samba-ca.crt dotnet test --filter SambaAdTests
```

集成测试如果检测到 `Nelsar.Axia.Api/appsettings.json` 存在就会读取它。其中有一个测试要求未设置 `Ldap:Server`；参阅[故障排除 → 测试](troubleshooting.md#测试)。

常规测试套件不连接真实目录；LDAP 在提供程序边界处进行模拟。[本地测试目录](local-directory.md)用于手动测试和探索性测试。

### Windows 安装程序

`deploy/windows` 使用 [WiX 5](https://docs.firegiant.com/wix/)（由 `dotnet build` 自动获取）构建[Windows 安装程序](installation-windows.md)中所述的 MSI。仅限 Windows 环境，且不包含在 `Nelsar.Axia.sln` 中。在仓库根目录针对 `x64` 或 `arm64` 执行：

```powershell
cd frontend; $env:VITE_API_SAME_ORIGIN = "true"; npm ci; npm run build; cd ..
dotnet publish Nelsar.Axia.Api -c Release -r win-x64 --self-contained -p:AxiaConsoleDist=../frontend/dist -o artifacts/publish/win-x64
dotnet build deploy/windows/Nelsar.Axia.Installer.wixproj -c Release -p:Platform=x64 -p:AxiaPublishDir=artifacts/publish/win-x64 -o artifacts/msi
```

输出文件为 `artifacts/msi/Nelsar.Axia-<version>-x64.msi`，版本号取自 `Directory.Build.props`。如果缺少平台参数、发布产物或其中的控制台构建文件，构建会中止。

安装包在主机上的实际行为由 `deploy/windows/test-install.ps1` 验证，*Installers* 工作流会在每个涉及 API 或安装程序的 Pull Request 上运行该脚本：带配置安装、以 `NT SERVICE\NelsarAxia` 身份运行服务、验证控制台和 API 响应、确保配置文件对其他所有用户关闭访问权限、验证升级保留密钥、验证卸载保留数据。该脚本会真实安装系统服务，因此请仅在可随时丢弃的测试机上自行运行。

配置文件由 API 自身写入——即安装包作为自定义操作运行的 `Nelsar.Axia.Api init-settings <path> [Section:Key=value]…`——因此其写入内容在 `SettingsFileTests` 中通过单元测试验证，而非在 WiX 中测试。

## 数据库迁移

数据模型——`AppDbContext` 及 `Persistence/Configurations` 下的配置——只有一份，并且不感知底层使用的是哪种数据库。迁移则按数据库分别维护，因为迁移脚本是针对特定引擎的 SQL：`Nelsar.Axia.Migrations.PostgreSql/Migrations` 和 `Nelsar.Axia.Migrations.Sqlite/Migrations`。`AxiaDatabase` 会选择 `Database:Provider` 所指定的迁移集，API 在启动时应用它。

对模型做出变更时，需要**在两个迁移项目中各生成一份**同名迁移。每个迁移项目本身都是启动项目，自带了解各自数据库的 `DesignTimeContextFactory`，因此无需运行任何数据库服务：

```bash
dotnet tool install -g dotnet-ef        # 仅需执行一次
dotnet ef migrations add <Name> --project Nelsar.Axia.Migrations.PostgreSql --startup-project Nelsar.Axia.Migrations.PostgreSql
dotnet ef migrations add <Name> --project Nelsar.Axia.Migrations.Sqlite --startup-project Nelsar.Axia.Migrations.Sqlite
```

当任一迁移集落后于模型时，`EachDatabasesMigrations_DescribeTheModel` 会失败。请检查生成的代码：当两个数据库引擎存在差异时，两份迁移也会不同。以 SQL 编写的数据迁移必须为每种数据库分别编写。

如果某个迁移会改变已有数据库的行为（例如此前的 `RevokeAccidentalDefaultGrants` 和 `AddProviderSecurity`），必须在 README 中附上升级说明。

### 添加其他数据库

`DatabaseProvider` 列出了支持的数据库。如需添加新数据库：在 Infrastructure 中引入对应的 EF Core 提供程序包，在枚举中添加成员并在 `AxiaDatabase.UseAxiaDatabase` 中添加分支，仿照现有两个项目创建带有各自 `DesignTimeContextFactory` 的 `Nelsar.Axia.Migrations.<Name>` 项目，从 API 引用并在 `Dockerfile` 中复制它，然后生成其初始迁移。任何仅某个引擎需要而另一个引擎不能有的配置，都放在 `AppDbContext.OnModelCreating` 中的 `Database.Is…()` 条件之后，就像 SQLite 审计时间戳和 PostgreSQL 的 UTC 转换那样。`copy-database` 可将现有部署的数据迁移到该数据库。

## 添加新功能

### 添加接口端点

1. 如需跨层传递，在 `Contracts` 中添加请求/响应类型。
2. 在 `Application/Features/<Area>` 中添加 `internal` 的命令或查询，实现 `IRequirePermission`（变更操作还需实现 `IAuditedCommand`），并附带 FluentValidation 校验器。
3. 在 `Application/Modules` 中添加模块方法，并在控制器中添加带有 `[Authorize(Policy = Permissions.X)]` 的 Action。
4. 编写授权测试（未登录时拒绝、缺少权限时拒绝、拒绝响应中不暴露权限名）以及行为测试。
5. 在 `.resx` 资源文件中为所有语言添加面向用户的文本。
6. 在 `frontend/src/api/dto.ts` 中添加 DTO，并在 `frontend/src/api/index.ts` 中添加对应方法。
7. 更新相关文档：[api.md](api.md) 和 [features.md](features.md)。

### 添加权限

将其添加到 `Domain/Authorization/Permissions.cs`（以及 `All` 集合），在 `DbInitializer.DefaultGrants` 中确定其默认授权，并注意已有数据库不会自动获得新的默认授权：这需要提供迁移或升级说明。同时更新 [access-control.md](access-control.md)。

### 添加配置项

创建带有 `SectionName` 的选项类、能明确指出配置键和修复方法的校验逻辑（`IValidateOptions`、`ValidateOnStart`），并更新 `.example` 示例文件及 [configuration.md](configuration.md)。

### 添加语言

添加一个 `frontend/src/lib/i18n/messages.<code>.ts`（以英文版为类型基准，因此缺少任何键都会导致 `tsc` 编译失败）以及三个 `.resx` 文件（`ApplicationMessages`、`ApiMessages`、`DomainMessages`）。

## 规范

由测试强制检查的规范列于 [CONTRIBUTING.md](https://github.com/Nelsar/Axia/blob/main/CONTRIBUTING.md#conventions-worth-knowing-before-you-write)。其余规范简述如下：

- 代码中不得硬编码面向用户的文本；不得编写比较已翻译文本的逻辑。
- 代码注释和提交信息使用英文；提交信息应说明原因。
- 仓库、测试或注释的任何位置均不得出现真实的主机名、域名、登录名或密码。请使用 `example.com` / `example.org`。
- CSS：仅使用逻辑属性（使用 `margin-inline-start`，而非 `margin-left`），以兼容从右到左的语言。
- 行为变更必须附带一条在未做该变更时会失败的测试。
