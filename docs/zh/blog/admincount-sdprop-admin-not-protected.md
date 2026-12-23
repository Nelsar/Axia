---
title: adminCount 与 SDProp：为什么新提升的管理员未受保护
parent: 博客
grand_parent: 中文
nav_order: 7
lang: zh
description: >-
  adminCount 和 SDProp 的实际作用、依赖 adminCount 导致管理员失去保护的三种情况（长达一小时的时间窗口、孤立值，以及 Samba 从不设置该属性），以及如何改为通过 SID 解析受保护组。
---

# adminCount 与 SDProp：为什么新提升的管理员未受保护

如果你管理过 Active Directory，一定见过 `adminCount` 属性：特权账号上该属性值为 `1`，其他所有人则没有该属性。人们很容易把它当作“这是管理员，请谨慎处理”的*唯一*标志——脚本用它来过滤，工具用它来判断谁受到保护。这种捷径存在三种失效模式，每一种都是实实在在的安全漏洞。本文将说明 `adminCount` 的真正含义、它在哪些地方会误导你，以及应该改用什么方法。

## 是什么设置了 adminCount

`adminCount` 并不是由管理员手动设置的，而是由 **SDProp**（Security Descriptor Propagator，安全描述符传播器）打上的标记——这是运行在持有 PDC 模拟主机（PDC emulator）角色的域控制器上的一个进程。SDProp 会读取一个特殊容器 **AdminSDHolder** 上的 ACL，并将其复制到**受保护组**（protected groups）的每一个成员上——包括 Domain Admins、Enterprise Admins、Schema Admins、Administrators、Account Operators、Backup Operators、Server Operators、Print Operators 等。对于每一个这样的账号，它会：

- 禁用权限继承，并用 AdminSDHolder 的 ACL 覆盖原有 ACL，以及
- 设置 `adminCount = 1`。

正是这一机制阻止了诸如“服务台可以在此 OU 中重置密码”之类的委派权限应用到 Domain Admin 上：SDProp 会不断用严格锁定的 ACL 重新覆盖特权账号。这很有用。但一旦任何工具把 `adminCount` 当作“该账号当前是否具有特权？”的可靠、实时答案，麻烦就开始了。

## 失效模式 1：长达一小时的时间窗口

SDProp 并非持续运行，默认情况下它**每 60 分钟**才运行一次。因此，当你把某个用户加入 Domain Admins 时，在长达一小时的时间内，该账号并*不会*被打上标记。在这段窗口期内：

- 他们的 `adminCount` 属性并不存在，并且
- 他们的 ACL 仍然保留着此前拥有的所有继承权限和委派权限。

任何通过读取 `adminCount` 来判断“这是不是受保护管理员？”的工具，在这一个小时内都会把一位新晋 Domain Admin 当作普通用户对待——从而允许任何拥有密码重置委派权限的人重置他们的密码。域中最危险的账号，恰恰在刚被创建时处于最缺乏保护的状态。

## 失效模式 2：adminCount 具有粘滞性，因此在相反方向上同样会撒谎

SDProp 只会设置 `adminCount = 1`，而**不会**清除它。即使你把某人从 Domain Admins 中移除，他的 `adminCount` 仍然保持为 `1`，权限继承也依然处于禁用状态，而且会永远如此——这就是所谓的**孤立的 adminCount**（orphaned adminCount）。

因此，这个属性既会带来假阴性，也会带来假阳性：

- 带有 `adminCount=1` 标记的账号可能早已不再是管理员，并且
- 它被破坏的权限继承会在几个月后悄无声息地引发“为什么这个用户没有获得该 OU 中其他人都能获得的权限？”之类的故障工单。

把 `adminCount=1` 等同于“当前具有特权”在两个方向上都是错误的：它既会漏掉新晋管理员，又会多算已卸任的旧管理员。

## 失效模式 3：Samba AD 根本不会设置它

如果你运行的是 **Samba AD**，情况会更糟。Samba 并不运行 SDProp，也从不会为域初始化之后创建的管理员打上 `adminCount` 标记（参见 [Samba bug 13954](https://bugzilla.samba.org/show_bug.cgi?id=13954)）。因此，在 Samba 上，以 `adminCount` 作为保护依据的工具*几乎保护不了任何人*：你的管理员根本不会被标记。原本一小时的窗口期在这里变成了永久性的漏洞。

## 正确做法：通过 SID 解析受保护组

可靠的问题不是“这个账号是否拥有 `adminCount=1`？”，而是“**这个账号现在是否属于某个受保护组？**”——这个答案必须直接向目录查询，而不是依赖一个未必已经被写入的属性。

- 通过**已知 SID**（well-known SID）而非名称来识别受保护组（组名不仅会随语言本地化，还可以被重命名）：Administrators 为 `S-1-5-32-544`，而域级组则通过 RID 识别——Domain Admins 为 `…-512`、Enterprise Admins 为 `…-519`、Schema Admins 为 `…-518`，依此类推。
- 按照**目录报告的完整链路**来解析成员关系：包括直接成员、嵌套在受保护组内的组，以及通过**主组**（primary group）成为成员的账号（如果某用户的主组是 Domain Admins，他在该组中不会有 `member` 条目——这种关系是通过 `primaryGroupID` 表示的）。

这样得到的答案是实时的，在成员被移除后也能立即准确反映，并且在 Windows AD 和 Samba AD 上表现完全一致，因为它询问的是目录当前真实的成员状态，而不是读取一个 SDProp 可能尚未写入的缓存。

## 检查你自己的目录

查找当前所有被打上标记的账号，以及其中的孤立账号：

```powershell
# 曾经被 SDProp 标记过的账号
Get-ADObject -LDAPFilter "(adminCount=1)" -Properties adminCount, memberOf

# 孤立账号：adminCount=1 但实际已不再属于任何受保护组
# （请核查这些账号——它们的权限继承已被禁用，可能需要修复）
```

使用原生 LDAP 查询：

```text
# 已标记的账号
(adminCount=1)

# 按 SID 查找 Domain Admins 成员，并递归解析嵌套组（AD 可扩展匹配）
(memberOf:1.2.840.113556.1.4.1941:=<DN of the protected group>)
```

匹配规则 `1.2.840.113556.1.4.1941`（LDAP_MATCHING_RULE_IN_CHAIN）是 AD 在单次查询中遍历嵌套成员关系链的方式——这才是实时的答案，而 `adminCount` 只是它的一个近似值。

## 一次做对

[Nelsar.Axia](https://github.com/Nelsar/Axia)（本博客所属的项目）并不信任 `adminCount`。它通过已知 SID 查找受保护组，并直接向目录查询以解析其中的成员（包括嵌套组和主组关系），因此新提升的管理员会立即受到保护，已被移除的管理员也不会产生误报，且这套逻辑在从不设置 `adminCount` 的 Samba AD 上同样适用。正是这一点确保了服务台角色无法重置管理员的密码；请参阅[它如何保护管理员](../access-control.md)以及 [Samba 相关细节](../directories.md#samba-ad)。

---

Nelsar.Axia 是一款面向 Active Directory、Samba AD 和 OpenLDAP 的开源（Apache-2.0）Web 界面。你可以[通过一条 Docker 命令体验它](../installation.md)，并亲自测试其中的管理员保护规则。
