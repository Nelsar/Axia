---
title: 通过 LDAP 设置 Active Directory 密码：unicodePwd 与 userPassword
parent: 博客
grand_parent: 中文
nav_order: 4
lang: zh
description: >-
  通过 LDAP 设置 Active Directory 密码：为何 userPassword 会存储明文且不会生效，unicodePwd 如何工作（带引号、UTF-16LE、基于 TLS），以及 unwillingToPerform 和 constraintViolation 的含义。
---

# 通过 LDAP 设置 Active Directory 密码：unicodePwd 与 userPassword

你通过 LDAP 向用户的 `userPassword` 属性写入了新密码，服务器也返回了成功。但用户仍然只能用*旧*密码登录，而新密码则以明文形式存放在目录中。或者，你尝试修改 `unicodePwd`，却只收到 `unwillingToPerform` 或 `constraintViolation` 错误，没有任何解释。

这是针对 Active Directory 通过 LDAP 修改密码时最常见的错误之一。简而言之：**AD 不会通过 `userPassword` 设置密码，而是使用 `unicodePwd`，并且必须采用特定的编码格式，且仅限通过加密连接传输。** 下面将完整说明其中的原理，以及各个错误产生的原因。

## 为什么 `userPassword` 无法更改 AD 密码

在 OpenLDAP 中，`userPassword` 就是*标准*的密码属性，写入它（配合哈希策略）即可设置账号密码。开发者很容易把这个习惯直接带到 Active Directory 中，结果却悄悄做错了事。

在 AD 中，`userPassword` 默认只是一个**普通的字符串属性**。除非域的 `dSHeuristics` 启用了 `fUserPwdSupport`，否则写入该属性：

- **不会**更改账号用于登录的密码，而且
- 会把新值以**明文**存储在对象上，任何有权读取该属性的人都能看到。

于是写入看似“成功”了，登录密码却毫无变化，同时你还在目录里泄露了一个密码。这可谓两头落空的最坏结果，而且没有任何错误提示。

## 正确的做法：`unicodePwd`

Active Directory 通过 **`unicodePwd`** 属性来设置密码，它对两件事要求极为严格：编码格式和连接方式。

**编码格式。** 属性值必须是**用双引号包裹**的密码，然后编码为 **UTF-16LE**（小端序）。在 .NET 中对应的就是 `Encoding.Unicode`：

```csharp
// 管理员重置：一次对 unicodePwd 执行 REPLACE 的 MODIFY 操作。
byte[] value = Encoding.Unicode.GetBytes($"\"{password}\"");
// e.g. new DirectoryAttributeModification {
//   Name = "unicodePwd",
//   Operation = DirectoryAttributeOperation.Replace,
//   [ value ] }
```

双引号是属性值本身的一部分，而不是语法符号——漏掉引号，AD 就会拒绝该请求。编码必须是 UTF-16LE，UTF-8 是不行的。

**连接方式。** AD **仅接受通过加密通道**（即 LDAPS 或带 StartTLS 的 LDAP）修改 `unicodePwd`。如果通过明文 LDAP 连接发送，AD 会返回 `unwillingToPerform` 且不做任何更改。这是有意为之的设计：密码是在修改请求中通过网络传输的，因此 AD 拒绝以明文方式传递它。

**管理员重置与用户自助修改。** 有两种操作形式：

- **管理员重置他人密码**：针对 `unicodePwd` 发送单个 `REPLACE` 操作，值为带引号的新密码。
- **用户自行修改密码**：发送一条包含两个操作的 MODIFY 请求——对带引号的旧密码执行 `DELETE`，再对带引号的新密码执行 `ADD`。这能证明用户确实知道当前密码，同时也会受最短密码使用期限（minimum-password-age）策略的约束，而管理员重置则会绕过该限制。

## OpenLDAP 的不同之处：Password Modify 扩展操作

如果你的代码需要同时对接 AD 和 OpenLDAP，请注意 OpenLDAP 的正确做法根本**不是**直接写入属性，而是使用 **Password Modify 扩展操作**（RFC 3062）：你向服务器发起设置密码的请求，由服务器根据自身策略进行哈希并存储。如果在没有启用哈希 overlay 的情况下直接在 OpenLDAP 中写入 `userPassword`，密码就会未经哈希直接保存——这只是从另一端掉进了同样的明文陷阱。

因此，“通过 LDAP 设置密码”有两种正确的实现方式，需要根据目录类型来选择。

## 如何判断当前连接的是哪种目录

不要靠配置去猜——直接向服务器查询。读取 **root DSE**：

- Active Directory 会在 `supportedCapabilities` 中通告能力 OID **`1.2.840.113556.1.4.800`**。如果存在该 OID，就使用 `unicodePwd`。
- 支持 Password Modify 的服务器会在 `supportedExtension` 中列出 **`1.3.6.1.4.1.4203.1.11.1`**。如果存在该 OID（且没有上述 AD 能力），就使用该扩展操作。

如果两者都不存在，切勿回退到写入 `userPassword`——那样会写入明文。宁可明确报错失败，也不要以明文形式存储密码。

## 常见错误及其含义

| LDAP 结果 | 错误码 | 通常含义 |
| --- | --- | --- |
| `unwillingToPerform` | 53 | 你通过明文连接发送了 `unicodePwd`。请改用 LDAPS 或 StartTLS。 |
| `constraintViolation` | 19 | 密码违反了密码策略：长度太短、复杂度不够、在历史密码中，或未达到最短密码使用期限。应向用户明确提示“密码被拒绝”，而不是笼统的“目录错误”。 |
| 返回成功，但登录密码未变 | — | 你在 AD 上写入了 `userPassword`。请改用 `unicodePwd`。 |
| `insufficientAccessRights` | 50 | 绑定账号无权重置该用户的密码。在重置场景下，这属于 ACL/委派权限问题。 |

好用的工具会把 `constraintViolation` 转换为类似 HTTP 400 的“该密码不符合要求”提示，而不是模糊的失败报错，因为这是用户输入问题，而非系统故障。

## 一次性正确实现

这种细节最值得在接口背后一次写对，而不必在每个调用方里反复重踩一遍。[Nelsar.Axia](https://github.com/Nelsar/Axia)（本博客所属的项目）正是如此处理的：它会根据 root DSE 自动判断使用 `unicodePwd` 还是 Password Modify，通过加密连接发送带双引号的 UTF-16LE 编码值；如果两种能力都不具备，则直接拒绝写入密码；并将 `constraintViolation` 映射为清晰的“密码被拒绝”提示。由此，同一套密码重置流程无需调用方感知底层目录类型，即可同时适配 Windows AD、Samba AD 和 OpenLDAP——详见[Axia 在各类目录中读取与写入的内容](../directories.md)。

---

Nelsar.Axia 是一款开源（Apache-2.0 协议）的 Web 界面工具，支持 Active Directory、Samba AD 和 OpenLDAP。你可以[用一条 Docker 命令快速试用](../installation.md)，亲眼看看密码重置是如何正确落地的。
