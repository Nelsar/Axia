---
title: Vue d'ensemble
parent: Français
nav_order: 2
lang: fr
description: >-
  Ce dont Nelsar.Axia est composé et les concepts utilisés dans le reste de la documentation :
  annuaires, sessions, rôles, permissions, identifiants d'entrée.
---

# Vue d'ensemble

Cette page décrit la composition de Nelsar.Axia et définit les termes utilisés dans le reste de la
documentation.

## Les composants

```
 navigateur ──► console (React, fichiers statiques) ──► API (ASP.NET Core, :5063 / :8080) ──► annuaire (LDAP/LDAPS)
                                                           │
                                                           └──► base de données PostgreSQL (paramètres, journal d'audit)
```

| Composant | Ce que c'est | Où il réside |
| --- | --- | --- |
| **API** | `Nelsar.Axia.Api`, une application ASP.NET Core sous .NET 10. Toute opération passe par elle, et c'est elle qui effectue toutes les vérifications. | Projets `Nelsar.Axia.*` |
| **Console** | Une application monopage React + TypeScript. Elle ne conserve aucun état au-delà de la session et n'impose aucune règle ; c'est une interface pratique au-dessus de l'API. | `frontend/` |
| **Annuaire** | Votre serveur Active Directory, OpenLDAP ou autre serveur LDAP. Les comptes, groupes, unités d'organisation et ordinateurs résident là et nulle part ailleurs. | Le vôtre |
| **Base de données** | PostgreSQL, ou SQLite pour une petite instance unique. Contient ce qui ne figure pas dans l'annuaire : connexions d'annuaire supplémentaires, correspondances de rôles, permissions des rôles, paramètres de limitation de débit et journal d'audit. Créée et migrée au premier démarrage. | Un serveur PostgreSQL ; ou, pour SQLite, un fichier à côté de l'API ou sur un volume |

L'application ne copie jamais d'objets d'annuaire dans sa base de données. Chaque liste et chaque
recherche est une requête LDAP en direct ; chaque modification est écrite directement dans l'annuaire.

## Concepts

### Annuaire (fournisseur)

Un *annuaire* est un serveur LDAP, ou un ensemble de serveurs de basculement, doté d'un DN de base et
d'un compte de liaison. Le code et l'API l'appellent un *fournisseur* (*provider*). Il peut provenir de
trois endroits :

1. **L'annuaire par défaut** : la section `Ldap` de la configuration. Il y en a toujours un ; toute
   requête qui ne nomme aucun annuaire l'utilise.
2. **Les annuaires enregistrés en base de données** : créés via `POST /api/v1/providers` ou l'écran
   *Fournisseurs LDAP* de la console. Leurs mots de passe de liaison sont chiffrés avec `Encryption:Key`.
3. **Les annuaires déclarés dans la configuration** sous `Ldap:Providers:{id}`, principalement pour
   les déploiements scriptés.

Une requête sélectionne un annuaire avec l'en-tête `X-LDAP-Provider-Id`. Voir
[Annuaires](directories.md).

### Type de fournisseur

La façon dont l'API communique avec un annuaire :

- **`StandardLdap`** (par défaut, et recommandé) : LDAP v3 standard (RFC 4511) via la bibliothèque
  Novell LDAP. Fonctionne avec Active Directory, OpenLDAP et eDirectory, sur tout système
  d'exploitation, via LDAPS ou StartTLS.
- **`ActiveDirectory`** : `System.DirectoryServices`. Fonctionne uniquement sous Windows, l'API refuse
  de démarrer avec ce type ailleurs, et il gère moins de types d'objets : les groupes renvoient
  `501 Not Implemented`. Préférez `StandardLdap` même avec AD.

### Session

La connexion consiste en un *bind* LDAP avec l'identifiant et le mot de passe propres à l'utilisateur
sur l'annuaire choisi. Si le bind réussit, l'API émet un jeton bearer JWT. Le jeton enregistre :

- l'entrée d'annuaire (son DN) qui a prouvé le mot de passe ;
- l'annuaire auprès duquel la connexion a été effectuée.

Chaque requête ultérieure est effectuée *en tant que cette entrée, dans cet annuaire*. Une requête qui
nomme un autre annuaire dans `X-LDAP-Provider-Id` est refusée plutôt que d'être servie depuis un autre.

Les jetons durent `Jwt:ExpiresInMinutes` (60 par défaut) et ne peuvent pas être révoqués. Il n'y a
pas de déconnexion côté serveur ni de jeton d'actualisation, mais un compte désactivé dans l'annuaire
perd sa session dans les 30 secondes. Voir
[SECURITY.md](https://github.com/Nelsar/Axia/blob/main/SECURITY.md#known-limitations).

### Rôles et permissions

- Une **permission** est une opération protégée, par exemple `users.create` ou `groups.manage`. Le
  catalogue est figé dans le code ; il y en a 17. Voir
  [Contrôle d'accès](access-control.md#permissions).
- Un **rôle** est un ensemble nommé de permissions : `Admin`, `UserCreator`, `UserEditor`,
  `UserDeleter`, `User`. La liste des rôles est fixe ; ce que chacun contient est modifiable, sauf
  `Admin`, qui détient toujours tout.
- Une **correspondance de rôles** attribue un rôle aux membres d'un groupe d'annuaire, désigné par
  son DN.

Les permissions sont calculées à chaque requête (mises en cache pendant 30 secondes) à partir de
l'appartenance actuelle aux groupes de l'entrée connectée. Elles ne sont jamais lues depuis le jeton,
si bien que le retrait d'une personne d'un groupe prend effet en moins d'une demi-minute sans la
déconnecter.

Un compte n'appartenant à aucun groupe associé se connecte avec le rôle `User`, qui ne peut que lire.

### Identifiants d'entrée

Les utilisateurs, groupes, unités d'organisation et ordinateurs sont désignés dans l'API par un `id`
(un GUID). L'identifiant n'est stocké nulle part. Il est dérivé de l'entrée elle-même (pour les
groupes, unités et ordinateurs, à partir du DN), donc **il change lorsqu'une entrée est renommée ou
déplacée**. Un client qui conserve un identifiant après un renommage obtient `404` et doit relancer le
listage.

### Journal d'audit

Chaque connexion et chaque tentative de modification de l'annuaire ou des paramètres de l'application
sont inscrites dans le journal d'audit : qui l'a fait, sur quoi, si cela a été autorisé et quand. Cela
inclut les tentatives refusées. Voir [Fonctionnalités → Journal d'audit](features.md#journal-daudit).

## Organisation du code

```
Nelsar.Axia.Domain          entités, objets valeur (DistinguishedName, Email), services purs
Nelsar.Axia.Application     cas d'utilisation en commandes/requêtes MediatR ; validation,
                            contrôles de permissions, audit et journalisation en comportements de pipeline
Nelsar.Axia.Infrastructure  fournisseurs LDAP, EF Core (PostgreSQL, SQLite), chiffrement, jetons, tâches en arrière-plan
Nelsar.Axia.Migrations.*    migrations du schéma, un projet par base de données
Nelsar.Axia.Api             contrôleurs, middlewares, racine de composition, observabilité
Nelsar.Axia.Contracts       DTO et interfaces de modules partagés entre couches
Nelsar.Axia.Tests           tests xUnit (unitaires, intégration, architecture)
frontend/                   la console (React, TypeScript, Vite)
deploy/quickstart           ce que monte le démarrage rapide Docker : LDIF de démo, générateur de clés/certificats
deploy/dev                  l'annuaire de test local pour le développement
```

Les vérifications de permissions ont lieu dans la couche Application, avant l'exécution d'un cas
d'utilisation, et non dans les contrôleurs. Un gestionnaire ne peut pas être atteint sans passer la
vérification, et un test le garantit pour chaque cas d'utilisation protégé. Voir
[Développement](development.md).
