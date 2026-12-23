---
title: 博客
parent: 中文
nav_order: 14
has_children: true
permalink: /zh/blog/
lang: zh
description: >-
  来自 Nelsar.Axia 开发团队关于运行 Active Directory、Samba AD 和 OpenLDAP 的笔记——涵盖权限委派、目录内部机制以及容易犯的错误。
---

# 博客

来自 [Nelsar.Axia](../index.md) 开发团队关于运行 Active Directory、Samba AD 和 OpenLDAP 的笔记——涵盖权限委派、目录内部机制以及容易犯的错误。每篇文章都可以独立阅读；Axia 仅在确实是合适方案时才会提及。

- [如何在不使用 RSAT 的情况下让服务台重置 Active Directory 密码](helpdesk-reset-ad-password-without-rsat.md)
  ——委派密码重置权限的四种方式，以及每种方式都必须遵守的一条规则。
- [OpenLDAP 的 Web 界面方案对比](openldap-web-interface-options.md)
  ——phpLDAPadmin、LAM 与服务账号类工具，按权限执行主体分类。
- [通过浏览器管理 Samba AD](manage-samba-ad-from-the-browser.md)
  ——面向 Samba 域的 Web 方案，以及每个方案都必须正确处理的三个 Samba 特性。
- [通过 LDAP 设置 Active Directory 密码：unicodePwd 与 userPassword](set-ad-password-over-ldap-unicodepwd.md)
  ——为什么 userPassword 会静默失败、unicodePwd 的工作原理，以及常见错误的含义。
- [为什么 OpenLDAP 中的 memberOf 为空，以及如何解决](openldap-memberof-empty.md)
  ——memberof overlay、它仍然会出错的场景，以及始终有效的反向查询方法。
- [LDAP 回传攻击，以及如何防御 Web 控制台](ldap-pass-back-attack.md)
  ——攻击者如何通过重新指向主机窃取已存储的绑定密码，以及阻断该攻击的规则。
- [adminCount 与 SDProp：为什么新提升的管理员未受保护](admincount-sdprop-admin-not-protected.md)
  ——adminCount 的真实含义、它产生误导的三种情况，以及如何通过 SID 解析保护状态。
- [正确实现 LDAP 身份验证：常见的陷阱与应对](ldap-authentication-done-right.md)
  ——先搜索后绑定（search-then-bind）、空密码绕过、基于组的授权，以及何时应使用 OIDC。
