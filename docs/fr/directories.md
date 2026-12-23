---
title: Annuaires
parent: Français
nav_order: 7
lang: fr
description: >-
  Gérer Active Directory et OpenLDAP avec Nelsar.Axia : LDAPS et StartTLS, plusieurs
  annuaires simultanément, basculement, et ce qui est lu et écrit.
---

# Annuaires

Comment l'application se connecte aux serveurs Active Directory et LDAP, comment elle fonctionne
avec plusieurs annuaires à la fois, ce qu'elle lit et ce qu'elle écrit. Ce dernier point est le
plus important avant de la faire pointer vers la production.

## Annuaires pris en charge

| Annuaire | Lecture, recherche, connexion | Gestion | Notes |
| --- | --- | --- | --- |
| **OpenLDAP** | oui | utilisateurs, groupes, unités, ordinateurs (avec un schéma de type AD) | |
| **Active Directory** | oui | utilisateurs, groupes, unités, ordinateurs | Les comptes et les groupes sont créés avec les types natifs d'AD `user` et `group` de sécurité. |
| **Samba AD** | oui | comme Active Directory | Testé en CI avec Samba 4.22. Voir [Samba AD](#samba-ad). |
| **Novell eDirectory** | oui | comme OpenLDAP | Moins testé. |
| Autres serveurs LDAP v3 | probable | probable | Tout serveur prenant en charge les entrées `person`, la liaison simple et la pagination RFC 2696. |

## Types de fournisseurs

| | `StandardLdap` | `ActiveDirectory` |
| --- | --- | --- |
| Bibliothèque | Novell LDAP (RFC 4511) | `System.DirectoryServices` |
| OS | quelconque | **Windows uniquement** ; le démarrage est refusé ailleurs |
| Annuaires | AD, Samba AD, OpenLDAP, eDirectory | AD |
| Sécurité de connexion | LDAPS, StartTLS, None | LDAPS, None (pas de StartTLS) |
| Groupes | complet | `501 Not Implemented` |
| Recommandé | **oui** | non |

Le reste de cette page concerne `StandardLdap`, sauf mention contraire.

## Sécurité de connexion

| `Security` | Port | Sur le réseau |
| --- | --- | --- |
| `Ldaps` (par défaut) | 636 | TLS dès le premier octet. |
| `StartTls` | 389 | Connexion en clair mise à niveau avec StartTLS ; échoue si la mise à niveau échoue, ne se replie jamais en clair. |
| `None` | 389 | LDAP en clair. **Le mot de passe de chaque utilisateur à la connexion, ainsi que le mot de passe de liaison à chaque connexion, transitent en clair sur le réseau.** Journalisé comme avertissement à chaque fois. |

La connexion est une liaison simple avec le mot de passe de l'utilisateur. C'est pourquoi TLS est
encore plus important ici que pour la plupart des clients LDAP.

**Les certificats sont toujours vérifiés.** Le certificat du serveur doit remonter jusqu'à une
autorité de certification (CA) approuvée par l'hôte ou indiquée dans `Ldap:TrustedCaCertificatePath`,
et doit nommer l'hôte auquel l'API se connecte. Aucun paramètre ne permet d'ignorer l'une ou
l'autre vérification. Pour approuver une CA interne sans l'installer à l'échelle du système :

```jsonc
"Ldap": { "TrustedCaCertificatePath": "/etc/nelsar-axia/corp-ca.pem" }
```

Le fichier peut contenir le certificat de la CA ou, pour un serveur auto-signé, le propre certificat
du serveur. Un seul fichier s'applique à tous les annuaires `StandardLdap`, y compris ceux stockés
en base de données.

La révocation (CRL/OCSP) n'est pas vérifiée. Voir
[SECURITY.md](https://github.com/Nelsar/Axia/blob/main/SECURITY.md#known-limitations).

**Active Directory** nécessite un certificat sur ses contrôleurs de domaine pour LDAPS (AD CS ou
toute CA approuvée par l'hôte de l'API). AD n'accepte les changements de mot de passe (`unicodePwd`)
que sur une connexion chiffrée ; ainsi, `Security=None` sur AD fait échouer la définition de mot
de passe.

Les ports **Global Catalog** 3268 et 3269 sont acceptés en lecture. Toute écriture est refusée avec
un message explicite, car le catalogue global est en lecture seule.

## Plusieurs annuaires

Une seule instance peut desservir plusieurs annuaires : deux forêts AD, AD et OpenLDAP, un
annuaire de test et un annuaire de production.

### D'où viennent les annuaires

| Source | Géré via | Mot de passe de liaison | Affiché dans le sélecteur de connexion |
| --- | --- | --- | --- |
| Section `Ldap` | configuration | configuration / environnement | sous le nom « default » (sans identifiant) |
| Lignes en base de données | `/api/v1/providers`, console → *Fournisseurs LDAP* | chiffré avec `Encryption:Key` | oui, lorsqu'il est actif |
| Sections `Ldap:Providers:{id}` | configuration | configuration / environnement | non |

Un annuaire en base de données possède : un nom, un hôte, un port, une sécurité, un type de
fournisseur, des hôtes de basculement, un DN de base, un compte et un mot de passe de liaison, un
filtre de recherche d'utilisateurs, une taille de page et un indicateur actif. Un annuaire inactif
ne peut être ni utilisé ni sélectionné.

Une base de données vierge ne contient aucune ligne d'annuaire : seul l'annuaire par défaut existe
tant qu'on n'en ajoute pas un. (L'API écrit également une ligne dans une table héritée
`LdapConfigurations` au premier démarrage, pointant vers `localhost:389`. Rien ne la lit ; ce n'est
pas un annuaire et elle n'apparaît nulle part.)

### Choisir un annuaire par requête

L'en-tête `X-LDAP-Provider-Id` désigne l'annuaire, par le GUID de la ligne ou la clé
`Ldap:Providers:{id}`.

- **Aucun en-tête** : l'annuaire par défaut (section `Ldap`).
- **À la connexion** : l'en-tête choisit l'annuaire auprès duquel les identifiants sont vérifiés. La
  console affiche un sélecteur lorsqu'il y en a plusieurs (elle lit
  `GET /api/v1/providers/selectable`, anonyme et soumis à la limitation de débit, qui ne renvoie que
  les identifiants et les noms).
- **Après la connexion** : le jeton est lié à l'annuaire sur lequel la connexion a eu lieu. Une
  requête désignant un autre annuaire est refusée et n'est jamais servie par un autre annuaire.
  L'omission de l'en-tête est acceptée.

Les échecs sont distingués :

| Situation | Statut |
| --- | --- |
| Identifiant d'annuaire inconnu ou inactif | `400` |
| Annuaire mal configuré (par ex. port incompatible avec la sécurité) | `502` |
| Aucun hôte de l'annuaire joignable | `502` |

### Basculement

Les *hôtes de basculement* d'un annuaire (séparés par des virgules) sont essayés dans l'ordre
après l'hôte principal, chacun avec une sonde de connexion TCP de 2 secondes. Le premier qui répond
est utilisé. La réponse est mise en cache pendant 30 secondes ; un échec est mis en cache pendant
5 secondes, afin qu'un annuaire hors service ne soit pas sondé à chaque requête.

Modifier l'hôte, le port ou les hôtes de basculement d'un annuaire **oblige à saisir à nouveau son
mot de passe de liaison**. Sinon, le mot de passe enregistré serait envoyé vers ce que désigne la
nouvelle adresse. Passer sa sécurité à `None` l'exige aussi : le mot de passe enregistré
transiterait autrement sans chiffrement sur le réseau. Passer entre `Ldaps` et `StartTls`, ou
activer le chiffrement, ne l'exige pas.

Les annuaires créés avant l'existence de LDAPS ont été définis sur `None` par la migration
`AddProviderSecurity` afin qu'ils continuent de fonctionner. La console les signale comme *non
chiffrés*.

## Ce que l'application lit

### Comptes

- Un compte est toute entrée ayant `objectClass=person` qui n'est **pas** `computer` ou `contact`.
  Les ordinateurs et les contacts sont exclus de toute recherche, liste et écriture d'utilisateurs.
- La connexion recherche l'identifiant sous le DN de base, en essayant tour à tour :
  `Ldap:UserSearchFilter` (`{0}` étant remplacé par l'identifiant échappé), puis `mail`,
  `userPrincipalName`, `sAMAccountName` et `uid` égaux à l'identifiant, et, pour un identifiant
  `user@domain`, `sAMAccountName` ou `uid` égal à la partie précédant `@`. Cette dernière étape
  concerne les comptes AD qui s'authentifient par UPN implicite sans porter d'attribut
  `userPrincipalName`. Le mot de passe est ensuite vérifié par liaison sur la première entrée de
  compte trouvée. Si deux comptes partagent un identifiant ou une adresse, le premier trouvé
  l'emporte ; veillez donc à ce qu'ils restent uniques.
- Attributs lus : `cn`, `displayName`, `mail`, `uid`, `sAMAccountName`, `userPrincipalName`,
  `memberOf`, `objectClass`, `adminCount`, `objectSid`.
- `GET /api/v1/users/{id}/attributes` renvoie tous les attributs de l'entrée, les attributs liés
  aux secrets (mots de passe, LAPS) étant listés par leur nom sans leur valeur.

### Appartenance aux groupes

L'appartenance, tant pour les rôles que pour l'affichage, est lue des deux côtés, si bien qu'un
annuaire sans l'overlay `memberof` fonctionne également :

| Classe de groupe | Attribut d'appartenance | Correspondance par |
| --- | --- | --- |
| `group` AD, `groupOfNames` | `member` | DN du compte |
| `groupOfUniqueNames` | `uniqueMember` | DN du compte |
| `posixGroup` | `memberUid` | identifiant du compte |
| quelconque | le propre attribut `memberOf` du compte | DN du groupe |

**Les groupes imbriqués ne sont pas suivis.** Associez le groupe dont un compte est directement
membre.

`memberUid` désigne un identifiant, et non une entrée, et il reste dans le groupe après la
suppression du compte. La création d'un compte dont l'identifiant figure encore dans un `posixGroup`
est donc refusée avec `409`, car le nouveau compte rejoindrait ce groupe — et détiendrait son rôle —
dès sa première connexion. Retirez d'abord l'identifiant du groupe ou utilisez une autre adresse.

### Listes

Les listes portant sur tout l'annuaire (tous les utilisateurs, groupes, unités, ordinateurs)
utilisent les résultats paginés RFC 2696, avec une taille de page `UserSearchPageSize` (500). Elles
lisent tout l'annuaire et paginent le résultat pour le client. Lorsque l'annuaire interrompt une
liste en cours de route, les pages déjà lues sont renvoyées avec `isComplete: false` au lieu d'être
présentées comme l'ensemble complet. Les causes habituelles sont une limite de taille ou de temps
côté serveur, ou une perte de connexion.

### Ordinateurs

Entrées ayant `objectClass=computer` (AD) ou `objectClass=device` (RFC 4519, utilisé par OpenLDAP
pour les imprimantes et les équipements). Pour les entrées `device`, le système d'exploitation et
l'état activé sont signalés comme vides/`null`, sans être devinés.

## Ce que l'application écrit

Tout est écrit avec le compte de liaison. Les noms distinctifs et les valeurs de filtre sont
échappés.

### Mots de passe

Définis de la manière dont l'annuaire les hache, jamais comme un attribut en clair. La méthode est
détectée à partir du root DSE de l'annuaire :

| Ce que l'annuaire annonce | Méthode |
| --- | --- |
| Capacités AD | remplacement de `unicodePwd` (connexion chiffrée requise) |
| Opération étendue Password Modify (RFC 3062) | Password Modify |
| ni l'un ni l'autre | refusé : aucun mot de passe n'est écrit |

Lorsqu'un nouveau compte est créé et que son mot de passe est ensuite refusé (par exemple par la
stratégie), le compte incomplet est supprimé aussitôt.

### Nouveaux comptes

`POST /api/v1/users`, les lignes de création en masse et l'auto-inscription créent tous un compte,
puis définissent son mot de passe. Le type de compte est déterminé par le root DSE de l'annuaire :
Active Directory, qu'il s'agisse de Windows ou de Samba, l'indique dans `supportedCapabilities`.

Dans Active Directory :

```
dn: CN=<name>,<Ldap:BaseDn>
objectClass: top, person, organizationalPerson, user
cn, displayName: <name>
sn: <last word of name>
mail: <e-mail>
sAMAccountName: <local part of the e-mail>
```

AD le crée désactivé ; une fois le mot de passe défini, `userAccountControl` passe à `512`
(`NORMAL_ACCOUNT` : activé, mot de passe requis). L'identifiant doit être un `sAMAccountName`
valide — au plus 20 caractères, aucun parmi `" / \ [ ] : ; | = , + * ? < >` — faute de quoi il est
refusé avec `400` avant toute écriture. Un nom déjà pris dans le DN de base renvoie `409`.

Ailleurs :

```
dn: uid=<local part of the e-mail>,<Ldap:BaseDn>
objectClass: top, person, organizationalPerson, inetOrgPerson
cn, displayName: <name>
sn: <last word of name>
mail: <e-mail>
uid: <local part>
```

- Les nouveaux comptes vont toujours dans le **DN de base**, pas dans une UO choisie.
  Déplacez-les ensuite avec les outils de votre annuaire.
- Si le mot de passe est refusé, ou si le compte ne peut pas être activé, l'entrée incomplète est
  supprimée aussitôt.

### Modifications de compte

| Modification | Attribut |
| --- | --- |
| Nom | `displayName` |
| E-mail | `mail` uniquement. Le RDN et `uid` restent identiques, donc l'identifiant ne change pas. |
| Mot de passe | comme ci-dessus |
| Suppression | l'entrée |

Les comptes sont toujours adressés par leur DN, jamais en recherchant à nouveau un identifiant ou
une adresse.

### Groupes

- La création, dans Active Directory, écrit `objectClass: top, group` avec `cn`, `sAMAccountName`
  (le même nom), `groupType: -2147483646` — un groupe de sécurité global, ce que créent les outils
  natifs d'AD — et les membres. Ailleurs, `objectClass: top, groupOfNames` avec `cn` et les
  membres. Dans les deux cas, au moins un membre est requis, ainsi qu'une `description` si elle est
  fournie.
- Renommer un groupe AD modifie son `cn`, pas son `sAMAccountName` (son nom antérieur à Windows 2000).
- Le renommage, le déplacement, la description et l'appartenance fonctionnent sur `group` d'AD
  ainsi que sur `groupOfNames` et `groupOfUniqueNames`. L'enregistrement des membres **les remplace
  intégralement** par la liste envoyée.

### Unités d'organisation

`objectClass: top, organizationalUnit` avec `ou` et `description`. Le renommage et le déplacement
sont des opérations LDAP ModDN. La suppression d'une unité contenant encore des entrées est refusée
par l'annuaire et signalée par `409` ; rien n'est supprimé récursivement.

### Ordinateurs

La création écrit la structure d'AD :

```
objectClass: top, person, organizationalPerson, user, computer
cn: <name>
sAMAccountName: <name>$
userAccountControl: 4096           (WORKSTATION_TRUST_ACCOUNT)
description, dNSHostName           (when given)
```

Cela *prépare* un compte qu'une machine pourra réclamer lorsqu'elle rejoindra le domaine. Cela ne
joint pas une machine au domaine. Sur OpenLDAP, la classe `computer` doit exister dans le schéma,
et `person` d'OpenLDAP exige `sn`, qui n'est pas écrit, si bien que **la création d'ordinateurs
échoue sur OpenLDAP** (`502`). Tout le reste fonctionne.

L'activation et la désactivation basculent le bit `0x2` de `userAccountControl`, en laissant les
autres indicateurs intacts. Le renommage met à jour `cn` et `sAMAccountName`. **Supprimer un compte
d'ordinateur révoque la relation d'approbation de la machine jointe** ; elle doit rejoindre le
domaine à nouveau.

### Ce qui n'est jamais modifié

- Le compte de liaison lui-même (`Ldap:AdminUsername`), par qui que ce soit.
- Tout élément privilégié — dans Active Directory, l'un de ses groupes protégés, identifié par SID,
  ou un membre de l'un d'eux quel que soit le niveau d'imbrication, ou tout objet portant
  `adminCount=1` ; ou un groupe figurant dans `DirectoryProtection:ProtectedGroups` et ses membres —
  sauf par un appelant détenant toutes les permissions.

Voir [Contrôle d'accès](access-control.md#cibles-protégées).

## Préparer un annuaire

### Active Directory

1. LDAPS sur les contrôleurs de domaine, avec un certificat dont le nom correspond à l'adresse à
   laquelle l'API se connecte.
2. Un compte de service pour la liaison (voir
   [Production → Le compte de liaison](production.md#le-compte-de-liaison)), pas un Domain Admin.
3. Des groupes de sécurité pour les rôles (par ex. `Axia-Admins`, `Axia-Editors`). Ajoutez-y les
   personnes directement ; l'imbrication n'est pas suivie.
4. `RoleMappings:GroupDns:Admin` défini sur le DN du groupe des administrateurs.
5. `UserSearchFilter` : la valeur par défaut convient. Les ordinateurs et les contacts sont exclus
   de la connexion par l'API elle-même, quel que soit le filtre.
6. `UserSearchPageSize` inférieur ou égal à `MaxPageSize` d'AD (1000).

### Samba AD

Un contrôleur de domaine Samba est vu comme Active Directory par l'API, via
`ProviderType: StandardLdap` : les étapes ci-dessus s'appliquent, tout comme tout ce que cette page
indique au sujet d'AD. Ce qui diffère :

1. **LDAPS ou StartTLS.** Samba refuse par défaut une liaison simple sur LDAP en clair
   (`ldap server require strong auth = yes`), si bien que `Security: None` échoue à la liaison ;
   laissez ce réglage ainsi.
2. **Le certificat.** Samba en génère un auto-signé lors de son premier démarrage, dans
   `/var/lib/samba/private/tls/`, pour le seul nom du serveur. Connectez-vous sous ce nom et
   approuvez son fichier `ca.pem` avec `Ldap:TrustedCaCertificatePath`, ou — mieux encore —
   fournissez à Samba un certificat issu de votre CA comportant tous les noms que l'API peut
   utiliser (`tls certfile`, `tls keyfile`, `tls cafile` dans `smb.conf`).
3. **La délégation** se configure avec `samba-tool dsacl set`, ou avec ADUC sous Windows connecté au
   contrôleur de domaine Samba, comme pour Windows AD. Le compte de liaison ne doit toujours pas
   être un Domain Admin.
4. **Pas de SDProp.** Samba ne définit jamais `adminCount` sur un administrateur créé après la
   création du domaine ([bogue Samba 13954](https://bugzilla.samba.org/show_bug.cgi?id=13954)). L'API
   ne s'appuie pas dessus : les groupes protégés sont trouvés par leur SID et leurs membres par la
   règle AD de chaîne d'appartenance, et Samba répond aux deux.
5. **Un mot de passe réinitialisé** n'invalide pas l'ancien immédiatement : Samba accepte le mot de
   passe précédent pendant `old password allowed period` minutes, 60 par défaut.
6. `ProviderType: ActiveDirectory` (`System.DirectoryServices` de Windows) n'est pas testé avec
   Samba ; utilisez `StandardLdap`.

[`deploy/dev/samba`](https://github.com/Nelsar/Axia/tree/main/deploy/dev/samba) déploie un
contrôleur de domaine Samba avec des comptes de démonstration ; la CI exécute `SambaAdTests` dessus
à chaque pull request. Voir [Annuaire de test local](local-directory.md#samba-ad).

### OpenLDAP

1. TLS (`olcTLSCertificateFile`, etc.) et `Security: Ldaps` ou `StartTls`.
2. Un compte de liaison disposant d'un accès en écriture aux sous-arborescences qu'il gère, via
   des ACL. Évitez de vous lier avec le DN racine de la base en production : il contourne les ACL
   et les limites.
3. L'opération étendue Password Modify (activée par défaut dans `slapd`), afin que les mots de
   passe soient hachés par le serveur.
4. Des groupes de rôles (`groupOfNames` est le plus simple).
5. `DirectoryProtection:ProtectedGroups` listant les groupes dont les membres administrent
   l'annuaire, ainsi que le groupe Admin.
6. Pour les comptes d'ordinateur, un schéma incluant la classe `computer` d'AD.
   [`deploy/dev/ad-schema.ldif`](https://github.com/Nelsar/Axia/blob/main/deploy/dev/ad-schema.ldif)
   en fournit un. Tenez compte de la limitation sur `sn` mentionnée plus haut.
