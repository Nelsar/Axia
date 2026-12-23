---
title: Documentation
parent: Français
nav_order: 1
permalink: /fr/documentation/
lang: fr
description: >-
  Par où commencer et ce que couvre chaque page de la documentation de Nelsar.Axia.
---

# Documentation de Nelsar.Axia

Nelsar.Axia est une console web et une API REST auto-hébergées permettant de gérer Active Directory,
OpenLDAP et d'autres annuaires LDAP : utilisateurs, groupes, unités d'organisation et comptes
d'ordinateur, avec des rôles associés depuis les groupes d'annuaire, un journal d'audit et le
provisionnement en masse.

Le [README](https://github.com/Nelsar/Axia#readme) en est la version courte. Ce dossier contient la
version complète : chaque fonctionnalité, chaque paramètre et les détails qui ne comptent qu'une fois
l'application exécutée sur un véritable annuaire.

## Par où commencer

| Si vous voulez… | Lire |
| --- | --- |
| Le voir fonctionner en cinq minutes | [Installation → Démarrage rapide](installation.md#path-1-docker-quick-start) |
| L'exécuter depuis les sources sur votre propre annuaire | [Installation → Depuis les sources](installation.md#path-2-from-source-against-your-directory) |
| Développer sur un annuaire réaliste sur votre machine | [Annuaire de test local](local-directory.md) |
| L'installer sous Windows en tant que service | [Programme d'installation Windows](installation-windows.md) |
| Le mettre à disposition d'utilisateurs réels | [Déploiement en production](production.md) |

## Référence

| Page | Ce qu'elle couvre |
| --- | --- |
| [Vue d'ensemble](overview.md) | De quoi est composée l'application et les notions utilisées dans le reste de la documentation : annuaires, sessions, rôles, permissions, identifiants d'entrée. |
| [Installation](installation.md) | Prérequis et dépendances, ainsi que les trois façons d'obtenir une instance opérationnelle. |
| [Programme d'installation Windows](installation-windows.md) | Le MSI : un service Windows sans Docker, installations sans intervention, mises à niveau, déploiement par catalogue de logiciels. |
| [Annuaire de test local](local-directory.md) | L'OpenLDAP de développement dans `deploy/dev` : un domaine structuré comme AD avec ~1 500 comptes, ~2 000 ordinateurs et ~110 groupes. |
| [Déploiement en production](production.md) | Image de conteneur, secrets, proxy inverse et TLS, compte de liaison, persistance, mises à niveau et liste de contrôle. |
| [Référence de configuration](configuration.md) | Chaque paramètre, sa valeur par défaut et ce avec quoi l'API refuse de démarrer. |
| [Annuaires](directories.md) | Active Directory et OpenLDAP, sécurité des connexions, plusieurs annuaires simultanément, basculement, ce qui est lu et ce qui est écrit. |
| [Contrôle d'accès](access-control.md) | Rôles, catalogue des permissions, correspondances de rôles, comptes et groupes protégés. |
| [Fonctionnalités](features.md) | Utilisateurs, opérations en masse, générateur d'identifiants, groupes, unités d'organisation, ordinateurs, journal d'audit, limites de débit, la console. |
| [API REST](api.md) | Conventions — authentification, en-têtes, pagination, erreurs — et chaque point de terminaison. |
| [Exploitation](operations.md) | Journalisation et envoi des journaux, base de données et migrations, caches, sauvegardes. |
| [Dépannage](troubleshooting.md) | Refus de démarrage, échecs de connexion et listes incohérentes, avec leurs causes. |
| [Développement](development.md) | Architecture, compilation, tests et conventions imposées par les tests. |

## Ailleurs dans le dépôt

- [SECURITY.md](https://github.com/Nelsar/Axia/blob/main/SECURITY.md) — le modèle de confiance, les
  limitations connues et comment signaler une vulnérabilité. Lisez les limitations connues avant de déployer.
- [CONTRIBUTING.md](https://github.com/Nelsar/Axia/blob/main/CONTRIBUTING.md) — comment exécuter ce que la
  CI exécute, et les conventions auxquelles une pull request est soumise.
- [ROADMAP.md](https://github.com/Nelsar/Axia/blob/main/ROADMAP.md) — ce qui est prévu et ce qui n'est
  pas encore fait.
- [frontend/README.md](https://github.com/Nelsar/Axia/blob/main/frontend/README.md) — la structure propre
  de la console.
