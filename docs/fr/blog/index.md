---
title: Blog
parent: Français
nav_order: 14
has_children: true
permalink: /fr/blog/
lang: fr
description: Notes sur l'administration d'Active Directory, Samba AD et OpenLDAP — délégation, fonctionnement interne des annuaires et erreurs faciles à commettre — par l'équipe qui développe Nelsar.Axia.
---

# Blog

Notes sur l'administration d'Active Directory, Samba AD et OpenLDAP — délégation, fonctionnement
interne des annuaires et erreurs faciles à commettre — par l'équipe qui développe
[Nelsar.Axia](../index.md). Chaque article est autonome ; Axia n'y apparaît que lorsque c'est la
réponse honnête.

- [Comment permettre au support technique de réinitialiser les mots de passe Active Directory sans RSAT](helpdesk-reset-ad-password-without-rsat.md)
  — quatre façons de déléguer la réinitialisation des mots de passe, et l'unique règle que chacune doit respecter.
- [Une interface web pour OpenLDAP : comparatif des options](openldap-web-interface-options.md)
  — phpLDAPadmin, LAM et les outils à compte de service, classés selon qui applique les permissions.
- [Gérer Samba AD depuis le navigateur](manage-samba-ad-from-the-browser.md)
  — les options web pour un domaine Samba, et les trois spécificités Samba que chacune doit gérer correctement.
- [Définir un mot de passe Active Directory via LDAP : unicodePwd vs userPassword](set-ad-password-over-ldap-unicodepwd.md)
  — pourquoi userPassword échoue silencieusement, comment fonctionne unicodePwd, et ce que signifient les erreurs.
- [Pourquoi memberOf est vide dans OpenLDAP, et comment y remédier](openldap-memberof-empty.md)
  — l'overlay memberof, les cas qu'il gère encore mal, et la recherche inversée qui fonctionne toujours.
- [L'attaque pass-back LDAP, et comment protéger une console web](ldap-pass-back-attack.md)
  — comment un mot de passe de liaison stocké est volé en redirigeant l'hôte, et la règle qui l'empêche.
- [adminCount et SDProp : pourquoi votre administrateur nouvellement promu n'est pas protégé](admincount-sdprop-admin-not-protected.md)
  — ce que signifie réellement adminCount, les trois façons dont il induit en erreur, et la résolution de la protection par SID.
- [Authentification LDAP dans les règles de l'art : les pièges courants](ldap-authentication-done-right.md)
  — search-then-bind, le contournement par mot de passe vide, l'autorisation à partir des groupes, et quand utiliser OIDC.
