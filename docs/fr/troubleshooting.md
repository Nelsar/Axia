---
title: Dépannage
parent: Français
nav_order: 12
lang: fr
description: >-
  Refus de démarrage de Nelsar.Axia, échecs de connexion et listes incohérentes, avec leurs causes.
---

# Dépannage

Identifiez le symptôme, puis la cause. Pour toute requête en échec, l'en-tête `X-Correlation-ID` de la réponse
permet de retrouver chaque ligne de journal qu'elle a produite : voir [Exploitation → Suivre une requête](operations.md#suivre-une-requête).

## L'API ne démarre pas

Les dernières lignes du journal nomment le paramètre en cause. Les cas les plus courants :

### Aucun mappage de rôle n'accorde le rôle Admin

```
[ERR] Role mapping … names its group as 'Administrators' and grants Admin to nobody: mappings by name are ignored. …
[FTL] … No role mapping grants the Admin role by distinguished name, so nobody could administer this application. …
```

**Cause.** Aucun mappage ne désigne le groupe Admin par son DN. Soit `RoleMappings:GroupDns:Admin` n'est pas
défini, soit la base de données contient des mappages issus d'une version antérieure qui nomment les groupes par CN (`Administrators`),
ce qui est ignoré.

**Correctif.** Définissez le véritable DN du groupe Admin et redémarrez :

```bash
RoleMappings__GroupDns__Admin="CN=Axia-Admins,OU=Groups,DC=corp,DC=example,DC=com"
```

Au démarrage suivant, les mappages globaux par nom pour les rôles que vous listez sont convertis vers ces DN, une seule fois.

**Vérifiez l'exactitude du DN.** L'API contrôle le format, pas l'existence du groupe. Un DN erroné est enregistré
dans la base de données, l'API démarre, et personne ne peut l'administrer. Pour trouver le DN d'un groupe :

```bash
# Active Directory (PowerShell)
Get-ADGroup Axia-Admins | Select-Object DistinguishedName
# tout annuaire LDAP
ldapsearch -H ldaps://dc01.corp.example.com -D 'svc-axia@corp.example.com' -W \
  -b 'DC=corp,DC=example,DC=com' '(cn=Axia-Admins)' dn
```

**Un mauvais DN a été enregistré ?** Corrigez-le avec un compte disposant de `roles.manage`, ou directement dans la base de données :

```bash
sqlite3 nelsar-axia.db "SELECT Id, GroupName, RoleName FROM RoleMappings;"
sqlite3 nelsar-axia.db "UPDATE RoleMappings SET GroupName='cn=axia-admins,ou=groups,dc=example,dc=org' WHERE RoleName='Admin';"
```

Sur une base de données de développement, vous pouvez aussi supprimer le fichier et laisser l'API le recréer.

**Remarque sur les valeurs d'exemple.** Une valeur générique telle que `"<DN of the admins group>"` est sans danger : ce n'est pas un
DN, le démarrage est donc refusé avant toute écriture. Un DN inventé mais syntaxiquement valide ne l'est pas.

### `RoleMappings:GroupDns:X is '…', which is not a distinguished name`

La valeur doit être un DN complet (`CN=…,OU=…,DC=…`), et non un nom de groupe.

### `Jwt:Key …` / `Encryption:Key …`

Clé manquante, valeur générique (`CHANGE_ME…`), trop courte ou (pour `Encryption:Key`) qui n'est pas un encodage base64 de 16, 24
ou 32 octets. Générez-les :

```bash
openssl rand -base64 48   # Jwt:Key
openssl rand -base64 32   # Encryption:Key
```

### `Ldap:Security is Ldaps … and Ldap:Port is 389`

Configuration datant d'avant l'adoption de LDAPS par défaut. Choisissez : port 636 (LDAPS), `Security: StartTls`
sur le port 389, ou `Security: None` (LDAP en clair, mots de passe lisibles sur le réseau).

### Fournisseur `ActiveDirectory` sous Linux/macOS

`ProviderType=ActiveDirectory` nécessite Windows. Utilisez `StandardLdap`, qui fonctionne avec AD.

### `appsettings.Development.json` semble ignoré

Ce fichier n'est lu que lorsque `ASPNETCORE_ENVIRONMENT=Development`. Le profil de lancement `http` le définit ; le
profil `https` s'exécute en mode **Production**. `dotnet run` sans profil utilise le premier (`http`).

### Port déjà utilisé

Une autre instance de l'API est en cours d'exécution (`ss -ltnp | grep 5063`), ou le port 8080/5500 de la console est déjà occupé.

## Échec de connexion

| Réponse | Cause probable |
| --- | --- |
| `401` | Mot de passe incorrect, ou aucun compte ne correspond à l'identifiant. Les deux cas renvoient volontairement la même réponse. Vérifiez l'identifiant avec `ldapsearch` en utilisant le filtre de recherche. |
| `401` ou `502` pour tous les comptes | Vérifiez le compte de liaison (`Ldap:AdminUsername`/`AdminPassword`) : l'identifiant est recherché avec ce compte avant la liaison propre de l'utilisateur. Le journal contient l'erreur renvoyée par l'annuaire. |
| `429` « Too many requests » | Limite `auth-login` : 5 par minute et par adresse. Ou `auth-login-account` : 5 échecs de connexion sur ce compte en 15 minutes, quelle que soit la provenance. Attendez le délai `Retry-After`, ou augmentez la limite sous *Limites de débit*. Derrière un proxy absent de `ReverseProxy`, tous les utilisateurs partagent le même quota par adresse. |
| `502` « …no server configured » | `Ldap:Server` est vide et la requête n'a désigné aucun annuaire. |
| `502` injoignable | Problème réseau, pare-feu, hôte ou port incorrect, ou échec de la négociation TLS. |
| `400` concernant l'annuaire | `X-LDAP-Provider-Id` désigne un annuaire inconnu ou inactif. |
| Connexion réussie, mais uniquement avec le rôle `User` | Aucun mappage de rôle ne correspond aux groupes du compte. Vérifiez que le DN du mappage correspond au groupe auquel le compte appartient **directement** (l'imbrication n'est pas suivie) et que l'appartenance au groupe est visible : `GET /api/v1/users/{id}` affiche `groups`. |

### Erreurs TLS

- **Certificat non approuvé** : l'autorité de certification (CA) de l'annuaire n'est pas dans le magasin de l'hôte. Définissez
  `Ldap:TrustedCaCertificatePath` sur le fichier PEM de la CA.
- **Nom non concordant** : `Ldap:Server` doit correspondre à un nom présent dans le certificat. Une connexion par adresse IP à un
  certificat émis pour `dc01.corp.example.com` échoue ; utilisez le nom.
- **Échec de StartTLS** : le serveur ne le propose pas sur le port 389, ou son certificat échoue aux mêmes vérifications.
- La vérification ne peut pas être désactivée. Pour un environnement de test sans TLS, utilisez `Security: None` uniquement pour un annuaire
  situé sur le même hôte.

## Listes incomplètes ou incohérentes

### Exactement 1 000 entrées, `isComplete: false`

Le journal indique `Error enumerating LDAP … after 1000 entries. Size Limit Exceeded`. Deux causes
possibles :

- **La limite propre à l'application.** La bibliothèque LDAP envoie par défaut une limite de taille de 1000 à chaque
  recherche, et le serveur l'applique à l'ensemble d'un listage paginé. Les versions incluant
  `PagedSearchConstraints` dans `StandardLdapProvider` lèvent cette limite ; les versions antérieures arrêtent chaque liste à
  1000. Mettez à jour.
- **La limite du serveur pour le compte de liaison.** Augmentez-la (OpenLDAP `olcLimits … size.prtotal`, AD
  `MaxPageSize` / `MaxResultSetSize`) ou réduisez `UserSearchPageSize`.

### Moins d'entrées que prévu, `isComplete: false`

L'annuaire a interrompu la recherche : limite de temps, limite de taille ou connexion coupée. Le journal contient
l'erreur LDAP.

### Un groupe est manquant

Les entrées `posixGroup` ne sont pas listées (elles restent utilisées pour les rôles). Seuls les objets `group`, `groupOfNames`
et `groupOfUniqueNames` situés sous le DN de base le sont.

### Les tuiles du tableau de bord affichent « API unavailable » pour les groupes ou les unités

Problème connu : le tableau de bord demande 1 000 entrées par page pour les compter, alors que le maximum de l'API
est 200 ; celle-ci répond donc `400` (`Page size must be between 1 and 200` dans le journal). Les pages Groupes et
Unités d'organisation elles-mêmes fonctionnent.

## Les modifications sont refusées

| Réponse | Cause |
| --- | --- |
| `403` | Vous ne disposez pas de la permission requise, ou la cible est protégée : elle détient plus de privilèges que vous, appartient à l'un des groupes protégés d'Active Directory ou porte `adminCount`, figure dans `DirectoryProtection:ProtectedGroups`, ou est le compte de liaison. La ligne de journal du refus précise le motif. |
| `409` | Existe déjà ; ou suppression d'une unité contenant encore des entrées ; ou adresse e-mail déjà utilisée par un autre compte. |
| `502` « The directory rejected … » | L'annuaire a refusé l'écriture. Causes fréquentes : le compte de liaison n'a pas les droits nécessaires (délégation/ACL) ; une violation de schéma (par ex. création d'un ordinateur sur OpenLDAP, où `person` exige `sn`) ; un mot de passe rejeté par la politique de l'annuaire ; un port du catalogue global (Global Catalog), qui est en lecture seule. |
| `502` lors d'un changement de mot de passe sur AD | AD n'accepte `unicodePwd` que sur une connexion chiffrée : utilisez `Ldaps`. |
| `404` après un renommage | Les identifiants sont dérivés du DN ; relancez le listage pour obtenir le nouvel identifiant. |
| `501` | Groupes avec le fournisseur Windows `ActiveDirectory` ; utilisez `StandardLdap`. |

## Traitements par lots

- **Statut `404`** : l'API a redémarré ; les traitements en file d'attente résident en mémoire et sont perdus.
- **Des lignes échouent avec « not found for update »** : le champ `email` d'une ligne de mise à jour doit permettre de retrouver le compte.
- **Toutes les lignes échouent avec un message de permission** : le lot contient des lignes de création et vous n'avez pas
  `users.create`, ou des lignes de mise à jour et vous n'avez pas `users.update`.

## Annuaire de test local (`deploy/dev`)

- **`permission denied … docker.sock`** : votre utilisateur ne fait pas partie du groupe `docker`. Utilisez `sudo`, ou ajoutez
  l'utilisateur au groupe (`sudo usermod -aG docker $USER`, puis reconnectez-vous).
- **Les modifications de données n'apparaissent pas** : les fichiers LDIF ne sont chargés qu'au premier démarrage d'un annuaire vide :
  exécutez `down -v`, puis `up`.
- **Un compte désactivé réussit sa liaison avec `ldapsearch` mais ne peut pas se connecter** : c'est normal. OpenLDAP n'agit pas
  sur `userAccountControl` ; l'API lit cet attribut et refuse le compte.
- Plus d'informations dans [Annuaire de test local](local-directory.md#where-it-differs-from-real-active-directory).

## Tests

`SigningIn_ToADirectoryWithNoServer_IsAGatewayFailure_NotAnUnexpectedError` échoue lorsque votre fichier local
`Nelsar.Axia.Api/appsettings.json` définit `Ldap:Server` : le test s'attend à ce qu'aucun serveur par défaut ne soit configuré, et
l'hôte de test lit ce fichier. La CI ne possède pas ce fichier. Exécutez les tests après avoir mis le fichier de côté, ou ignorez
ce test en local.
