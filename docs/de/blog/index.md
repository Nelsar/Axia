---
title: Blog
parent: Deutsch
nav_order: 14
has_children: true
permalink: /de/blog/
lang: de
description: >-
  Hinweise zum Betrieb von Active Directory, Samba AD und OpenLDAP – Delegation, Verzeichnis-Interna
  und typische Fehler, die leicht passieren – von den Entwicklern von Nelsar.Axia.
---

# Blog

Hinweise zum Betrieb von Active Directory, Samba AD und OpenLDAP – Delegation, Verzeichnis-Interna
und typische Fehler, die leicht passieren – von den Entwicklern von [Nelsar.Axia](../index.md). Jeder
Beitrag steht für sich; Axia taucht nur dort auf, wo es die ehrliche Antwort ist.

- [So ermöglichen Sie dem Helpdesk das Zurücksetzen von Passwörtern in Active Directory ohne RSAT](helpdesk-reset-ad-password-without-rsat.md)
  – vier Wege, Passwort-Resets zu delegieren, und die eine Regel, die jeder einzelne davon einhalten muss.
- [Eine Weboberfläche für OpenLDAP: Die Optionen im Vergleich](openldap-web-interface-options.md)
  – phpLDAPadmin, LAM und die Dienstkonto-Tools, gruppiert danach, wer Berechtigungen durchsetzt.
- [Samba AD über den Browser verwalten](manage-samba-ad-from-the-browser.md)
  – die Web-Optionen für eine Samba-Domäne und die drei Samba-Besonderheiten, die jede davon richtig handhaben muss.
- [Ein Active-Directory-Passwort über LDAP setzen: unicodePwd vs. userPassword](set-ad-password-over-ldap-unicodepwd.md)
  – warum userPassword stillschweigend fehlschlägt, wie unicodePwd funktioniert und was die Fehler bedeuten.
- [Warum memberOf in OpenLDAP leer ist und wie Sie das beheben](openldap-memberof-empty.md)
  – das memberof-Overlay, die Fälle, in denen es dennoch falsch liegt, und die umgekehrte Suche, die immer funktioniert.
- [Der LDAP-Pass-Back-Angriff und wie Sie eine Webkonsole schützen](ldap-pass-back-attack.md)
  – wie ein gespeichertes Bind-Passwort durch Umleiten des Hosts gestohlen wird und die Regel, die das verhindert.
- [adminCount und SDProp: Warum Ihr neu ernannter Admin nicht geschützt ist](admincount-sdprop-admin-not-protected.md)
  – was adminCount wirklich bedeutet, auf welche drei Weisen es in die Irre führt und wie man den Schutz per SID auflöst.
- [LDAP-Authentifizierung richtig gemacht: die typischen Fallstricke](ldap-authentication-done-right.md)
  – Search-then-Bind, die Umgehung durch leere Passwörter, Autorisierung über Gruppen und wann OIDC genutzt werden sollte.
