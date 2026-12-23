---
title: "Authentification LDAP dans les règles de l'art : les pièges courants"
parent: Blog
grand_parent: Français
nav_order: 8
lang: fr
description: >-
  Les pièges de l'authentification des utilisateurs auprès d'Active Directory et de LDAP —
  search-then-bind, contournement par mot de passe vide, TLS, autorisation par groupes,
  revérification de session et limitation contre la force brute — et quand utiliser OIDC à la place.
---

# Authentification LDAP dans les règles de l'art : les pièges courants

Authentifier des utilisateurs auprès d'Active Directory ou de LDAP semble être un problème résolu :
on effectue une liaison (bind) avec leur nom d'utilisateur et leur mot de passe, et c'est réglé. Le
problème est effectivement résolu, mais il existe environ une demi-douzaine de façons de mal
l'implémenter subtilement, dont deux constituent de véritables contournements d'authentification.
Voici la liste de ces pièges, tirée de la conception de la connexion d'une console d'annuaire qui
se doit d'être fiable à chaque fois.

## Piège 1 : construire le DN au lieu de le rechercher

Le raccourci tentant consiste à transformer directement l'identifiant de connexion en DN —
`uid=<login>,ou=people,dc=example,dc=org` — puis à effectuer le bind avec celui-ci. Cela cesse de
fonctionner dès que les utilisateurs sont répartis dans plusieurs OU, et cela couple votre
application à l'arborescence de l'annuaire.

Le bon modèle est le **search-then-bind** (rechercher puis lier) :

1. Effectuez un bind avec un **compte de service** à faibles privilèges et **recherchez**
   l'utilisateur à partir de son identifiant, avec un filtre configuré tel que
   `(&(objectClass=person)(uid={0}))` (ou `sAMAccountName` sous AD).
2. Récupérez le **DN** de l'unique résultat et **effectuez un nouveau bind** sous ce DN avec le mot
   de passe de l'utilisateur.

C'est la recherche qui associe un identifiant saisi par un humain à l'entrée réelle, quel que soit
son emplacement. Deux garde-fous s'imposent sur le filtre : il doit renvoyer **exactement une**
entrée (zéro ou plusieurs → refuser), et l'identifiant injecté doit être **échappé** (RFC 4515) afin
qu'un `*` ou une `(` ne puisse pas transformer le filtre en « correspondre à n'importe qui ».

## Piège 2 : le mot de passe vide qui connecte tout le monde

Celui-ci est un contournement d'authentification, et il est facile à laisser passer en production.

En LDAP, une requête bind contenant un DN mais un **mot de passe vide** est un
*unauthenticated bind* (liaison non authentifiée, RFC 4513). De nombreux serveurs l'acceptent — en
tant que session **anonyme**, qui réussit. Ainsi, si votre code fait « effectuer un bind avec le DN
de l'utilisateur et ce qu'il a saisi » et que l'utilisateur (ou un attaquant) envoie un **mot de
passe vide**, le bind peut **réussir**, et un code naïf interprète cela comme « authentifié ».

Le correctif tient en une ligne à ne jamais omettre : **rejetez tout mot de passe vide avant même
d'appeler bind.** Ne comptez pas sur l'annuaire pour le refuser — certains ne le feront pas.

## Piège 3 : envoyer le mot de passe en clair

Le mot de passe de l'utilisateur transite dans la requête bind. Sur du LDAP en clair, quiconque se
trouve sur le chemin réseau peut le lire. **Exigez LDAPS ou StartTLS** pour l'ensemble de l'échange
— la recherche avec le compte de service *et* le bind de l'utilisateur — et vérifiez le certificat du
serveur. « Nous sommes sur le réseau interne » n'est pas une excuse ; c'est précisément sur le
réseau interne que l'écoute d'identifiants se produit.

## Piège 4 : authentifier sans autoriser

L'authentification indique *qui* est une personne. Elle n'indique pas ce qu'elle a le droit de
faire. L'erreur courante consiste à considérer que « le bind a réussi » signifie « cette personne
est autorisée à entrer », alors que la vraie question est : « cette personne fait-elle partie du
groupe qui donne accès ? ».

Résolvez donc l'**appartenance aux groupes** après l'authentification et vérifiez-la. Et c'est ici
qu'un piège classique d'annuaire survient : sur OpenLDAP, l'attribut `memberOf` de l'utilisateur est
souvent vide, si bien qu'une vérification d'appartenance basée dessus ne laisse silencieusement passer
*personne* — ou, pire, si vous inversez la logique, tout le monde. Résolvez plutôt les groupes en
effectuant une recherche du côté du groupe ; voir
[pourquoi memberOf est vide dans OpenLDAP](openldap-memberof-empty.md). Fondez l'autorisation sur
une appartenance aux groupes réellement résolue, et non sur un attribut qui risque de ne pas être
maintenu.

## Piège 5 : la session survit à l'état de l'annuaire

Vous authentifiez une fois et émettez un jeton — un cookie, un JWT — valable par exemple
60 minutes. Mais l'état de l'annuaire change *pendant* cette heure : un compte est désactivé ou
retiré du groupe qui lui donnait accès. Si le jeton décide à lui seul de l'accès, un employé
licencié continue de travailler jusqu'à son expiration.

**Revérifiez donc régulièrement auprès de l'annuaire à court intervalle** (une vérification mise en
cache toutes les 30 secondes constitue un bon équilibre) : le compte est-il toujours activé, toujours
dans les bons groupes ? Notez que « désactivé » s'écrit différemment selon chaque annuaire — le bit
`ACCOUNTDISABLE` dans `userAccountControl` ou une valeur `accountExpires` expirée sous AD,
`pwdAccountLockedTime` avec le module ppolicy d'OpenLDAP, `loginDisabled` sous eDirectory — vérifiez
donc le bon attribut pour l'annuaire utilisé.

## Piège 6 : la force brute et le déni de service par verrouillage

La connexion par mot de passe incite au devinage, et les défenses évidentes ont chacune un revers :

- Une limitation de débit **par IP** ne sert pas à grand-chose contre des tentatives réparties sur
  de nombreuses adresses, et chaque tentative transmise à l'annuaire est un véritable bind qui
  rapproche le compte du verrouillage propre à l'annuaire. Ajoutez donc une limite **par compte**
  *inférieure* au seuil de verrouillage de l'annuaire (disons 5 échecs en 15 minutes), et refusez
  les tentatives suivantes avant qu'elles n'atteignent l'annuaire. Ainsi, les tentatives via votre
  application ne pourront pas verrouiller le compte dans l'annuaire lui-même.
- Mais une limite par compte constitue elle-même un petit **déni de service** : un attaquant peut
  empêcher quelqu'un de se connecter en épuisant ses tentatives. Gardez-la bornée (une fenêtre
  courte, limitée à votre application, sans verrouillage dans l'annuaire, sans toucher aux sessions
  actives), et renvoyez la **même réponse** pour un mauvais mot de passe et pour un utilisateur
  inexistant, afin que la limite ne devienne pas un moyen d'énumérer les comptes existants.

## Quand ne pas authentifier par mot de passe du tout

Le flux de mot de passe le plus sûr est celui que vous n'exécutez pas. Si vous le pouvez, déléguez
la connexion à un fournisseur d'identité via **OpenID Connect** — Entra ID, AD FS, Keycloak — et
laissez-le gérer le mot de passe, la MFA et l'accès conditionnel. Votre application ne reçoit plus du
tout les mots de passe des opérateurs, tout en continuant de tirer l'**autorisation** des groupes
de l'annuaire. Faites correspondre l'utilisateur grâce à un identifiant stable conservé par
l'annuaire (`objectSid`, `objectGUID`, `LDAP_ID` de Keycloak), jamais par adresse e-mail ou par nom,
qui peuvent changer ou être réattribués. Un annuaire qui utilise le SSO peut alors désactiver
complètement la connexion par mot de passe — un second facteur que le formulaire de mot de passe
contourne ne protège rien.

## Bien le faire une fois pour toutes

[Nelsar.Axia](https://github.com/Nelsar/Axia) (le projet auquel appartient ce blog) authentifie ses
opérateurs de cette façon : search-then-bind avec compte de service, mots de passe vides refusés
avant le bind, TLS exigé, autorisation par les groupes de l'annuaire résolus plutôt que basée sur
`memberOf`, revérification toutes les 30 secondes qui met fin à la session lorsque le compte est
désactivé, et limitation des tentatives de connexion par compte maintenue sous le seuil de
l'annuaire. La connexion via OpenID Connect figure sur la [feuille de route](https://github.com/Nelsar/Axia/blob/main/ROADMAP.md).
Consultez [son contrôle d'accès](../access-control.md) pour voir comment les rôles proviennent des
groupes.

---

Nelsar.Axia est une interface web open-source (Apache-2.0) pour Active Directory, Samba AD et
OpenLDAP. Vous pouvez [l'essayer avec une seule commande Docker](../installation.md).
