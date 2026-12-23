---
title: 为什么 OpenLDAP 中的 memberOf 为空，以及如何解决
parent: 博客
grand_parent: 中文
nav_order: 5
lang: zh
description: >-
  为什么 OpenLDAP 中的 memberOf 为空：memberof overlay、它仍然会出错的三种情况（回填、对象类、嵌套），以及无需该 overlay 即可工作的反向组查询。
---

# 为什么 OpenLDAP 中的 memberOf 为空，以及如何解决

你在 OpenLDAP 中查询一个用户，本以为能在 `memberOf` 中看到其所属的组，但该属性却不存在——或者为空，尽管该用户明明是某个组的成员。类似 `(memberOf=cn=admins,ou=groups,dc=example,dc=org)` 的过滤器也查不到任何人。这在 Active Directory 中开箱即用，在 OpenLDAP 中却并非如此。

原因其实很简单，却几乎让所有人踩过坑：**OpenLDAP 默认不维护 `memberOf`。** 成员关系存储在*组*上（由 `member` 指向用户），而不是存储在用户上。只有手动开启该功能，用户上才会生成反向引用。下文将介绍如何开启它，以及——更重要的是——为什么无论如何你都不应该依赖它。

## 为什么它为空

在 Active Directory 中，`memberOf` 是计算属性且始终存在。而在 OpenLDAP 中，组是一个 `groupOfNames`，其 `member` 属性列出了所属用户。除非加载了 **`memberof` overlay**（`slapo-memberof`），否则没有任何机制会把反向链接写入每个用户条目。默认安装不会加载它，因此 `memberOf` 根本不会被填充。

## 方案 1：启用 memberof overlay

在现代 `cn=config`（动态配置）环境中，加载该模块并将 overlay 附加到你的数据库。请将 `{1}mdb` 调整为你的实际数据库（可通过 `ldapsearch -Y EXTERNAL -H ldapi:/// -b cn=config olcDatabase` 查看）：

```ldif
# 加载模块（每台服务器只需一次）
dn: cn=module{0},cn=config
changetype: modify
add: olcModuleLoad
olcModuleLoad: memberof

# 将 overlay 附加到数据库
dn: olcOverlay=memberof,olcDatabase={1}mdb,cn=config
changetype: add
objectClass: olcOverlayConfig
objectClass: olcMemberOf
olcOverlay: memberof
olcMemberOfRefInt: TRUE
olcMemberOfGroupOC: groupOfNames
olcMemberOfMemberAD: member
olcMemberOfMemberOfAD: memberOf
```

使用 `ldapmodify -Y EXTERNAL -H ldapi:/// -f memberof.ldif` 应用该配置。

同时还要添加**引用完整性（`refint`）overlay**，这样在重命名或删除条目时，`memberOf`（以及 `member`）才能保持正确——如果没有它，删除用户后会留下悬空的 `member` 值：

```ldif
dn: cn=module{0},cn=config
changetype: modify
add: olcModuleLoad
olcModuleLoad: refint

dn: olcOverlay=refint,olcDatabase={1}mdb,cn=config
changetype: add
objectClass: olcOverlayConfig
objectClass: olcRefintConfig
olcOverlay: refint
olcRefintAttribute: memberof member manager owner
```

## 该 overlay 遗留的三个陷阱

开启它并不意味着万事大吉。在以下几种情况下，`memberOf` 返回的结果依然是错的：

1. **它不会回填历史数据。** 该 overlay 仅对加载*之后*发生的成员变更维护 `memberOf`。之前就已经在组里的用户不会获得该属性，直到其成员关系被重新写入。要为现有条目填充该属性，需要重新添加成员关系（移除并重新添加每个 `member`），或使用 `slapcat` / `slapadd` 重新导入数据库。
2. **它只监视一种对象类和一种属性。** 默认是 `groupOfNames` 与 `member`。如果你的组使用的是 **`groupOfUniqueNames`**（配合 `uniqueMember`）或 POSIX **`posixGroup`**（配合 `memberUid`），该 overlay 会忽略它们，这些成员关系对应的 `memberOf` 仍然为空。你可以将 `olcMemberOfGroupOC` / `olcMemberOfMemberAD` 指向另一种替代方案，但无法同时支持所有类型。
3. **它不会展开嵌套组。** `memberOf` 仅列出用户作为*直接*成员所在的组。如果用户所在的组本身又是另一个组的成员，用户并不会显示属于外层组。

在主从复制架构中还有第四点需要注意：应在发生写入的节点上运行该 overlay，让复制机制将生成的 `memberOf` 同步到副本节点，而不要在每个节点上各自独立配置。

## 方案 2（更稳健的做法）：完全不依赖 memberOf

如果你真正需要知道的是“这个用户属于哪些组”——无论是用于登录、权限检查还是应用程序——可靠的做法是**从组的一侧进行查询**，无论是否加载了 overlay、无论组使用哪种对象类，这种方式都适用。直接向目录查询同时满足以下三种成员形式、包含该用户的所有组：

```text
(|(&(objectClass=groupOfNames)(member=<userDN>))
  (&(objectClass=groupOfUniqueNames)(uniqueMember=<userDN>))
  (&(objectClass=posixGroup)(memberUid=<uid>)))
```

遵循以下几条规则可以确保该做法安全可靠：

- **对代入的 DN 进行转义。** 名称中可能包含括号或星号，如果不转义，会导致过滤器提前结束或被扩大匹配到其他人的组（RFC 4515 转义规则）。
- 与 overlay 一样，它返回的是**直接**成员关系；仅在确实需要时才由你自行展开嵌套组。
- 这会为每个用户增加一次额外查询，对于登录或权限检查来说完全没有问题，但不适合在一次操作中列出数千个用户的所属组。

在代码中应当优先采用这种做法，因为它没有服务端前置条件，也不会出现“是否有人忘了加载 overlay？”这类故障模式。静默拿到空组列表的应用，远比每次都发出正确查询的应用更糟糕。

## 如何验证

- 确认 overlay 是否已加载：`ldapsearch -Y EXTERNAL -H ldapi:/// -b cn=config "(olcOverlay=memberof)"`。
- 可靠地查看用户的组：使用用户的 DN 和 uid 运行上面的过滤器。
- 检查特定成员关系：`ldapsearch -b dc=example,dc=org "(&(objectClass=groupOfNames)(member=<userDN>))" dn`。

如果通过 overlay 方式查询不到结果，但反向查询却能查到，那就说明你踩中了上述三个陷阱之一——最常见的是未回填历史数据，或是对象类不匹配。

## 一次做对

[Nelsar.Axia](https://github.com/Nelsar/Axia)（本博客所属的项目）采用的就是这种反向查询方式：它会按全部三种形式搜索包含该账号的组，在目录确实提供 `memberOf` 时将其结果合并，并对 DN 进行转义。因此，无论是面对未加载任何 overlay 的默认 OpenLDAP、仅配置了 `groupOfNames` 的 OpenLDAP，还是 Active Directory，组成员关系及其关联的权限都能准确无误。

---

Nelsar.Axia 是一款面向 Active Directory、Samba AD 和 OpenLDAP 的开源（Apache-2.0）Web 界面。你可以[通过一条 Docker 命令试用它](../installation.md)，连接演示用的 OpenLDAP，直观体验无需 overlay 即可正确解析的组成员关系。
