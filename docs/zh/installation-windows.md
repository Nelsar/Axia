---
title: Windows 安装程序
parent: 中文
nav_order: 3.5
lang: zh
description: >-
  在 Windows 上通过 MSI 安装 Nelsar.Axia，无需 Docker 即可以服务形式运行：支持无人值守安装、升级，以及通过 Intune、Configuration Manager 或组策略部署。
---

# Windows 安装程序

通过单个 MSI 安装包将 Nelsar.Axia 作为 Windows 服务运行：API 与其托管的控制台共用同一端口，无需预先安装 Docker、nginx 或 .NET 运行时。支持 Windows Server 2016 及更高版本，以及 Windows 10 和 11。

它遵循软件分发目录的预期方式进行安装——支持静默安装、通过命令行传入设置、支持就地升级——因此既可以手动部署，也可以通过组策略、Configuration Manager、Intune 或任何运行 `msiexec` 的工具进行部署。

## 下载

每次[发布](https://github.com/Nelsar/Axia/releases)都会基于其发布标签构建并包含两个安装包：

| 文件 | 适用架构 |
| --- | --- |
| `Nelsar.Axia-x.y.z-x64.msi` | 64 位 Intel 和 AMD |
| `Nelsar.Axia-x.y.z-arm64.msi` | 64 位 ARM |

这些安装包尚未签名，因此从浏览器打开时 SmartScreen 会弹出警告，且仅允许已签名安装程序的策略会拒绝它们。不过每个安装包都附带构建来源证明（build provenance）：这是一份由 GitHub 保存的声明，证明该文件是由本仓库的工作流基于对应发布标签构建的。使用 [GitHub CLI](https://cli.github.com/) 可验证该证明：

```powershell
gh attestation verify Nelsar.Axia-x.y.z-x64.msi --repo Nelsar/Axia
```

### 通过 Chocolatey 安装

[`deploy/chocolatey`](https://github.com/Nelsar/Axia/tree/main/deploy/chocolatey) 包含一个适用于 64 位 Intel 和 AMD 的 [Chocolatey](https://chocolatey.org/) 包 `nelsar-axia`。它会从对应版本发布页下载 x64 MSI，若 SHA-256 校验不匹配则拒绝安装，并以[无人值守](#无人值守安装)方式完成安装。包参数与 MSI 属性一一对应：

| 参数 | 属性 |
| --- | --- |
| `/Port:` | `PORT` |
| `/LdapServer:` | `LDAP_SERVER` |
| `/LdapBaseDn:` | `LDAP_BASEDN` |
| `/LdapUsername:` | `LDAP_USERNAME` |
| `/AdminGroup:` | `ADMIN_GROUP` |
| `/DatabaseProvider:` | `DATABASE_PROVIDER` |
| `/StartService` | `START_SERVICE=1` |

在发布到 Chocolatey 社区仓库之前，可在提权的 PowerShell 中基于本地签出的代码构建并安装：

```powershell
cd deploy\chocolatey
choco pack
choco install nelsar-axia --source . -y --params "'/LdapServer:dc01.corp.example.com /LdapBaseDn:DC=corp,DC=example,DC=com /StartService'"
```

与直接使用 MSI 相同，绑定密码不作为安装参数传入：请在安装后[完成配置](#完成配置)。`choco upgrade` 会用新版 MSI 覆盖旧版，而 `choco uninstall nelsar-axia` 则以与[卸载](#卸载)相同的方式移除它。

## 安装位置与内容

| 位置 | 内容 | 升级时 | 卸载时 |
| --- | --- | --- | --- |
| `%ProgramFiles%\Nelsar.Axia\` | API、随附的 .NET 运行时，以及位于 `wwwroot\` 的控制台 | 替换 | 移除 |
| `%ProgramData%\Nelsar.Axia\appsettings.json` | 所有设置，包括签名密钥与加密密钥 | 保留 | **保留** |
| `%ProgramData%\Nelsar.Axia\nelsar-axia.db` | SQLite 数据库（使用 SQLite 时） | 保留 | **保留** |
| `%ProgramData%\Nelsar.Axia\logs\` | 滚动 JSON 日志 | 保留 | **保留** |
| 服务 `NelsarAxia`（“Nelsar.Axia”） | 自动启动，失败时重启 | 替换 | 移除 |

该服务以其自身的虚拟账号 `NT SERVICE\NelsarAxia` 运行，而非 `LocalSystem`。它仅能写入 `%ProgramData%\Nelsar.Axia\`，无法写入其他任何位置。该文件夹对除 SYSTEM、Administrators 和该服务本身以外的所有账号关闭访问权限：`appsettings.json` 中保存着用于签发所有会话以及解密所有已存储绑定密码的密钥。

服务启动时使用参数 `--SettingsFile "%ProgramData%\Nelsar.Axia\appsettings.json"`。如[配置](configuration.md#how-configuration-is-read)所述，环境变量仍然会覆盖该文件中的设置。

## 安装

### 交互式安装

运行 MSI 并确认提权提示。安装程序没有图形向导：它会完成安装、生成包含新密钥的 `appsettings.json`，并使服务保持**停止**状态，因为此时尚未配置任何目录。随后请[完成配置](#完成配置)。

### 无人值守安装

```powershell
msiexec /i Nelsar.Axia-x.y.z-x64.msi /qn /l*v axia-install.log `
  LDAP_SERVER=dc01.corp.example.com `
  LDAP_BASEDN="DC=corp,DC=example,DC=com" `
  LDAP_USERNAME=svc-axia@corp.example.com `
  ADMIN_GROUP="CN=Axia-Admins,OU=Groups,DC=corp,DC=example,DC=com"
```

| 属性 | 写入的配置项 | 默认值 |
| --- | --- | --- |
| `PORT` | `Urls` = `http://+:PORT` | `8080` |
| `LDAP_SERVER` | `Ldap:Server` | — |
| `LDAP_BASEDN` | `Ldap:BaseDn` | — |
| `LDAP_USERNAME` | `Ldap:AdminUsername` | — |
| `ADMIN_GROUP` | `RoleMappings:GroupDns:Admin` | — |
| `DATABASE_PROVIDER` | `Database:Provider`（`Sqlite` 或 `PostgreSql`） | `Sqlite` |
| `START_SERVICE` | 设为 `1` 时在安装完成后启动服务 | 不启动 |

未指定的属性不会更改任何配置，因此在不带属性的情况下重新运行同一安装包或新版安装包，会保留现有设置不变。传入了值的属性则会替换对应设置。

**切勿在命令行中传入机密信息。** `msiexec` 会将其命令行写入日志，而安装日志的读取权限通常比配置文件更宽松。绑定密码以及 PostgreSQL 连接字符串应在安装后写入 `appsettings.json`——参见下一节。

退出代码为标准 MSI 代码：`0` 表示成功，`3010` 表示成功但需要重启（通常不会发生），`1603` 表示失败——`/l*v` 生成的日志会说明具体原因。

### 完成配置

以管理员身份启动编辑器并打开 `%ProgramData%\Nelsar.Axia\appsettings.json`，补充安装属性未覆盖的配置——至少需要填写绑定密码：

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

[配置参考](configuration.md)中的每一项设置都可以写入此文件。安装程序写入的键——`Jwt:Key`、`Encryption:Key`、数据库和日志路径以及 `Urls`——最好不要修改；参见[不应更改的配置](#不应更改的配置)。然后启动服务：

```powershell
Start-Service NelsarAxia
```

并打开 `http://<server>:8080/`。如果没有响应，请查看 `%ProgramData%\Nelsar.Axia\logs\` 中最新的日志文件以了解原因；大多数拒绝启动的情况列于[配置 → 阻止启动的情况](configuration.md#what-stops-startup)。

安装程序不会自动放行 Windows 防火墙。若需从其他计算机访问控制台：

```powershell
New-NetFirewallRule -DisplayName "Nelsar.Axia" -Direction Inbound -Protocol TCP -LocalPort 8080 -Action Allow
```

### HTTPS

该服务本身仅使用明文 HTTP。请将其置于能够终止 TLS 的反向代理之后——例如配备 Application Request Routing 的 IIS、nginx 或负载均衡器——并按照[生产环境部署](production.md)的说明在 `ReverseProxy:KnownProxies` 中配置该代理。或者也可以在配置文件中添加 `Kestrel:Endpoints` 节为 Kestrel 直接配置证书，并设置 `Https:RedirectToHttps`。

## 升级

以相同的方式用新版 MSI 覆盖安装旧版即可。安装程序会停止服务、替换二进制文件、更新 `appsettings.json`（补全缺失项，不修改已有项），然后重新启动服务。数据库迁移会在服务启动时自动执行。

请先阅读[变更日志](https://github.com/Nelsar/Axia/blob/main/CHANGELOG.md)：在 1.0 之前，次版本升级可能需要修改某些配置，对应条目中会注明具体要求。系统会拒绝用旧版本覆盖已安装的新版本。

## 卸载

通过*应用* / *程序和功能*卸载，或执行：

```powershell
msiexec /x Nelsar.Axia-x.y.z-x64.msi /qn
```

服务与 `%ProgramFiles%\Nelsar.Axia\` 会被移除。**`%ProgramData%\Nelsar.Axia\` 会保留**——密钥、数据库及其审计日志不应在卸载时被销毁。重新安装时会自动继续使用它们。若确定需要一并移除，请手动删除该文件夹。

## 通过软件目录部署

| | |
| --- | --- |
| 安装命令 | `msiexec /i Nelsar.Axia-x.y.z-x64.msi /qn` 及[相关属性](#无人值守安装) |
| 卸载命令 | `msiexec /x {ProductCode} /qn` |
| 检测方式 | MSI 产品代码，或 `UpgradeCode` `{79655DA3-9C1A-4CDE-B8EC-50CA96C5DEF3}` 配合版本号——产品代码随每个版本变化，而升级代码保持不变 |
| 安装上下文 | 系统（按计算机）；需要管理员权限 |
| 重启需求 | 无 |

**组策略**在分配 MSI 时不传递属性。服务安装后会处于停止状态且配置为空；请通过组策略首选项文件项或启动脚本将 `appsettings.json` 放置到位并启动服务，或者改用支持传递属性的部署工具。

**Intune**：将 MSI 添加为*业务线应用*，并在命令行参数中填入所需属性。Intune 会通过产品代码检测其安装状态。

**Configuration Manager**：创建 *Windows Installer (\*.msi file)* 部署类型，并使用上方的安装命令。

## 不应更改的配置

- **`Encryption:Key`。** 它用于解密通过控制台添加的所有目录的绑定密码。一旦更改或丢失，每个目录的密码都必须重新输入。请将其与数据库一同备份。
- **`Jwt:Key`。** 更改它是无害的——所有用户会被强制退出登录——但通常没有理由修改它。
- **服务账号。** 配置文件夹仅按 SID 向 `NT SERVICE\NelsarAxia` 开放访问；以其他任何账号运行该服务都将导致无法读取自身配置。

## 构建 MSI

参见[开发 → Windows 安装程序](development.md#the-windows-installer)。
