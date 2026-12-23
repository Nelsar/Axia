---
title: Contrôle d'accès
parent: Français
nav_order: 8
lang: fr
description: >-
  Accès basé sur les rôles dans Nelsar.Axia : rôles, catalogue des permissions, correspondances de
  rôles depuis les groupes d'annuaire, comptes et groupes protégés.
---

# Contrôle d'accès

Qui peut faire quoi, et comment cela est décidé.

En bref : **la connexion prouve qui vous êtes** (un bind LDAP). **Vos groupes d'annuaire déterminent
vos rôles** (correspondances de rôles). **Vos rôles déterminent vos permissions** (attributions de
rôle). **Chaque opération vérifie une permission**, et les opérations sur d'autres comptes et
groupes ajoutent une vérification garantissant que la cible ne dispose pas de plus de privilèges que
vous.

## Permissions

Le catalogue est figé dans le code. Chaque permission protège exactement un type d'opération.

| Permission | Autorise |
| --- | --- |
| `users.read` | Rechercher un compte, explorer des comptes, lire les attributs bruts d'un compte. |
| `users.list` | Énumérer tous les comptes de l'annuaire (`GET /api/v1/users`). |
| `users.create` | Créer un compte. |
| `users.update` | Modifier le nom, l'adresse e-mail ou le mot de passe d'un compte. |
| `users.delete` | Supprimer un compte. |
| `users.bulk` | Soumettre des lots en masse, synchrones ou en file d'attente, et consulter leur statut. Chaque ligne nécessite également `users.create` ou `users.update`. |
| `users.generate` | Exécuter le générateur d'identifiants et sa vérification des conflits. |
| `groups.read` | Lister et lire les groupes. |
| `groups.manage` | Créer, renommer, déplacer, modifier l'appartenance et supprimer des groupes. |
| `orgunits.read` | Lister et lire les unités d'organisation. |
| `orgunits.manage` | Créer, renommer, déplacer et supprimer des unités. |
| `computers.read` | Lister et lire les comptes d'ordinateur. |
| `computers.manage` | Créer, renommer, déplacer, activer/désactiver et supprimer des comptes d'ordinateur. |
| `audit.read` | Lire le journal d'audit. |
| `providers.manage` | Gérer les annuaires enregistrés dans la base de données. |
| `ratelimits.manage` | Lire et modifier les paramètres de limitation de débit. |
| `roles.manage` | Modifier les correspondances de rôles et ce que chaque rôle peut faire. **Équivalent à root** : quiconque la détient peut s'accorder tout le reste. |

`GET /api/v1/me/permissions` renvoie l'ensemble courant de l'appelant.

## Rôles

Cinq, fixes : `Admin`, `UserCreator`, `UserEditor`, `UserDeleter`, `User`.

Ce que chacun détient sur une base de données vierge :

| Permission | User | UserCreator | UserEditor | UserDeleter | Admin |
| --- | :-: | :-: | :-: | :-: | :-: |
| `users.read` | ✓ | ✓ | ✓ | ✓ | ✓ |
| `groups.read` | ✓ | ✓ | ✓ | ✓ | ✓ |
| `orgunits.read` | ✓ | ✓ | ✓ | ✓ | ✓ |
| `computers.read` | ✓ | ✓ | ✓ | ✓ | ✓ |
| `users.list` | | ✓ | | | ✓ |
| `users.create` | | ✓ | | | ✓ |
| `users.generate` | | ✓ | | | ✓ |
| `users.bulk` | | ✓ | ✓ | | ✓ |
| `users.update` | | | ✓ | | ✓ |
| `users.delete` | | | | ✓ | ✓ |
| `groups.manage`, `orgunits.manage`, `computers.manage` | | | | | ✓ |
| `audit.read`, `providers.manage`, `ratelimits.manage`, `roles.manage` | | | | | ✓ |

Notes :

- **`User`** est le rôle que tout le monde obtient par défaut. Un compte n'appartenant à aucun
  groupe mappé se connecte en tant que `User` ; il peut donc lire et rien d'autre.
- **Modifier la structure de l'annuaire** (groupes, unités, ordinateurs) est réservé à Admin par
  défaut, car la gestion des groupes permet d'obtenir n'importe quel rôle : il suffirait de
  s'ajouter au groupe mappé à Admin.
- **`users.bulk` n'ajoute jamais de droits.** Les lignes de création d'un lot nécessitent
  `users.create` et ses lignes de mise à jour `users.update`, vérifiées lors de la soumission puis
  de nouveau lors de l'exécution d'une tâche en file d'attente.

### Modifier ce que détient un rôle

`PUT /api/v1/roles/{role}/permissions`, ou l'écran des rôles de la console, nécessite
`roles.manage`. Trois règles s'appliquent :

- `Admin` ne peut pas être modifié. Il détient toujours tout.
- `roles.manage` ne peut être accordée à aucun autre rôle.
- Personne ne peut accorder une permission qu'il ne détient pas lui-même.

Les modifications atteignent les sessions connectées dans un délai de 30 secondes (cache des
permissions).

Note de mise à niveau : une version antérieure accordait les permissions de gestion à chaque compte
connecté. La migration `RevokeAccidentalDefaultGrants` supprime exactement ces attributions lors de
la mise à niveau.

## Correspondances de rôles

Une correspondance de rôle indique : *les membres de ce groupe d'annuaire obtiennent ce rôle*.

| Champ | Signification |
| --- | --- |
| `groupName` | Le **nom distinctif complet** du groupe. Stocké sous forme normalisée. |
| `roleName` | L'un des cinq rôles. |
| `providerId` | Un identifiant d'annuaire pour ne l'appliquer qu'à celui-ci, ou vide pour tous les annuaires. |
| `priority` | Ordre pour le rôle *affiché* d'un compte. La valeur la plus petite passe en premier. |

Comment elles sont appliquées, à chaque requête :

1. Lire les groupes du compte connecté (voir
   [Annuaires → Appartenance aux groupes](directories.md#appartenance-aux-groupes)).
2. Collecter toutes les correspondances dont le groupe figure parmi eux, à partir des correspondances
   de cet annuaire et des correspondances globales.
3. **Les permissions sont l'union** de tout ce que ces rôles accordent. Lorsqu'aucune correspondance
   ne s'applique, le compte reçoit le rôle `User` et ses permissions. `User` n'est pas ajouté en
   plus des rôles mappés ; ainsi, un rôle dont vous retirez toutes les permissions n'accorde
   réellement rien. Les attributions par défaut incluent les permissions de lecture dans chaque rôle.
4. Le rôle unique affiché dans la console et dans `UserDto.role` est la première correspondance : une
   correspondance restreinte à cet annuaire l'emporte sur une correspondance globale pour le même
   groupe, puis la valeur `priority` la plus faible l'emporte. Ceci est uniquement destiné à
   l'affichage et ne limite pas les permissions de l'étape 3.

Les correspondances proviennent de deux endroits :

- **Configuration**, `RoleMappings:GroupDns` : préremplies en tant que correspondances globales sur
  une base de données vierge. Voir [Configuration](configuration.md#rolemappings).
- **L'API et la console** : `/api/v1/role-mappings`, nécessitant `roles.manage`. Les correspondances
  nouvelles ou modifiées doivent désigner le groupe par son DN.

### Correspondances par nom (héritées)

Les versions antérieures aux correspondances par DN ne stockaient que le CN du groupe
(`Administrators`). Une telle correspondance s'applique à **tous** les groupes portant ce CN
n'importe où dans l'annuaire, si bien que toute personne autorisée à créer un groupe pourrait créer
son propre `Administrators`. Elles sont donc :

- **ignorées** par défaut, avec une erreur journalisée pour chacune à chaque démarrage, et
  signalées dans la console ;
- converties automatiquement en DN, une seule fois, pour les correspondances globales des rôles
  listés dans `RoleMappings:GroupDns` ;
- prises en compte de nouveau uniquement si `RoleMappings:AllowMappingsByName=true`, ce qui rouvre
  la faille.

L'API refuse de démarrer tant qu'aucune correspondance n'accorde Admin par DN.

## Cibles protégées

Une permission indique quel type de modification vous pouvez effectuer, pas envers qui. Les
opérations sur l'annuaire s'exécutent sous l'identité du compte de liaison (bind), qui peut
modifier n'importe qui. Les opérations sur un autre compte ou groupe ajoutent donc une seconde
vérification : **la cible ne doit pas disposer de plus de privilèges que l'appelant.**

| Cible | Qui peut la modifier |
| --- | --- |
| Un compte dont les permissions ici ne sont pas un sous-ensemble des vôtres | personne, sauf quelqu'un détenant au moins celles-ci |
| Un groupe mappé à un rôle accordant quelque chose qui vous manque | de même |
| Un compte ou un groupe protégé par Active Directory : l'un de ses groupes protégés (Domain Admins, Enterprise Admins, Schema Admins, Administrators, Account/Server/Backup/Print Operators, …), tout membre de l'un d'eux quel que soit le niveau d'imbrication, le compte intégré Administrator et `krbtgt`, ainsi que tout objet portant `adminCount=1` | uniquement un appelant détenant **toutes** les permissions |
| Un groupe listé dans `DirectoryProtection:ProtectedGroups`, et ses membres | uniquement un appelant détenant **toutes** les permissions |
| Le compte de liaison (`Ldap:AdminUsername`) | **personne** |
| Un ordinateur qui est un contrôleur de domaine (en écriture ou en lecture seule), un objet système critique, membre d'un groupe protégé ou portant `adminCount=1` | uniquement un appelant détenant **toutes** les permissions |
| Une unité d'organisation, à renommer ou déplacer, évaluée selon ce qu'elle contient : un groupe mappé à un rôle, tout élément ci-dessus, ou le compte de liaison | comme pour ce qu'elle contient |

L'appartenance est demandée à l'annuaire lorsque cela compte — via les SID des groupes et la règle de
chaîne d'appartenance d'AD — plutôt que lue à partir du seul attribut `adminCount`. `adminCount`
est positionné par SDProp, qui s'exécute une fois par heure sous Windows ; un nouvel administrateur
de domaine restait donc non protégé jusqu'à l'exécution suivante. Samba ne dispose pas de SDProp et
ne le positionne jamais sur un administrateur créé après la création du domaine.

Cela s'applique à la mise à jour, à la réinitialisation du mot de passe et à la suppression de
comptes (individuellement et en masse), à la modification, au changement des membres et à la
suppression de groupes, à la modification, à l'activation, à la désactivation et à la suppression
d'ordinateurs, ainsi qu'au renommage et au déplacement d'unités d'organisation. Une ligne refusée
dans un lot en masse n'échoue que pour cette ligne.

Une unité est évaluée d'après son contenu parce que la renommer ou la déplacer modifie l'adresse de
tout ce qui se trouve dessous : un groupe mappé à un rôle par DN cesse de correspondre à sa
correspondance, et un groupe figurant dans `ProtectedGroups` cesse d'être protégé. Modifier
uniquement la description d'une unité, ou la supprimer (l'annuaire refuse de supprimer une unité qui
n'est pas vide), n'entraîne rien avec elle et n'est pas vérifié.

Exemples :

- Un éditeur peut réinitialiser le mot de passe d'un collègue, pas celui d'un administrateur.
- Quelqu'un disposant de `groups.manage` ne peut pas s'ajouter au groupe mappé à Admin à moins qu'il
  ne détienne déjà tout ce que détient Admin.
- Un administrateur de domaine dont les groupes ne sont mappés à aucun rôle est un simple `User`
  ici, mais son compte reste protégé parce qu'il appartient à Domain Admins.
- Quelqu'un disposant de `orgunits.manage` ne peut pas déplacer l'unité qui contient le groupe mappé
  à Admin — ce qui lui aurait permis, avec `users.update`, de réinitialiser le mot de passe d'un
  administrateur pendant que la correspondance ne visait plus personne, puis de la remettre en place.
- Quelqu'un disposant de `computers.manage` peut désactiver un poste de travail, pas un contrôleur
  de domaine.

Le refus est un `403` qui n'indique pas quelle permission détient la cible ; le journal en contient
le détail.

## Sessions et jetons

- Un jeton est émis après un bind réussi et dure `Jwt:ExpiresInMinutes` (60).
- Il contient le DN de l'entrée et l'annuaire. Les permissions n'y figurent **pas** ; elles sont
  relues à chaque requête (cache de 30 secondes).
- Retirer quelqu'un d'un groupe mappé prend effet dans un délai de 30 secondes.
- Supprimer le compte, ou le désactiver dans l'annuaire, met fin à sa session dans un délai de
  30 secondes : la requête suivante reçoit `401`. Désactivé signifie désactivé ou expiré dans
  Active Directory (`userAccountControl`, `accountExpires`), verrouillé par un administrateur via la
  politique de mots de passe d'OpenLDAP (`pwdAccountLockedTime` égal à `000001010000Z`), ou
  `loginDisabled` dans eDirectory.
- Un verrouillage après des échecs de connexion ne met **pas** fin à une session, à dessein :
  n'importe qui pourrait en provoquer un en saisissant un mauvais mot de passe. Il empêche une
  nouvelle connexion lors du bind.
- Il n'existe ni déconnexion côté serveur ni révocation ; un jeton volé reste donc utilisable
  jusqu'à son expiration. Réduisez la durée de vie là où cela importe.
- Les jetons émis par des versions antérieures aux sessions liées au DN ne contiennent pas le DN et
  sont refusés ; se reconnecter en émet un nouveau.

## La console n'est pas un contrôle

La console masque des menus et des boutons selon le rôle, par commodité. Chaque vérification décrite
ici est effectuée par l'API. Une requête forgée à la main reçoit exactement la même réponse qu'une
requête provenant de la console.
