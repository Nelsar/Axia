---
title: "adminCount et SDProp : pourquoi votre administrateur nouvellement promu n'est pas protégé"
parent: Blog
grand_parent: Français
nav_order: 7
lang: fr
description: >-
  Ce que font réellement adminCount et SDProp, les trois façons dont s'appuyer sur adminCount
  laisse les administrateurs sans protection (le délai horaire, les valeurs orphelines et l'absence
  de marquage sous Samba), et comment résoudre les groupes protégés par SID à la place.
---

# adminCount et SDProp : pourquoi votre administrateur nouvellement promu n'est pas protégé

Si vous administrez Active Directory, vous avez déjà rencontré l'attribut `adminCount` : `1` sur
vos comptes privilégiés, absent sur tous les autres. Il est tentant de le considérer comme *le*
marqueur indiquant « ceci est un administrateur, à manipuler avec précaution » — des scripts
filtrent dessus, des outils l'utilisent pour décider qui est protégé. Ce raccourci présente trois
modes de défaillance, et chacun constitue une véritable faille de sécurité. Voici ce que signifie
réellement `adminCount`, dans quels cas il vous induit en erreur et quoi utiliser à la place.

## Qu'est-ce qui définit adminCount

`adminCount` n'est pas un attribut que vous définissez vous-même. Il est appliqué par **SDProp**
(le *Security Descriptor Propagator*), un processus exécuté sur le contrôleur de domaine détenant
le rôle d'émulateur PDC. SDProp récupère l'ACL d'un conteneur spécial, **AdminSDHolder**, et la
copie sur chaque membre des **groupes protégés** — Domain Admins, Enterprise Admins, Schema Admins,
Administrators, Account Operators, Backup Operators, Server Operators, Print Operators, et quelques
autres. Sur chacun de ces comptes, il :

- désactive l'héritage et remplace l'ACL par celle d'AdminSDHolder, et
- définit `adminCount = 1`.

C'est ce qui empêche une permission déléguée du type « le support technique peut réinitialiser les
mots de passe dans cette UO » de s'appliquer à un membre de Domain Admins : SDProp réapplique sans
cesse une ACL verrouillée sur les comptes privilégiés. Pratique. Les problèmes commencent lorsqu'un
outil traite `adminCount` comme une réponse fiable et en temps réel à la question « ce compte
est-il privilégié ? ».

## Défaillance 1 : un délai pouvant atteindre une heure

SDProp ne s'exécute pas en continu. Par défaut, il s'exécute **toutes les 60 minutes**. Ainsi,
lorsque vous ajoutez une personne à Domain Admins, elle n'est *pas* marquée pendant une durée
pouvant atteindre une heure. Durant cet intervalle :

- son attribut `adminCount` est absent, et
- son ACL conserve toutes les permissions héritées et déléguées qu'elle possédait déjà.

Tout outil qui répond à la question « s'agit-il d'un administrateur protégé ? » en lisant
`adminCount` traitera un tout nouveau membre de Domain Admins comme un utilisateur ordinaire pendant
cette heure — et laissera toute personne disposant d'une délégation de réinitialisation de mot de
passe réinitialiser le sien. Le compte le plus sensible du domaine devient le moins protégé au
moment précis où il vient d'être créé.

## Défaillance 2 : adminCount est persistant, il ment donc aussi dans l'autre sens

SDProp définit `adminCount = 1`. Il ne le **supprime pas**. Retirez un utilisateur de Domain Admins
et son `adminCount` reste à `1`, tout comme son héritage reste désactivé, indéfiniment — c'est un
**adminCount orphelin**.

L'attribut génère donc autant de faux positifs que de faux négatifs :

- un compte marqué `adminCount=1` peut ne plus être administrateur du tout, et
- son héritage rompu provoque discrètement, des mois plus tard, des tickets du type « pourquoi cet
  utilisateur ne reçoit-il pas les permissions qu'ont tous les autres membres de l'UO ? ».

Considérer `adminCount=1` comme « actuellement privilégié » est faux dans les deux sens : cela
manque les nouveaux administrateurs et compte à tort les anciens.

## Défaillance 3 : Samba AD ne le définit jamais

Si vous utilisez **Samba AD**, la situation empire. Samba n'exécute pas SDProp et n'applique
jamais `adminCount` sur un administrateur créé après le provisionnement du domaine
([bogue Samba 13954](https://bugzilla.samba.org/show_bug.cgi?id=13954)). Ainsi, sur Samba, un
outil qui fonde sa protection sur `adminCount` ne protège *presque personne* : vos administrateurs
ne sont tout simplement jamais marqués. Le délai d'une heure devient permanent.

## La bonne approche : résoudre les groupes protégés par SID

La bonne question n'est pas « ce compte a-t-il `adminCount=1` ? ». C'est « **ce compte est-il
membre d'un groupe protégé en ce moment même ?** » — en interrogeant directement l'annuaire, et non
un attribut qu'il a peut-être ou non appliqué.

- Identifiez les groupes protégés par leur **SID connu** (*well-known SID*), et non par leur nom
  (les noms sont localisés et peuvent être renommés) : Administrators `S-1-5-32-544`, et les
  groupes de domaine par leur RID — Domain Admins `…-512`, Enterprise Admins `…-519`, Schema
  Admins `…-518`, etc.
- Résolvez l'appartenance à travers **toute la chaîne renvoyée par l'annuaire** : membres directs,
  groupes imbriqués dans des groupes protégés et membres par **groupe principal** (un utilisateur
  dont le groupe principal est Domain Admins n'apparaît dans aucun attribut `member` — cela
  s'exprime via `primaryGroupID`).

Cette réponse est à jour en temps réel, exacte après un retrait, et fonctionne à l'identique sous
Windows AD et Samba AD, car elle demande à l'annuaire ce qui est vrai maintenant au lieu de lire
un cache que SDProp n'a peut-être pas encore écrit.

## Vérifier votre propre annuaire

Recherchez tous les comptes actuellement marqués, ainsi que les orphelins parmi eux :

```powershell
# Comptes marqués par SDProp à un moment donné
Get-ADObject -LDAPFilter "(adminCount=1)" -Properties adminCount, memberOf

# Orphelins : adminCount=1 mais le compte ne fait en réalité plus partie d'un groupe protégé
# (passez-les en revue — leur héritage est désactivé et peut nécessiter une correction)
```

En LDAP brut :

```text
# Comptes marqués
(adminCount=1)

# Membres de Domain Admins par SID, résolus via l'imbrication (correspondance extensible AD)
(memberOf:1.2.840.113556.1.4.1941:=<DN of the protected group>)
```

La règle de correspondance `1.2.840.113556.1.4.1941` (LDAP_MATCHING_RULE_IN_CHAIN) est le moyen
utilisé par AD pour parcourir la chaîne d'appartenance imbriquée en une seule requête — la réponse
en temps réel dont `adminCount` n'est qu'une approximation.

## Le faire une bonne fois pour toutes

[Nelsar.Axia](https://github.com/Nelsar/Axia) (le projet auquel appartient ce blog) ne fait pas
confiance à `adminCount`. Il identifie les groupes protégés par leur SID connu et résout leurs
membres — y compris par imbrication et par groupe principal — en interrogeant l'annuaire, de sorte
qu'un administrateur fraîchement promu est protégé immédiatement, qu'un administrateur retiré ne
constitue pas un faux positif, et que la même logique s'applique sur Samba AD où `adminCount` n'est
jamais défini. C'est ce qui lui permet de garantir qu'un rôle de support technique ne peut pas
réinitialiser le mot de passe d'un administrateur ; consultez [la façon dont il protège les
administrateurs](../access-control.md) et [les spécificités de Samba](../directories.md#samba-ad).

---

Nelsar.Axia est une interface web open source (Apache-2.0) pour Active Directory, Samba AD et
OpenLDAP. Vous pouvez [l'essayer avec une seule commande Docker](../installation.md) et tester par
vous-même la règle de protection des administrateurs.
