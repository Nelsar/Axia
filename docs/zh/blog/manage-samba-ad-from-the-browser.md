---
title: 通过浏览器管理 Samba AD
parent: 博客
grand_parent: 中文
nav_order: 3
lang: zh
description: >-
  通过 Web UI 管理 Samba AD 域的方案——包括 samba-tool、RSAT 与各类 LDAP 工具——以及每个方案都必须正确处理的三个 Samba 特性，涵盖为什么在没有 SDProp 的情况下新晋管理员会失去保护。
---

# 通过浏览器管理 Samba AD

对于任何连接它的客户端而言，Samba Active Directory 域控制器的表现与 Active Directory 完全一致——相同的 schema、相同的 Kerberos、相同的 LDAP。这正是 Samba AD 的核心价值所在，同时也是从浏览器管理它会让人感到微妙别扭的原因：假设对象是 *Windows* AD 的工具大多能用，假设对象是 *OpenLDAP* 的工具大多不能用，此外还有几个 Samba 特有的细节会让所有人踩坑。

本指南介绍通过 Web UI 管理 Samba AD 域（用户、组、密码重置）的几种实际可行的方案，以及无论你选择哪种方案都会遇到的三个常见陷阱。

## 内置工具并非 Web 界面

Samba 自带的管理方式基于命令行和 Windows：

- **`samba-tool`** 直接运行在域控制器上。它功能完备且易于编写脚本——例如 `samba-tool user create`、`samba-tool group addmembers`、`samba-tool user setpassword`——但也正因如此，你绝不会想把它交给服务台（helpdesk）使用。
- **RSAT（Active Directory 用户和计算机，ADUC）**可以从已加域的 Windows 机器连接到 Samba DC，因为 Samba AD 使用相同的协议。权限委派可以通过 `samba-tool dsacl set` 或直接在 ADUC 中配置，与在 Windows 上如出一辙。它很好用——但它是一款 Windows 桌面工具，这意味着服务台必须配备一台已加域的 Windows 机器，而这往往正是选择在 Linux 上部署 Samba 的团队最想避免的事情。

这两者都不是浏览器工具。想要获得 Web UI，你需要借助 LDAP 工具或专门的管理应用——而到了这一步，Samba 的特性就开始发挥影响了。

## 面向 Samba AD 的 LDAP Web 工具

像 phpLDAPadmin 或 LDAP Account Manager 这样的 Web 工具可以通过 LDAP 指向 Samba DC，但 Samba AD **遵循的是 AD 的结构，而非 OpenLDAP 的结构**，因此 OpenLDAP 的默认做法无法直接套用。有三件事最容易让人栽跟头——而且这也是任何工具（包括你自己编写的工具）都必须处理正确的三个要点：

1. **必须通过 TLS 连接。** Samba 默认拒绝通过明文 LDAP 进行简单绑定（`ldap server require strong auth = yes`）。因此工具必须使用 **LDAPS 或 StartTLS**，并且必须信任 Samba 的证书——在全新安装时，该证书是在首次启动时生成的自签名证书，且仅对服务器自身的主机名有效。请使用该精确主机名连接并信任其 `ca.pem`，或者为 Samba 配置由你自己的 CA 签发的证书。
2. **密码不是普通属性。** 与 Windows AD 一样，设置 Samba AD 密码需要通过加密连接写入 `unicodePwd`，而不是写入 `userPassword`。按照 OpenLDAP 习惯写入 `userPassword` 的工具表面上会显示成功，但实际上什么也没改变。此外，重置密码后旧密码也不会立即失效：Samba 会继续在 `old password allowed period` 分钟内（默认为 60 分钟）接受上一个密码。
3. **账号状态保存在 `userAccountControl` 中**，即 AD 的位掩码字段，而不是 OpenLDAP 的 `ppolicy` 属性。禁用或启用账号意味着翻转其中的对应标志位。

phpLDAPadmin 会原原本本地把目录树展示给你，包括各种细节和陷阱；LAM 虽然支持 Samba，但它在 OpenLDAP 环境下才最得心应手。两者都能用——只是需要你自己来承担那些针对 AD 的繁琐维护工作。

## Samba 特有的管理员保护陷阱

这一点值得单独成节，因为它是一个实打实的安全漏洞，而且几乎没有任何工具会提醒你。

在 Windows AD 中，名为 **SDProp** 的后台进程大约每小时运行一次，为 Domain Admins 及其他受保护组的成员打上 `adminCount=1` 标记。许多工具直接以这个标记作为“这是受保护的管理员，禁止服务台操作”的判断依据。

**Samba 从不运行 SDProp。** 在域初始化（provision）之后创建的管理员永远不会被加上这个标记（[Samba bug 13954](https://bugzilla.samba.org/show_bug.cgi?id=13954)）。因此，任何依赖 `adminCount` 来实施保护的工具都会把你新晋升的管理员当作普通用户对待——任何拥有重置密码权限的人都可以重置他们的密码。

正确的解决方式（且必须由工具代你完成）是不再信任 `adminCount`，而是**通过众所周知的 SID（well-known SID）**解析受保护的组，并沿着目录本身报告的组成员关系链遍历。如果你正在评估任何用于 Samba AD 的 Web 工具，请务必做这样一个测试：新建一名管理员，然后尝试用服务台级别的账号去重置该管理员的密码。如果操作成功了，就说明该工具依赖了一个 Samba 从未写入过的标记。

## 跨目录 Web 工具的适用场景

如果你希望拥有一个无需 Windows 机器即可使用的浏览器界面，能够替你妥善处理上述三个陷阱，并且能用同一套角色体系同时管理 Samba AD、Windows AD *和* OpenLDAP，这正是像 [Nelsar.Axia](https://github.com/Nelsar/Axia)（本博客所属的项目）这类管理应用的定位所在。它将 Samba DC 视为 Active Directory，通过 LDAPS 连接，写入 `unicodePwd`，并通过 SID 而非 `adminCount` 查找受保护组——而且它的 CI 在每次代码变更时都会针对真实的 Samba 4.22 域控制器运行测试，确保这些假设经过实际验证。

这种架构的权衡也符合此类工具的典型特征：它使用服务账号进行绑定并由自身强制执行权限控制，因此你获得了基于组的角色、审计日志和 API，但保护管理员账号安全的职责也从目录本身转移到了应用程序。想了解更多背景信息，请参阅[如何安全地委派密码重置权限](helpdesk-reset-ad-password-without-rsat.md)和[OpenLDAP 的 Web 界面方案对比](openldap-web-interface-options.md)。

## 横向对比

| | 浏览器访问 | 无需 Windows 机器 | 自动处理 unicodePwd / TLS | 在无 SDProp 时保护新管理员 |
| --- | --- | --- | --- | --- |
| `samba-tool` | 否（DC 上的 CLI） | 是 | 不适用 | 需自行编写脚本 |
| RSAT / ADUC | 否（Windows 桌面端） | 否 | 是 | 是（Windows 端），Samba 原生机制不适用 |
| phpLDAPadmin / LAM | 是 | 是 | 需手动处理 | 否，除非自行实现检查 |
| 跨目录管理工具 | 是 | 是 | 是 | 仅当通过 SID 解析受保护组时才成立 |

## 如何选择

- **在 DC 上编写脚本与实现自动化：** `samba-tool`。
- **你已经在使用已加域的 Windows，且习惯使用 ADUC：** RSAT 可以原封不动地用于 Samba AD。
- **你希望通过浏览器管理、不想依赖 Windows，尤其是同时还运行着 Windows AD 或 OpenLDAP：** 选择跨目录 Web 工具——但在放心地将密码重置权限交给它之前，请务必验证它是否支持写入 `unicodePwd` 以及通过 SID 保护管理员。

---

Nelsar.Axia 是一个面向 Active Directory、Samba AD 和 OpenLDAP 的开源（Apache-2.0）Web 界面。你可以[通过一条 Docker 命令试用](../installation.md)，或阅读[它在各类目录中读取与写入的内容](../directories.md)，其中也包含 Samba 的特有细节。
