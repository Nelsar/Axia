---
title: Blog
parent: Español
nav_order: 14
has_children: true
permalink: /es/blog/
lang: es
description: >-
  Notas sobre cómo operar Active Directory, Samba AD y OpenLDAP —delegación, funcionamiento interno
  del directorio y los errores fáciles de cometer— por parte de quienes desarrollan Nelsar.Axia.
---

# Blog

Notas sobre cómo operar Active Directory, Samba AD y OpenLDAP —delegación, funcionamiento interno
del directorio y los errores fáciles de cometer— por parte de quienes desarrollan
[Nelsar.Axia](../index.md). Cada artículo es independiente; Axia aparece solo donde es la
respuesta honesta.

- [Cómo permitir que el soporte técnico restablezca contraseñas de Active Directory sin RSAT](helpdesk-reset-ad-password-without-rsat.md)
  — cuatro formas de delegar el restablecimiento de contraseñas y la única regla que todas deben cumplir.
- [Una interfaz web para OpenLDAP: comparativa de opciones](openldap-web-interface-options.md)
  — phpLDAPadmin, LAM y las herramientas con cuenta de servicio, agrupadas según quién aplica los permisos.
- [Administrar Samba AD desde el navegador](manage-samba-ad-from-the-browser.md)
  — las opciones web para un dominio Samba y las tres particularidades de Samba que cada una debe resolver bien.
- [Establecer una contraseña de Active Directory por LDAP: unicodePwd frente a userPassword](set-ad-password-over-ldap-unicodepwd.md)
  — por qué userPassword falla silenciosamente, cómo funciona unicodePwd y qué significan los errores.
- [Por qué memberOf está vacío en OpenLDAP y cómo solucionarlo](openldap-memberof-empty.md)
  — el overlay memberof, los casos en los que sigue fallando y la búsqueda inversa que siempre funciona.
- [El ataque LDAP pass-back y cómo defender una consola web](ldap-pass-back-attack.md)
  — cómo se roba una contraseña de bind almacenada redirigiendo el host y la regla que lo detiene.
- [adminCount y SDProp: por qué su administrador recién ascendido no está protegido](admincount-sdprop-admin-not-protected.md)
  — qué significa realmente adminCount, las tres formas en que induce a error y cómo resolver la protección por SID.
- [Autenticación LDAP bien hecha: las trampas en las que se suele caer](ldap-authentication-done-right.md)
  — búsqueda y posterior bind (search-then-bind), la omisión con contraseña vacía, autorización desde grupos y cuándo usar OIDC.
