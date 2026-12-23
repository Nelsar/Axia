---
title: Блог
parent: Русский
nav_order: 14
has_children: true
permalink: /ru/blog/
lang: ru
description: >-
  Заметки об эксплуатации Active Directory, Samba AD и OpenLDAP — делегирование, внутреннее
  устройство каталогов и ошибки, которые легко допустить — от создателей Nelsar.Axia.
---

# Блог

Заметки об эксплуатации Active Directory, Samba AD и OpenLDAP — делегирование, внутреннее
устройство каталогов и ошибки, которые легко допустить — от создателей [Nelsar.Axia](../index.md).
Каждая статья самостоятельна; Axia упоминается только там, где это честный ответ.

- [Как разрешить службе поддержки сбрасывать пароли в Active Directory без RSAT](helpdesk-reset-ad-password-without-rsat.md)
  — четыре способа делегировать сброс паролей и одно правило, которое обязан соблюдать каждый из них.
- [Веб-интерфейс для OpenLDAP: сравнение вариантов](openldap-web-interface-options.md)
  — phpLDAPadmin, LAM и инструменты с сервисной учётной записью, сгруппированные по тому, кто применяет права доступа.
- [Управление Samba AD из браузера](manage-samba-ad-from-the-browser.md)
  — веб-инструменты для домена Samba и три особенности Samba, которые каждый из них должен учитывать правильно.
- [Установка пароля в Active Directory по LDAP: unicodePwd против userPassword](set-ad-password-over-ldap-unicodepwd.md)
  — почему userPassword молча не срабатывает, как работает unicodePwd и что означают ошибки.
- [Почему атрибут memberOf пуст в OpenLDAP и как это исправить](openldap-memberof-empty.md)
  — оверлей memberof, случаи, в которых он всё равно ошибается, и обратный поиск, который работает всегда.
- [Атака LDAP pass-back и защита веб-консоли](ldap-pass-back-attack.md)
  — как сохранённый пароль учётной записи привязки похищают перенаправлением хоста и какое правило этому препятствует.
- [adminCount и SDProp: почему ваш новый администратор не защищён](admincount-sdprop-admin-not-protected.md)
  — что на самом деле означает adminCount, три способа, которыми он вводит в заблуждение, и определение защиты по SID.
- [Правильная аутентификация через LDAP: типичные ловушки](ldap-authentication-done-right.md)
  — схема search-then-bind, обход проверки при пустом пароле, авторизация по группам и когда стоит использовать OIDC.
