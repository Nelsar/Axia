---
title: 概述
parent: 中文
nav_order: 2
lang: zh
description: Nelsar.Axia 的组成部分以及其余文档所使用的核心概念：目录、会话、角色、权限、条目 ID。
---

# 概述

本页说明 Nelsar.Axia 的组成部分，并定义其余文档所使用的术语。

## 组成部分

```
 browser ──► console (React, static files) ──► API (ASP.NET Core, :5063 / :8080) ──► directory (LDAP/LDAPS)
                                                  │
                                                  └──► PostgreSQL database (settings, audit log)
```

| 组件 | 说明 | 位置 |
| --- | --- | --- |
| **API** | `Nelsar.Axia.Api`，一个基于 .NET 10 的 ASP.NET Core 应用程序。所有操作都通过它进行，所有检查也由它完成。 | `Nelsar.Axia.*` 项目 |
| **控制台** | 一个单页 React + TypeScript 应用程序。除会话外不保存任何状态，也不执行任何权限强制校验；它是基于 API 的便捷操作界面。 | `frontend/` |
| **目录** | 您的 Active Directory、OpenLDAP 或其他 LDAP 服务器。账号、组、组织单位和计算机仅保存在这里。 | 由您自行提供 |
| **数据库** | PostgreSQL，或适用于单个小型实例的 SQLite。保存目录之外的数据：额外的目录连接、角色映射、角色权限、速率限制设置以及审计日志。首次启动时自动创建并执行迁移。 | PostgreSQL 服务器；或对于 SQLite，位于 API 旁边或卷中的文件 |

应用程序绝不会将目录对象复制到其数据库中。每次列表查询和每次查找都是实时的 LDAP 查询；每次更改都会直接写入目录。

## 核心概念

### 目录（提供程序）

*目录*是指一个 LDAP 服务器或一组故障转移服务器，配有基准 DN 和绑定账号。代码和 API 中将其称为*提供程序*（provider）。它有三个来源：

1. **默认目录**：配置中的 `Ldap` 节。该目录始终存在；未指定目录的请求将使用它。
2. **存储在数据库中的目录**：通过 `POST /api/v1/providers` 或控制台的*LDAP 提供程序*页面创建。其绑定密码使用 `Encryption:Key` 进行加密。
3. **在配置中声明的目录**：位于 `Ldap:Providers:{id}` 下，主要用于脚本化部署。

请求通过 `X-LDAP-Provider-Id` 请求头选择目录。参见[目录](directories.md)。

### 提供程序类型

API 与目录通信的方式：

- **`StandardLdap`**（默认值，且推荐使用）：通过 Novell LDAP 库使用标准 LDAP v3（RFC 4511）。可在任何操作系统上通过 LDAPS 或 StartTLS 与 Active Directory、OpenLDAP 和 eDirectory 配合使用。
- **`ActiveDirectory`**：使用 `System.DirectoryServices`。它仅在 Windows 上运行，API 在其他平台上会拒绝以此模式启动，且能管理的对象类型更少：组相关操作会返回 `501 Not Implemented`。即使连接 AD，也建议优先使用 `StandardLdap`。

### 会话

登录是使用用户自己的登录名和密码针对所选目录执行的一次 LDAP *绑定*（bind）。如果绑定成功，API 会签发一个 JWT Bearer 令牌。该令牌记录了：

- 证明了密码的目录条目（其 DN）；
- 所登录的目录。

之后的每个请求都会*以该目录中该条目的身份*执行。如果在 `X-LDAP-Provider-Id` 中指定了不同的目录，请求将被拒绝，而不会由另一个目录处理。

令牌的有效期为 `Jwt:ExpiresInMinutes`（默认为 60），且无法吊销。服务器端没有注销功能，也没有刷新令牌，但在目录中被禁用的账号会在 30 秒内失去其会话。参见 [SECURITY.md](https://github.com/Nelsar/Axia/blob/main/SECURITY.md#known-limitations)。

### 角色与权限

- **权限**是一项受保护的操作，例如 `users.create` 或 `groups.manage`。权限清单在代码中固定定义，共 17 项。参见[访问控制](access-control.md#权限)。
- **角色**是一组命名的权限集合：`Admin`、`UserCreator`、`UserEditor`、`UserDeleter`、`User`。角色集合是固定的；每个角色包含的权限均可编辑，唯有 `Admin` 除外，它始终拥有全部权限。
- **角色映射**将某个角色授予由 DN 指定的单个目录组的成员。

权限在每次请求时根据已登录条目当前的组成员身份实时计算（缓存 30 秒）。权限绝不会从令牌中读取，因此将某人从组中移除后，无需使其注销，半分钟内即可生效。

不属于任何已映射组的账号在登录时会获得 `User` 角色，该角色仅具有读取权限。

### 条目 ID

用户、组、组织单位和计算机在 API 中通过 `id`（GUID）进行寻址。该 ID 不会存储在任何地方，而是由条目自身派生（对于组、组织单位和计算机，则由 DN 派生），因此**当条目被重命名或移动时，该 ID 会发生变化**。在重命名后仍持有旧 ID 的客户端会收到 `404`，应重新获取列表。

### 审计日志

每次登录以及每次尝试更改目录或应用程序设置的操作都会写入审计日志：由谁执行、操作对象是什么、是否被允许以及何时发生，其中也包括被拒绝的尝试。参见[功能特性 → 审计日志](features.md#审计日志)。

## 代码结构

```
Nelsar.Axia.Domain          实体、值对象（DistinguishedName、Email）、纯服务
Nelsar.Axia.Application     作为 MediatR 命令/查询的用例；以管道行为（pipeline behaviours）实现校验、权限检查、审计和日志记录
Nelsar.Axia.Infrastructure  LDAP 提供程序、EF Core（PostgreSQL、SQLite）、加密、令牌、后台任务
Nelsar.Axia.Migrations.*    数据库架构迁移，每个数据库对应一个项目
Nelsar.Axia.Api             控制器、中间件、组合根（composition root）、可观测性
Nelsar.Axia.Contracts       各层共享的 DTO 与模块接口
Nelsar.Axia.Tests           xUnit 测试（单元测试、集成测试、架构测试）
frontend/                   控制台（React、TypeScript、Vite）
deploy/quickstart           Docker 快速入门挂载的内容：演示用 LDIF、密钥/证书生成器
deploy/dev                  用于开发的本地测试目录
```

权限检查在 Application 层中用例执行之前进行，而不是在控制器中。未通过检查就无法到达处理器，并且有专门的测试对每个受保护的用例断言这一点。参见[开发](development.md)。
