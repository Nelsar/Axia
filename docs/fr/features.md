---
title: Fonctionnalités
parent: Français
nav_order: 9
lang: fr
description: >-
  Utilisateurs, opérations en masse, générateur d'identifiants, groupes, unités d'organisation,
  ordinateurs, journal d'audit, limites de débit et console Nelsar.Axia.
---

# Fonctionnalités

Tout ce que fait l'application, par domaine. Chaque section indique la permission requise, les
points de terminaison d'API correspondants et l'écran de la console. Les détails des points de
terminaison figurent dans la référence [API REST](api.md).

- [Connexion](#connexion)
- [Utilisateurs](#utilisateurs)
- [Opérations en masse](#opérations-en-masse)
- [Générateur d'identifiants](#générateur-didentifiants)
- [Groupes](#groupes)
- [Unités d'organisation](#unités-dorganisation)
- [Ordinateurs](#ordinateurs)
- [Annuaires (fournisseurs)](#annuaires-fournisseurs)
- [Correspondances de rôles et autorisations des rôles](#correspondances-de-rôles-et-autorisations-des-rôles)
- [Limites de débit](#limites-de-débit)
- [Journal d'audit](#journal-daudit)
- [Console](#console)
- [Langues](#langues)

## Connexion

`POST /api/v1/auth/login` · aucune permission · soumis à la limitation de débit (`auth-login`, 5 par minute par adresse ; `auth-login-account`, 5 échecs par 15 minutes par compte)

- Le champ `email` accepte n'importe quel identifiant : `uid`, `sAMAccountName`, `userPrincipalName`
  ou adresse e-mail. Comment il est recherché : [Annuaires → Comptes](directories.md#accounts).
- Le mot de passe est vérifié par une liaison (bind) à l'annuaire avec ce compte. L'application ne
  stocke ni ne compare jamais les mots de passe.
- Lorsqu'il y a plusieurs annuaires, la console propose un sélecteur ; l'API accepte l'en-tête
  `X-LDAP-Provider-Id`.
- La réponse contient le jeton, l'utilisateur (nom, e-mail, DN, groupes, rôle) ainsi que les
  permissions actuelles.
- Chaque tentative, réussie ou non, est journalisée dans l'audit.

**Auto-inscription** : `POST /api/v1/auth/register` crée un compte d'annuaire pour un appelant non
authentifié. Désactivée sauf si `Auth:AllowSelfRegistration=true`. Laissez-la désactivée.

## Utilisateurs

| Action | Permission | Point de terminaison |
| --- | --- | --- |
| Rechercher | `users.read` | `GET /api/v1/users/search?filter=&pageSize=&pageToken=` |
| Lire un utilisateur | `users.read` | `GET /api/v1/users/{id}` |
| Lire tous les attributs bruts | `users.read` | `GET /api/v1/users/{id}/attributes` |
| Lister tout le monde | `users.list` | `GET /api/v1/users` |
| Créer | `users.create` | `POST /api/v1/users` |
| Modifier nom, e-mail, mot de passe | `users.update` | `PUT /api/v1/users/{id}` |
| Supprimer | `users.delete` | `DELETE /api/v1/users/{id}` |

**Rechercher** découpe le texte sur les espaces, les virgules et les points-virgules, et recherche
chaque terme comme sous-chaîne de `mail`, `displayName`, `cn`, `uid`, `sAMAccountName`,
`userPrincipalName`, `givenName` ou `sn`. La recherche s'exécute dans l'annuaire, puis le résultat
est paginé.

**Lister tout le monde** lit l'ensemble de l'annuaire en une seule réponse (sans pagination) et
renvoie `isComplete: false` si l'annuaire l'a interrompue en cours de route.

**Attributs bruts** affiche chaque attribut de l'entrée sous les propres noms de l'annuaire. Les
valeurs binaires sont signalées ; les valeurs des attributs d'authentification (mots de passe, LAPS)
sont retenues et marquées `isRedacted`.

**Créer** prend un nom, un e-mail et un mot de passe et écrit un `inetOrgPerson` à
`uid=<local part>,<BaseDn>` ; voir [ce qui est écrit](directories.md#new-accounts), y compris la
mise en garde concernant Active Directory. Une adresse e-mail déjà utilisée renvoie `409`, tout
comme un identifiant qu'une autre entrée possède déjà ou qu'un `posixGroup` répertorie encore comme
membre (voir [appartenance aux groupes](directories.md#group-membership)).

**Modifier** change `displayName`, `mail` et/ou le mot de passe. L'identifiant (RDN, `uid`) ne
change pas avec l'e-mail. Une nouvelle adresse e-mail ne doit pas appartenir à un autre compte.

**Cibles protégées** : la modification, la réinitialisation du mot de passe et la suppression d'un
compte sont refusées lorsqu'il détient plus de droits que vous, qu'il est privilégié dans
l'annuaire ou qu'il s'agit du compte de liaison. Voir
[Contrôle d'accès](access-control.md#protected-targets).

Les ordinateurs et les contacts n'apparaissent jamais ici, même s'ils sont des entrées `person`
dans AD.

## Opérations en masse

`users.bulk`, plus `users.create` pour les lignes de création et `users.update` pour les lignes de
mise à jour.

| Mode | Point de terminaison | Réponse |
| --- | --- | --- |
| Synchrone | `POST /api/v1/users/bulk/sync` | `207 Multi-Status` avec un résultat par ligne |
| En file d'attente | `POST /api/v1/users/bulk` | `202 Accepted` avec `{ "jobId": "…" }` |
| État d'une tâche en file | `GET /api/v1/users/bulk/status/{jobId}` | état, compteurs, résultats par ligne |

Un lot est un tableau JSON de lignes :

```json
[
  { "operation": "create", "email": "ivan.petrov@example.org", "name": "Ivan Petrov", "password": "S3cure-Pass!" },
  { "operation": "update", "email": "olga.sidorova@example.org", "name": "Olga Sidorova", "newEmail": "o.sidorova@example.org" },
  { "operation": "update", "email": "john.smith@example.org", "name": "John Smith", "password": "N3w-Pass!" }
]
```

| Champ | create | update |
| --- | --- | --- |
| `operation` | `"create"` (par défaut) | `"update"` |
| `email` | adresse du nouveau compte | identifie le compte à modifier |
| `name` | obligatoire | obligatoire ; nouveau nom d'affichage |
| `password` | obligatoire | facultatif ; définit un nouveau mot de passe |
| `newEmail` | — | facultatif ; modifie l'adresse |

Comportement :

- **Les lignes sont indépendantes.** Une ligne invalide échoue individuellement avec un message ;
  les autres se poursuivent. Les résultats sont `completed` ou `failed` par ligne.
- **La permission est vérifiée par lot** lors de la soumission (et à nouveau lorsqu'une tâche en
  file d'attente s'exécute, en tant que la personne qui l'a mise en file) : un lot contenant des
  lignes de création nécessite `users.create`, et pour les lignes de mise à jour `users.update`. Les
  vérifications de cibles protégées s'appliquent par ligne.
- **Chaque ligne est journalisée dans l'audit**, sous le nom de l'auteur de la soumission, y compris
  les réinitialisations de mot de passe.
- **Les tâches en file d'attente résident en mémoire.** Elles sont perdues si l'API redémarre et
  ne sont pas partagées entre instances. États des tâches : `pending`, `inprogress`, `completed`,
  `failed`.
- **Tailles.** Un lot synchrone contient au maximum 100 lignes, car l'appelant attend sa fin ; un
  lot en file d'attente jusqu'à 10 000, soit autant d'identifiants qu'un aperçu du générateur. Au-delà,
  ou si le lot est vide, la réponse est `400`.
- **La file contient 10 tâches** en plus de celle en cours d'exécution. Une file pleine répond `503`
  avec `Retry-After` ; rien n'est mis en file, le même lot peut donc simplement être renvoyé.
- **L'état d'une tâche appartient à son propriétaire.** Seul le compte qui l'a mise en file, connecté
  au même annuaire, peut le consulter ; tout autre utilisateur reçoit `404`, comme pour une tâche
  inexistante.

Dans la console : *Utilisateurs → Opérations en masse*, qui accepte les lignes collées et affiche
les résultats par ligne tout en interrogeant les tâches en file d'attente.

## Générateur d'identifiants

`users.generate` · `POST /api/v1/users/generate`

Produit des identifiants candidats pour une création en masse et vérifie en option lesquels existent
déjà. Il n'écrit rien.

### À partir d'un masque

Les plages `{a..b}` sont développées et combinées :

| Modèle | Produit |
| --- | --- |
| `node-{01..03}` | `node-01`, `node-02`, `node-03` (le remplissage par des zéros suit la borne la plus large) |
| `srv-{a..c}` | `srv-a`, `srv-b`, `srv-c` |
| `lab{1..2}-pc{01..02}` | `lab1-pc01`, `lab1-pc02`, `lab2-pc01`, `lab2-pc02` |

Une plage mal formée (`{01-03}`, ou décroissante `{03..01}`) est conservée littéralement. Les
accolades imbriquées ne produisent rien.

### À partir de texte collé

Collez un enregistrement par ligne dans `rawText`, fournissez une expression régulière avec des
groupes nommés dans `regexPattern` et construisez chaque identifiant avec `usernameTemplate` :

```json
{
  "rawText": "Иванов Игорь\nҚанат Әсел",
  "regexPattern": "^(?<lastname>\\S+)\\s+(?<firstname>\\S+)$",
  "usernameTemplate": "{firstname}.{lastname}",
  "transliterate": true,
  "checkConflicts": true,
  "maxItems": 100
}
```

→ `igor.ivanov`, `asel.qanat`, chacun avec `exists: true/false` dans `details`.

- Sans modèle (`usernameTemplate`), toute la correspondance est utilisée.
- `transliterate` convertit le cyrillique, y compris les lettres kazakhes, en caractères latins
  (`Щербак` → `Shcherbak`, `Қанат` → `Qanat`).
- Les résultats sont nettoyés des espaces superflus, mis en minuscules et dédupliqués.
- L'expression régulière dispose d'un délai d'expiration de 500 ms par ligne ; les lignes qui
  expirent ou ne correspondent pas sont ignorées. Sur l'ensemble du texte, elle dispose de 2
  secondes, après quoi la requête est refusée avec `400`.
- `maxItems` : 1 à 10 000 (50 par défaut).
- Longueurs : `pattern` et `usernameTemplate` jusqu'à 256 caractères, `regexPattern` jusqu'à 512,
  `rawText` jusqu'à 1 000 000.
- `checkConflicts` recherche chaque identifiant dans l'annuaire. Si l'annuaire est injoignable,
  la requête échoue au lieu de répondre « aucun conflit ».

## Groupes

| Action | Permission | Point de terminaison |
| --- | --- | --- |
| Lister / rechercher | `groups.read` | `GET /api/v1/groups?filter=&pageSize=&pageToken=` |
| Lire un groupe | `groups.read` | `GET /api/v1/groups/{id}` |
| Créer | `groups.manage` | `POST /api/v1/groups` |
| Renommer, déplacer, décrire, définir les membres | `groups.manage` | `PUT /api/v1/groups/{id}` |
| Supprimer | `groups.manage` | `DELETE /api/v1/groups/{id}` |

- Liste les `group` AD, `groupOfNames` et `groupOfUniqueNames` sous le DN de base. Les entrées
  `posixGroup` sont utilisées pour l'appartenance aux rôles mais **ne sont pas listées** ici.
- La recherche vérifie chaque terme par rapport au nom, au DN ou à la description (tous les termes
  doivent correspondre). Les DN des membres ne sont pas recherchés.
- Les membres sont des DN. **L'enregistrement remplace toute la liste des membres** par celle
  envoyée. Un `groupOfNames` ne pouvant pas être laissé vide (règle de schéma), l'API refuse une
  liste vide pour ce type.
- Créer écrit un `groupOfNames` avec au moins un membre. Dans AD, il ne s'agit **pas d'un groupe
  de sécurité** ; voir [Annuaires](directories.md#groups).
- Modifier ou supprimer un groupe associé à un rôle que vous ne détenez pas entièrement, ou un
  groupe protégé, est refusé. Il en va de même pour le renommage d'un groupe vers un nom utilisé par
  une correspondance plus privilégiée.
- Avec le fournisseur Windows `ActiveDirectory`, chaque point de terminaison des groupes répond
  `501`.

## Unités d'organisation

| Action | Permission | Point de terminaison |
| --- | --- | --- |
| Lister / rechercher | `orgunits.read` | `GET /api/v1/organizational-units?filter=&pageSize=&pageToken=` |
| Lire une unité | `orgunits.read` | `GET /api/v1/organizational-units/{id}` |
| Créer | `orgunits.manage` | `POST /api/v1/organizational-units` |
| Renommer, déplacer, décrire | `orgunits.manage` | `PUT /api/v1/organizational-units/{id}` |
| Supprimer | `orgunits.manage` | `DELETE /api/v1/organizational-units/{id}` |

- Une liste plate (nom, DN, DN parent, description), pas une arborescence.
- Le parent peut être n'importe quel conteneur à l'intérieur du DN de base, y compris ceux qui ne
  figurent pas dans la liste (le DN de base lui-même, ou `CN=Users` d'AD lorsque le DN de base est
  le domaine). Un parent en dehors de celui-ci renvoie `400` ; il en va de même pour les groupes et
  les ordinateurs créés ou déplacés.
- La suppression d'une unité contenant encore des entrées est refusée par l'annuaire : `409`. Rien
  n'est supprimé récursivement.
- Le renommage ou le déplacement d'une unité est évalué selon ce qu'elle contient, car tout ce qui
  se trouve en dessous se déplace avec elle : un groupe associé à un rôle que vous ne détenez pas,
  ou tout objet privilégié de l'annuaire, entraîne un `403` sauf si vous détenez toutes les
  permissions, et l'unité contenant le compte de liaison n'est ni renommée ni déplacée du tout. Voir
  [cibles protégées](access-control.md#protected-targets).
- L'`id` est dérivé du DN ; il change donc lors d'un renommage ou d'un déplacement.

## Ordinateurs

| Action | Permission | Point de terminaison |
| --- | --- | --- |
| Lister / rechercher | `computers.read` | `GET /api/v1/computers?filter=&pageSize=&pageToken=` |
| Lire un ordinateur | `computers.read` | `GET /api/v1/computers/{id}` |
| Pré-créer un compte | `computers.manage` | `POST /api/v1/computers` |
| Renommer, déplacer, décrire, définir le nom DNS, activer/désactiver | `computers.manage` | `PUT /api/v1/computers/{id}` |
| Supprimer | `computers.manage` | `DELETE /api/v1/computers/{id}` |

- Liste les entrées AD `computer` et RFC 4519 `device`. Affiche le nom, le DN, le nom DNS, le
  système d'exploitation et sa version, la description et l'état d'activation (`null` pour les
  entrées `device`, qui n'en ont pas).
- La recherche porte sur le nom, le DN, la description, le nom DNS et le système d'exploitation.
- Ces actions gèrent **les entrées d'annuaire, pas les machines.** La création pré-crée un compte
  qu'une machine peut réclamer lors de sa jonction au domaine ; le renommage ne renomme pas la
  machine ; **la suppression révoque la relation d'approbation d'une machine jointe** et elle doit
  rejoindre le domaine.
- L'activation/désactivation bascule uniquement le bit `ACCOUNTDISABLE` de `userAccountControl`.
- Les contrôleurs de domaine (en lecture-écriture ou en lecture seule), les objets système
  critiques et les ordinateurs appartenant à un groupe protégé ou ayant `adminCount` ne sont
  modifiés et supprimés que par une personne détenant toutes les permissions : `403` sinon.
- La création échoue avec OpenLDAP ; voir [Annuaires](directories.md#computers-1).

## Annuaires (fournisseurs)

`providers.manage` · `/api/v1/providers` · console : *Fournisseurs LDAP*

Ajouter, modifier, désactiver et supprimer des annuaires stockés en base de données. Champs : nom,
hôte, port, sécurité (`Ldaps`/`StartTls`/`None`), type de fournisseur, hôtes de basculement, DN de
base, compte de liaison, mot de passe de liaison (en écriture seule ; jamais renvoyé), filtre de
recherche utilisateur, taille de page, actif.

- Le mot de passe de liaison est chiffré avec `Encryption:Key` avant d'être stocké.
- Modifier l'hôte, le port ou les hôtes de basculement exige à nouveau le mot de passe, tout comme
  le passage de la sécurité à `None`.
- `GET /api/v1/providers/selectable` est **anonyme** (pour le sélecteur de connexion), ne renvoie
  que les identifiants et les noms des annuaires actifs, et est soumis à la limitation de débit
  (`providers-selectable`, 30 par minute).
- La console signale les annuaires utilisant `None` comme *non chiffré*.

Détails : [Annuaires → Plusieurs annuaires](directories.md#several-directories).

## Correspondances de rôles et autorisations des rôles

`roles.manage` · `/api/v1/role-mappings`, `/api/v1/roles` · console : *Correspondances de rôles*, *Rôles*

Associer des groupes d'annuaire (par DN) à des rôles, globalement ou par annuaire, et choisir ce que
chaque rôle peut faire. Admin est fixe. Voir [Contrôle d'accès](access-control.md).

## Limites de débit

`ratelimits.manage` · `/api/v1/rate-limit-settings` · console : *Limitation de débit*

Limites à fenêtre fixe, ajustables sans redémarrage (prises en compte dans les 30 secondes) : par
adresse client et, pour la connexion, également par compte.

| Politique | S'applique à | Par défaut |
| --- | --- | --- |
| `auth-login` | `/api/v1/auth/login`, `/api/v1/auth/register` | 5 requêtes / 60 s |
| `providers-selectable` | `/api/v1/providers/selectable` | 30 requêtes / 60 s |
| `auth-login-account` | `/api/v1/auth/login`, par identifiant et annuaire, depuis n'importe quelle adresse | 5 connexions **échouées** / 900 s, puis `429` avec `Retry-After` jusqu'à la fin de la fenêtre ; une connexion réussie remet le compteur à zéro |

Chacune dispose de `permitLimit`, `windowSeconds`, `queueLimit` (requêtes mises en attente plutôt
que refusées, 0 par défaut) et `enabled`. Au-delà de la limite : `429` avec un message et
`Retry-After`.

L'adresse client est l'adresse TCP du pair, ou la valeur `X-Forwarded-For` provenant d'un proxy
répertorié dans `ReverseProxy`. Derrière un proxy non répertorié, tout le monde partage le même
quota.

## Journal d'audit

`audit.read` · `GET /api/v1/audit-events?pageSize=&pageToken=` · console : *Journal d'audit*, et le
tableau de bord

Écrit pour chaque connexion et pour chaque commande qui modifie l'annuaire ou les paramètres de
l'application, **qu'elle ait été autorisée, refusée ou qu'elle ait échoué**. Du plus récent au plus
ancien.

| Champ | |
| --- | --- |
| `eventType` | L'opération, par ex. `CreateUser`, `UpdateGroup`, `DeleteComputer`, `UpsertRateLimitSettings` |
| `actor` | Qui : le compte connecté, ou pour une tâche en masse en file d'attente la personne qui l'a mise en file. Jamais lu depuis le corps de la requête. |
| `objectId`, `objectDn` | Ce sur quoi l'action a porté, lorsque connu |
| `action`, `details` | Description, y compris le type d'erreur et le message en cas d'échec |
| `success` | Si l'opération a abouti |
| `timestamp` | UTC |

Les lots en masse génèrent une entrée pour le lot et une par ligne. Le journal d'audit réside dans
la même base de données que tout le reste et est écrit par le même processus ; il enregistre ce qui
s'est passé, mais n'est pas infalsifiable.

## Console

La console React dans `frontend/`. En développement, elle tourne sur <http://localhost:5500> ; dans
le conteneur, elle est servie par nginx sur le port 8080.

| Écran | Affiche | Requiert |
| --- | --- | --- |
| Connexion | identifiant, mot de passe, sélecteur d'annuaire, langue ; un champ d'adresse d'API sur le serveur de développement uniquement | — |
| Tableau de bord | compteurs (utilisateurs, annuaires, correspondances de rôles, groupes, unités), derniers événements d'audit ; les vignettes que le rôle ne peut pas voir l'indiquent | quelconque |
| Utilisateurs | recherche, création, modification, suppression, attributs bruts ; onglet *Opérations en masse* avec le générateur | `users.read` et plus |
| Groupes | liste, recherche, création, modification, membres, suppression | `groups.read` |
| Unités d'organisation | liste, recherche, création, renommage/déplacement, suppression | `orgunits.read` |
| Ordinateurs | liste, recherche, pré-création, modification, activation/désactivation, suppression | `computers.read` |
| Fournisseurs LDAP | annuaires enregistrés en base de données | `providers.manage` |
| Correspondances de rôles, Rôles | correspondances groupe → rôle ; rôle → permissions | `roles.manage` |
| Limitation de débit | les deux politiques | `ratelimits.manage` |
| Journal d'audit | événements paginés | `audit.read` |

Le pied de la barre latérale contient le sélecteur de thème (clair/sombre), le sélecteur de langue
et la déconnexion (qui oublie le jeton dans le navigateur ; le jeton lui-même reste valide jusqu'à
son expiration).

Les menus et boutons sont masqués selon le rôle par commodité uniquement. L'API fait respecter
toutes les règles.

## Langues

Anglais (par défaut), russe, kazakh, allemand, espagnol, français, chinois, arabe et hébreu.
L'arabe et l'hébreu inversent la mise en page en miroir.

La console envoie la langue choisie dans `Accept-Language`, si bien que les propres messages de l'API
(erreurs, validation) reviennent également dans cette langue. Tout client d'API peut faire de même.

Les traductions autres que l'anglais et le russe sont issues d'une traduction automatique. L'ajout
d'une langue correspond à un dictionnaire dans `frontend/src/lib/i18n/` et à trois fichiers `.resx`
côté API ; les deux côtés font échouer la compilation ou les tests si un message manque.
