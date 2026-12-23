---
title: Français
nav_order: 25
has_children: true
permalink: /fr/
lang: fr
description: >-
  Console web auto-hébergée et API REST pour Active Directory et OpenLDAP : utilisateurs, groupes,
  unités d'organisation et comptes d'ordinateur, avec contrôle d'accès basé sur les rôles, journal
  d'audit et provisionnement en masse.
---

# Nelsar.Axia — console web et API REST open source pour Active Directory et LDAP

**Nelsar.Axia** est une interface web et une API REST auto-hébergées permettant de gérer **Active Directory**,
**Samba AD**, **OpenLDAP** et d'autres annuaires LDAP depuis le navigateur : utilisateurs, groupes, unités d'organisation (UO)
et comptes d'ordinateur, sur plusieurs annuaires à partir d'une seule instance — avec contrôle d'accès basé sur les rôles,
journal d'audit et provisionnement en masse des utilisateurs.

Basé sur .NET 10 (ASP.NET Core) avec une console React/TypeScript. Sous licence Apache 2.0.

[Essayez-le en cinq minutes](#essayez-le-en-cinq-minutes){: .btn .btn-primary .mr-2 }
[Lire la documentation](README.md){: .btn .mr-2 }
[Blog](blog/index.md){: .btn .mr-2 }
[Code source sur GitHub](https://github.com/Nelsar/Axia){: .btn }

![L'écran des utilisateurs : chaque compte avec le rôle associé à sa connexion](../screenshots/users.png)

## À qui s'adresse-t-il

- **Les administrateurs IT** qui souhaitent confier les tâches courantes d'annuaire — création de comptes, réinitialisation
  d'attributs, ajout de personnes à des groupes — au support technique ou aux RH via un navigateur, sans leur fournir
  RSAT, un poste Windows joint au domaine ni un client LDAP direct.
- **Les équipes utilisant OpenLDAP ou un environnement mixte AD et LDAP** qui souhaitent disposer d'une console unique et d'une API unique pour tous
  leurs annuaires.
- **Les développeurs automatisant le cycle de vie des identités** — intégration, départ, création de comptes en masse —
  qui préfèrent appeler une API REST documentée (OpenAPI/Swagger) plutôt que d'écrire des scripts LDAP à la main.

## Ce qu'il fait

- **Utilisateurs** — recherche, lecture, création, mise à jour, suppression ; attributs bruts de l'annuaire à la demande ; opérations
  en masse ; générateur de modèles pour les noms de comptes en masse avec translittération et aperçu des conflits
  LDAP. Voir [Fonctionnalités](features.md).
- **Groupes, unités d'organisation, comptes d'ordinateur** — opérations CRUD complètes sur l'arborescence de l'annuaire.
- **Plusieurs annuaires simultanément** — Active Directory et OpenLDAP côte à côte, via LDAPS ou
  StartTLS, avec hôtes de basculement. Voir [Annuaires](directories.md).
- **Correspondances de rôles** — les groupes d'annuaire sont associés à des rôles applicatifs, globalement ou par annuaire, et
  personne ne peut agir sur un compte disposant de plus de privilèges que lui. Voir
  [Contrôle d'accès](access-control.md).
- **Journal d'audit** — chaque connexion et chaque tentative de modification d'un annuaire ou des paramètres de
  l'application, autorisée ou refusée, avec l'auteur de l'action.
- **API REST** — tout ce que fait la console, documenté et versionné. Voir [API REST](api.md).
- **Neuf langues d'interface**, dont l'arabe et l'hébreu avec une mise en page en miroir.

| | |
| --- | --- |
| ![Générateur de modèles : noms cyrilliques translittérés en identifiants et vérifiés dans l'annuaire](../screenshots/generator.png) | ![Journal d'audit : modifications effectuées et tentatives refusées, avec leur auteur](../screenshots/audit.png) |
| **Générateur de modèles** — noms translittérés en identifiants, chacun vérifié dans l'annuaire. | **Journal d'audit** — modifications et tentatives refusées, avec leur auteur. |
| ![Correspondances de rôles : groupes d'annuaire associés aux rôles de la console](../screenshots/role-mappings.png) | ![Groupes sous le DN de base avec leurs membres](../screenshots/groups.png) |
| **Correspondances de rôles** — quel groupe d'annuaire accorde quel rôle. | **Groupes** — les groupes de l'annuaire et leurs membres. |

## Comparatif

| | Nelsar.Axia | ADUC / RSAT | phpLDAPadmin | Apache Directory Studio |
| --- | --- | --- | --- | --- |
| Fonctionne dans un navigateur | oui | non — application de bureau Windows | oui | non — application de bureau |
| API REST pour l'automatisation | oui | non (PowerShell) | non | non |
| Active Directory et OpenLDAP | les deux | AD uniquement | les deux | les deux |
| Plusieurs annuaires dans une seule instance | oui | un domaine à la fois | oui | oui |
| Permissions associées depuis les groupes d'annuaire | oui | délégation AD | non — droits du compte de liaison | non |
| Journal d'audit des modifications | oui | journal des événements Windows | non | non |
| Création en masse avec modèles de noms | oui | non — csvde ou PowerShell | import LDIF | import LDIF |
| LDAPS / StartTLS vers l'annuaire | oui — LDAPS par défaut | oui | oui | oui |

## Essayez-le en cinq minutes

L'API, la console et un OpenLDAP avec des comptes de démonstration, dans Docker. Seul Docker avec
Compose v2 est requis.

```bash
git clone https://github.com/Nelsar/Axia.git
cd Axia
docker compose up
```

Cela télécharge les images publiées, pour amd64 et arm64. Lorsque l'API affiche `Now listening on` dans les journaux, ouvrez <http://localhost:8080> et connectez-vous en tant que `admin.demo`
avec le mot de passe `Axia-Demo-1`. Les autres comptes de démonstration, ainsi que les deux façons de l'exécuter sur votre
propre annuaire, sont décrits dans [Installation](installation.md). Sur un serveur Windows sans Docker, le
[programme d'installation Windows](installation-windows.md) joint à chaque version installe l'API et sa console
en tant que service. Avant de le mettre à disposition d'utilisateurs réels, consultez
[Déploiement en production](production.md) ainsi que les
[limitations connues](https://github.com/Nelsar/Axia/blob/main/SECURITY.md#known-limitations).
