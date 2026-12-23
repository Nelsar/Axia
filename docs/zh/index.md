---
title: 中文
nav_order: 22
has_children: true
permalink: /zh/
lang: zh
description: >-
  面向 Active Directory 和 OpenLDAP 的自托管 Web 控制台与 REST API：支持用户、组、组织单位和计算机账户管理，
  提供基于角色的访问控制、审计日志和批量账户配置。
---

# Nelsar.Axia — 面向 Active Directory 和 LDAP 的开源 Web 控制台与 REST API

**Nelsar.Axia** 是一个自托管的 Web 界面和 REST API，用于通过浏览器管理 **Active Directory**、
**Samba AD**、**OpenLDAP** 及其他 LDAP 目录：在一个实例中跨多个目录管理用户、组、组织单位（OU）
和计算机账户——并具备基于角色的访问控制、
审计日志和批量用户开通功能。

基于 .NET 10 (ASP.NET Core) 构建，控制台采用 React/TypeScript。基于 Apache 2.0 许可证发布。

[五分钟快速体验](#五分钟快速体验){: .btn .btn-primary .mr-2 }
[阅读文档](README.md){: .btn .mr-2 }
[博客](blog/index.md){: .btn .mr-2 }
[GitHub 源码](https://github.com/Nelsar/Axia){: .btn }

![用户界面：每个账户及其登录所用的角色](../screenshots/users.png)

## 适用人群

- **IT 管理员**：希望通过浏览器将日常目录管理工作（创建账户、重置属性、将人员添加到组）
  委派给服务台或 HR 人员，而无需向他们提供 RSAT、已加入域的 Windows 计算机
  或直接访问的 LDAP 客户端。
- **使用 OpenLDAP 或混合使用 AD 与 LDAP 的团队**：希望使用统一的控制台和统一的 API 来管理
  所有目录。
- **实现身份生命周期自动化的开发人员**：处理入职、离职、批量创建账户等流程，更倾向于调用
  文档完善的 REST API（OpenAPI/Swagger），而不是手动编写 LDAP 脚本。

## 核心功能

- **用户** — 搜索、读取、创建、更新、删除；按需查看原始目录属性；批量操作；
  支持音译与 LDAP 冲突预览的批量账户名模式生成器。
  请参阅[功能特性](features.md)。
- **组、组织单位、计算机账户** — 针对目录树的完整 CRUD 操作。
- **同时管理多个目录** — Active Directory 与 OpenLDAP 并行管理，支持通过 LDAPS 或
  StartTLS 连接，并支持故障转移主机。请参阅[目录](directories.md)。
- **角色映射** — 将目录组全局或按目录映射到应用程序角色，且任何人都无法对
  权限高于自己的账户执行操作。请参阅
  [访问控制](access-control.md)。
- **审计日志** — 记录每一次登录以及每一次更改目录或应用程序设置的尝试
  （无论允许还是拒绝），并记录操作人。
- **REST API** — 控制台的所有功能均提供完整文档和版本控制。请参阅 [REST API](api.md)。
- **九种界面语言**，包括采用镜像布局的阿拉伯语和希伯来语。

| | |
| --- | --- |
| ![模式生成器：将西里尔字母姓名音译为登录名并在目录中查重](../screenshots/generator.png) | ![审计日志：已执行的更改与被拒绝的尝试，并记录操作人](../screenshots/audit.png) |
| **模式生成器** — 将姓名音译为登录名，并逐一在目录中进行查重。 | **审计日志** — 更改记录与被拒绝的尝试，并附带操作人信息。 |
| ![角色映射：映射到控制台角色的目录组](../screenshots/role-mappings.png) | ![基准 DN 下的组及其成员](../screenshots/groups.png) |
| **角色映射** — 哪个目录组授予哪种角色。 | **组** — 目录中的组及其成员。 |

## 同类工具对比

| | Nelsar.Axia | ADUC / RSAT | phpLDAPadmin | Apache Directory Studio |
| --- | --- | --- | --- | --- |
| 在浏览器中运行 | 是 | 否 — Windows 桌面端 | 是 | 否 — 桌面端 |
| 用于自动化的 REST API | 是 | 否（PowerShell） | 否 | 否 |
| Active Directory 与 OpenLDAP | 均支持 | 仅支持 AD | 均支持 | 均支持 |
| 单实例管理多个目录 | 是 | 每次仅一个域 | 是 | 是 |
| 从目录组映射权限 | 是 | AD 委派 | 否 — 取决于绑定账户权限 | 否 |
| 变更审计日志 | 是 | Windows 事件日志 | 否 | 否 |
| 按命名模式批量创建 | 是 | 否 — csvde 或 PowerShell | LDIF 导入 | LDIF 导入 |
| 目录连接支持 LDAPS / StartTLS | 是 — 默认使用 LDAPS | 是 | 是 | 是 |

## 五分钟快速体验

在 Docker 中运行 API、控制台以及预置演示账户的 OpenLDAP。仅需配备 Compose v2 的 Docker，
无需其他依赖。

```bash
git clone https://github.com/Nelsar/Axia.git
cd Axia
docker compose up
```

该命令会拉取适用于 amd64 和 arm64 的已发布镜像。当 API 输出 `Now listening on` 日志后，打开 <http://localhost:8080> 并使用用户名 `admin.demo`
和密码 `Axia-Demo-1` 登录。其他演示账户以及连接您自有目录的两种运行方式，
请参阅[安装](installation.md)。在没有 Docker 的 Windows 服务器上，每个版本随附的
[Windows 安装程序](installation-windows.md)会将 API 和控制台作为系统服务安装。在向真实用户开放之前，请阅读
[生产环境部署](production.md)以及
[已知限制](https://github.com/Nelsar/Axia/blob/main/SECURITY.md#known-limitations)。
