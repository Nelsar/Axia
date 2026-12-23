---
title: "Une interface web pour OpenLDAP : comparatif des options"
parent: Blog
grand_parent: Français
nav_order: 2
lang: fr
description: >-
  Comparatif des interfaces web pour OpenLDAP — phpLDAPadmin, LDAP Account Manager et outils à
  compte de service — classées selon l'identité de connexion et l'entité qui applique les
  permissions.
---

# Une interface web pour OpenLDAP : comparatif des options

OpenLDAP est fourni avec `ldapsearch`, `ldapmodify` et un fichier de configuration. C'est suffisant
pour faire fonctionner un annuaire, et bien trop complexe à confier à la personne qui réinitialise
des mots de passe un mardi. La plupart des équipes se tournent donc vers une interface web. Il en
existe plusieurs, et ce ne sont pas de simples déclinaisons d'une même idée — elles diffèrent sur
l'aspect le plus déterminant : **l'identité sous laquelle l'outil se connecte, et donc qui applique
les permissions.**

Ce choix unique détermine le niveau de sécurité de l'outil et l'étendue de ce qu'il peut faire.
Ce guide passe en revue les véritables options pour gérer OpenLDAP depuis un navigateur, regroupées
selon cette distinction.

## D'abord, ce que peut désigner une « interface web pour OpenLDAP »

Trois usages différents se cachent derrière la même expression :

1. **Un éditeur d'arborescence** — parcourir et modifier directement les entrées et attributs LDAP
   bruts, au plus près du protocole.
2. **Un gestionnaire de comptes** — utilisateurs, groupes et cycle de vie quotidien, avec le
   protocole LDAP masqué derrière des formulaires.
3. **Un portail en libre-service** — permettre aux utilisateurs de réinitialiser leur propre mot de
   passe ou de mettre à jour leurs informations.

Choisissez les outils en fonction du besoin, pas du logo. Et une option populaire n'est pas du tout
une application web : **Apache Directory Studio** est une excellente application de bureau basée sur
Eclipse, pas un outil pour navigateur — bon à savoir pour ne pas chercher une version web qui
n'existe pas.

## Outils qui se connectent en tant qu'utilisateur

Avec ces outils, chaque personne s'authentifie auprès de l'annuaire avec son *propre* DN, et les
règles d'accès propres à OpenLDAP (`olcAccess`) décident de ce qu'elle peut voir et modifier. L'outil
ne détient aucun privilège permanent. C'est le modèle le plus sûr : il n'y a aucun compte
intermédiaire dont la compromission livrerait l'ensemble de l'annuaire.

- **phpLDAPadmin** — l'éditeur d'arborescence brut classique. Il affiche l'annuaire tel qu'il est,
  attribut par attribut, et reste imbattable pour explorer un schéma ou corriger une entrée
  particulière. Il commence toutefois à accuser son âge, et son édition libre facilite les erreurs.
  Un outil pour utilisateurs avancés, pas quelque chose à confier au support technique.
- **LDAP Account Manager (LAM)** — axé sur la gestion des comptes : utilisateurs, groupes, hôtes,
  avec des formulaires adaptés au schéma plutôt que des attributs bruts. L'édition gratuite couvre
  la gestion quotidienne ; une édition Pro payante ajoute notamment le libre-service. Si vous
  utilisez uniquement OpenLDAP et êtes à l'aise avec l'écriture de règles `olcAccess`, LAM offre une
  interface web soignée **sans intermédiaire privilégié** — ce qui est strictement plus sûr que
  tout ce qui figure dans la section suivante.
- **LDAP User Manager / FusionDirectory** — respectivement un outil léger de libre-service et de
  gestion de comptes, et une suite d'identité plus complète basée sur des plugins. Tous deux
  méritent d'être examinés si vous recherchez du libre-service ou une plateforme IAM complète.

Le coût de ce modèle est le revers de sa sécurité : vos permissions résident dans des règles
`olcAccess` appliquées à l'arborescence de l'annuaire. Elles sont puissantes mais difficiles à lire,
une erreur dans leur ordre accorde silencieusement plus de droits que prévu, et répondre à la
question « que peut faire cette personne ? » nécessite de reconstituer la réponse à partir de
plusieurs règles.

## Outils qui se connectent avec un compte de service

Ici, l'outil s'authentifie (bind) une seule fois auprès de l'annuaire avec un compte de service
disposant de droits étendus, et décide *lui-même* qui peut faire quoi. Les utilisateurs se
connectent à l'outil, pas directement à l'annuaire.

- **[Nelsar.Axia](https://github.com/Nelsar/Axia)** (le projet auquel appartient ce blog) fait partie
  de cette catégorie, tout comme des produits commerciaux tels qu'Adaxes et ManageEngine ADManager
  Plus. Les groupes de l'annuaire sont associés à des rôles, les rôles à un ensemble de
  permissions, et les permissions sont vérifiées à chaque requête.

Pourquoi choisir ce modèle malgré tout, s'il est moins sûr par défaut ?

- **Il couvre plusieurs annuaires.** Une seule instance peut gérer OpenLDAP *et* Active Directory
  (ainsi que Samba AD) avec les mêmes rôles et la même interface. Un outil qui se connecte avec
  l'identité de l'utilisateur est lié à l'authentification d'un seul annuaire.
- **Les permissions portent sur les personnes, pas sur l'arborescence.** « Les membres de ce groupe
  reçoivent ce rôle » est plus simple à raisonner que des ACL réparties sur plusieurs UO.
- **Il permet des opérations qu'un client léger ne sait pas faire :** provisionnement en masse,
  générateur d'identifiants et journal d'audit enregistrant aussi les tentatives *refusées*, et pas
  seulement les modifications.
- **Une API.** Les scripts d'arrivée et de départ appellent un endpoint REST documenté au lieu de
  scripter des requêtes LDAP.

Et le revers de la médaille, dit sans détour : dès qu'un compte de service privilégié s'interpose
entre les utilisateurs et l'annuaire, **l'annuaire cesse de vous protéger contre l'élévation de
privilèges, et l'outil doit reconstruire cette protection.** La règle la plus importante — une
personne autorisée à réinitialiser des mots de passe ne doit pas pouvoir réinitialiser celui d'un
administrateur — relève désormais de l'application, et non plus d'OpenLDAP. Cela mérite d'être
testé avant de faire confiance à un tel outil ; voir [comment déléguer la réinitialisation des mots
de passe en toute sécurité](helpdesk-reset-ad-password-without-rsat.md).

## Comparatif

| | Se connecte en tant que | Idéal pour | AD également | Journal d'audit | API REST |
| --- | --- | --- | --- | --- | --- |
| phpLDAPadmin | l'utilisateur | édition brute de l'arborescence, travail sur le schéma | via LDAP | non | non |
| LDAP Account Manager | l'utilisateur | gestion des comptes OpenLDAP | limité | non | non |
| FusionDirectory | un DN gestionnaire | IAM complet, nombreux plugins | partiel | partiel | non |
| Apache Directory Studio | l'utilisateur (application de bureau) | développeurs, inspection approfondie | oui | non | non |
| Nelsar.Axia | un compte de service | AD + OpenLDAP, délégation par rôles | oui | oui (y compris les refus) | oui |

## Comment choisir

- **Vous utilisez uniquement OpenLDAP et rédigez vos règles `olcAccess` avec assurance.** Utilisez
  **LAM**. L'annuaire reste le point unique d'application des permissions, et il n'y a aucun
  intermédiaire privilégié à protéger.
- **Vous devez inspecter ou modifier des entrées brutes et le schéma.** **phpLDAPadmin**, ou
  **Apache Directory Studio** sur votre poste.
- **Vous gérez à la fois AD et OpenLDAP, souhaitez déléguer par groupe plutôt que par ACL, et avez
  besoin d'un journal d'audit des refus ainsi que d'une API.** Un outil à compte de service comme
  **Nelsar.Axia** prend tout son sens — à condition de vérifier sa protection des administrateurs
  avant la mise en production.

Il n'existe pas de réponse unique idéale, ce qui est la conclusion la plus honnête : le bon outil
dépend de votre choix de confier l'application des permissions à l'annuaire ou à l'application.

---

Nelsar.Axia est une interface web open source (Apache-2.0) pour Active Directory et OpenLDAP. Vous
pouvez [l'essayer avec une seule commande Docker](../installation.md) sur un annuaire OpenLDAP de
démonstration, ou découvrir comment il [associe les rôles aux groupes de l'annuaire et protège les
administrateurs](../access-control.md).
