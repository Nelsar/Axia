---
title: 文档
parent: 中文
nav_order: 1
permalink: /zh/documentation/
lang: zh
description: >-
  从何处着手以及 Nelsar.Axia 文档各页面涵盖的内容。
---

# Nelsar.Axia 文档

Nelsar.Axia 是一个自托管的 Web 控制台和 REST API，用于管理 Active Directory、OpenLDAP 及其他 LDAP 目录：用户、组、组织单位和计算机账户，支持从目录组映射角色、审计日志以及批量开通账户。

[README](https://github.com/Nelsar/Axia#readme) 是简短版本。本目录是完整版本：涵盖每一项功能、每一项配置，以及只有针对真实目录运行时才会涉及的细节。

## 从这里开始

| 如果您想…… | 请阅读 |
| --- | --- |
| 在五分钟内体验运行效果 | [安装 → 快速入门](installation.md#方式-1docker-快速入门) |
| 从源码连接您自己的目录运行 | [安装 → 从源码运行](installation.md#方式-2从源码连接您的目录) |
| 在本机上基于逼真的目录进行开发 | [本地测试目录](local-directory.md) |
| 作为服务安装在 Windows 上 | [Windows 安装程序](installation-windows.md) |
| 面向真实用户上线部署 | [生产环境部署](production.md) |

## 参考

| 页面 | 涵盖内容 |
| --- | --- |
| [概述](overview.md) | 应用程序的组成部分以及其余文档所使用的核心概念：目录、会话、角色、权限、条目 ID。 |
| [安装](installation.md) | 环境要求与依赖项，以及获取运行实例的三种方式。 |
| [Windows 安装程序](installation-windows.md) | MSI 安装包：无需 Docker 的 Windows 服务、无人值守安装、升级以及通过软件目录部署。 |
| [本地测试目录](local-directory.md) | 位于 `deploy/dev` 的开发用 OpenLDAP：模拟 AD 结构的域，包含约 1,500 个账户、约 2,000 台计算机和约 110 个组。 |
| [生产环境部署](production.md) | 容器镜像、密钥、反向代理与 TLS、绑定账号、持久化、升级以及检查清单。 |
| [配置参考](configuration.md) | 每一项配置、其默认值，以及会导致 API 拒绝启动的配置问题。 |
| [目录](directories.md) | Active Directory 与 OpenLDAP、连接安全、同时管理多个目录、故障转移，以及读取和写入的内容。 |
| [访问控制](access-control.md) | 角色、权限目录、角色映射、受保护的账户和组。 |
| [功能特性](features.md) | 用户、批量操作、登录名生成器、组、组织单位、计算机、审计日志、速率限制与控制台。 |
| [REST API](api.md) | 通用约定——认证、请求头、分页、错误处理——以及每个端点详情。 |
| [运维](operations.md) | 日志记录与日志转发、数据库与迁移、缓存、备份。 |
| [故障排除](troubleshooting.md) | 启动被拒、登录失败和列表异常及其原因。 |
| [开发](development.md) | 架构、构建、测试，以及测试所强制执行的约定。 |

## 仓库中的其他文档

- [SECURITY.md](https://github.com/Nelsar/Axia/blob/main/SECURITY.md) — 信任模型、已知限制，以及如何报告漏洞。部署前请务必阅读已知限制。
- [CONTRIBUTING.md](https://github.com/Nelsar/Axia/blob/main/CONTRIBUTING.md) — 如何在本地运行 CI 执行的检查，以及 Pull Request 需遵循的约定。
- [ROADMAP.md](https://github.com/Nelsar/Axia/blob/main/ROADMAP.md) — 已规划的功能，以及尚未完成的工作。
- [frontend/README.md](https://github.com/Nelsar/Axia/blob/main/frontend/README.md) — 控制台自身的结构说明。
