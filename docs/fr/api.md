---
title: API REST
parent: Français
nav_order: 10
lang: fr
description: >-
  L'API REST Nelsar.Axia pour Active Directory et LDAP : authentification, en-têtes,
  pagination, erreurs et tous les points de terminaison.
---

# API REST

Tous les points de terminaison se trouvent sous `/api/v1`. Les requêtes et les réponses sont au format JSON avec des noms de propriétés en camelCase.
En développement, la description OpenAPI et Swagger UI sont accessibles à l'adresse `/swagger` ; elles sont générées à partir
du code et correspondent donc toujours à celui-ci.

## Conventions

### Authentification

Connectez-vous, puis envoyez le jeton en tant que jeton Bearer :

```bash
TOKEN=$(curl -s -X POST http://localhost:5063/api/v1/auth/login \
  -H 'Content-Type: application/json' \
  -d '{"email":"admin.demo","password":"Axia-Demo-1"}' | jq -r .token)

curl -s http://localhost:5063/api/v1/users/search?filter=petrov \
  -H "Authorization: Bearer $TOKEN"
```

Les jetons ont une durée de validité définie par `Jwt:ExpiresInMinutes` (60). Il n'y a pas de renouvellement ; reconnectez-vous en cas de réponse `401`.

### En-têtes

| En-tête | Sens | Rôle |
| --- | --- | --- |
| `Authorization: Bearer <token>` | requête | Tous les points de terminaison sauf la connexion, l'inscription et `providers/selectable`. |
| `X-LDAP-Provider-Id: <id>` | requête | Annuaire cible. À la connexion : où vérifier le mot de passe. Ensuite : facultatif, et doit correspondre à l'annuaire pour lequel le jeton a été émis. |
| `Accept-Language: ru` | requête | Langue des messages dans les réponses : `en`, `ru`, `kk`, `de`, `es`, `fr`, `zh`, `ar`, `he`. |
| `X-Correlation-ID` | requête et réponse | Identifiant de requête. Renvoyé dans chaque réponse ; si vous en envoyez un (court, alphanumérique), il est utilisé. Mentionnez-le lorsque vous signalez un problème ; chaque ligne de journal de la requête le contient. |
| `Cache-Control: no-store`, `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy: no-referrer`, `Content-Security-Policy: default-src 'none'; frame-ancestors 'none'` | réponse | Sur chaque réponse, erreurs et refus inclus : rien de ce que renvoie l'API ne doit être mis en cache, analysé par reniflage (*sniffed*), intégré dans un cadre (*framed*) ou affiché. Il n'y a pas d'en-tête `Server`. |
| `Retry-After` | réponse | Sur les codes `429` et `503` : nombre de secondes avant que la requête ne soit acceptée. |

### Pagination

Les points de terminaison de liste pour les groupes, les unités d'organisation, les ordinateurs, la recherche d'utilisateurs et le journal d'audit acceptent :

| Paramètre | Par défaut | |
| --- | --- | --- |
| `filter` | — | Texte libre ; voir chaque point de terminaison |
| `pageSize` | `50` | 1–200 ; en dehors de cette plage, renvoie `400` |
| `pageToken` | — | Issu du `pageToken` de la page précédente |

et répondent :

```json
{
  "items": [ … ],
  "pageSize": 200,
  "pageToken": "MjAw",
  "hasMore": true,
  "isComplete": true
}
```

- Continuez à envoyer des requêtes avec le `pageToken` retourné jusqu'à ce que `hasMore` vaille `false`.
- Le jeton est opaque (aujourd'hui un décalage). Des entrées ajoutées ou supprimées entre deux pages peuvent décaler les résultats.
- `isComplete: false` signifie que l'annuaire a interrompu la lecture sous-jacente en cours de route (limite du serveur ou
  connexion perdue) : les éléments sont réels, mais l'ensemble ne couvre pas tout l'annuaire.

`GET /api/v1/users` fait exception : tout l'annuaire d'un seul coup, `{ "items": [...], "isComplete": true }`.

### Identifiants

Les utilisateurs, groupes, unités d'organisation et ordinateurs ont un `id` GUID dérivé de l'entrée, non stocké. Il change
lorsque l'entrée est renommée ou déplacée ; un identifiant périmé obtient `404`.

### Erreurs

Les erreurs comportent un corps JSON contenant un champ `message` lisible par un humain, dans la langue de la requête :

```json
{ "message": "The directory rejected the creation of the entry." }
```

Les échecs de liaison de modèle (champ requis manquant, type incorrect) utilisent à la place le format standard
de détails de problème de validation d'ASP.NET Core (`errors` par champ).

| Statut | Signification |
| --- | --- |
| `400` | Entrée invalide : erreur de validation, DN ou adresse mal formée, identifiant d'annuaire inconnu, lot vide. |
| `401` | Non connecté, jeton expiré ou invalide, ou mot de passe incorrect lors de la connexion. |
| `403` | Connecté, mais permission manquante ou cible protégée. N'indique pas quelle permission manque. |
| `404` | Entrée introuvable (ou identifiant périmé après un renommage). |
| `409` | Conflit avec l'état de l'annuaire : existe déjà, unité non vide, adresse déjà utilisée. |
| `429` | Limite de débit atteinte. `Retry-After` indique quand la fenêtre rouvre. |
| `501` | Non pris en charge par ce fournisseur (groupes sur `ActiveDirectory`). |
| `502` | L'annuaire : inaccessible, mal configuré ou a refusé l'opération. |
| `503` | La file d'attente des tâches en masse est pleine. Rien n'a été mis en file ; `Retry-After` indique quand renvoyer la requête. |
| `500` | Tout autre cas ; le message est générique et le détail figure dans le journal sous l'identifiant de corrélation. |

Les messages ne nomment jamais de compte ; ils sont également journalisés.

## Points de terminaison

Permission entre crochets. *anon* = aucun jeton requis.

### Authentification

| Méthode | Chemin | | |
| --- | --- | --- | --- |
| POST | `/auth/login` | anon, soumis à une limite de débit | Se connecter. |
| POST | `/auth/register` | anon, soumis à une limite de débit ; désactivé sauf si `Auth:AllowSelfRegistration` | Créer un compte. |
| GET | `/me/permissions` | connecté | Les permissions de l'appelant. |

`POST /auth/login`

```json
// requête
{ "email": "admin.demo", "password": "Axia-Demo-1" }

// 200
{
  "token": "eyJ…",
  "user": {
    "id": "e90883d9-…", "email": "admin.demo@example.org", "username": "admin.demo",
    "name": "Aigerim Admin", "role": "Admin",
    "dn": "uid=admin.demo,ou=people,dc=example,dc=org",
    "groups": [ "cn=axia-admins,ou=groups,dc=example,dc=org" ]
  },
  "permissions": [ "users.read", "users.list", … ]
}
```

`email` accepte n'importe quel identifiant de connexion. `401` si l'identifiant ou le mot de passe est incorrect, sans préciser lequel.

`POST /auth/register` : `{ "email", "name", "password" }` → `201` avec l'utilisateur.

### Utilisateurs

| Méthode | Chemin | Permission | |
| --- | --- | --- | --- |
| GET | `/users` | `users.list` | Tout le monde ; `{ items, isComplete }` |
| GET | `/users/search` | `users.read` | Paginé ; `filter` comparé à mail, noms, uid, sAMAccountName, UPN |
| GET | `/users/{id}` | `users.read` | Un utilisateur |
| GET | `/users/{id}/attributes` | `users.read` | `{ id, dn, attributes: [{ name, values, isBinary, isRedacted }] }` |
| POST | `/users` | `users.create` | `{ email, name, password }` → `201` |
| PUT | `/users/{id}` | `users.update` | `{ name, email?, password? }` → `200` |
| DELETE | `/users/{id}` | `users.delete` | `204` |
| POST | `/users/bulk/sync` | `users.bulk` (+ création/mise à jour) | Tableau de lignes → `207` avec les résultats par ligne |
| POST | `/users/bulk` | `users.bulk` (+ création/mise à jour) | Tableau de lignes → `202 { jobId }` |
| GET | `/users/bulk/status/{jobId}` | `users.bulk` | État de la tâche ; `404` si inconnue (ou perdue après un redémarrage) |
| POST | `/users/generate` | `users.generate` | Générateur d'identifiants |

Utilisateur :

```json
{ "id": "…", "email": "…", "username": "…", "name": "…", "role": "User", "dn": "…", "groups": [ "…" ] }
```

Ligne en masse : `{ "operation": "create" | "update", "email", "name", "password"?, "newEmail"? }`.
Réponse en masse :

```json
{
  "jobId": "…", "state": "completed",
  "completedCount": 2, "failedCount": 1, "errorMessage": null,
  "items": [ { "email": "…", "status": "completed" | "failed", "message": "…", "user": { … } } ]
}
```

Requête du générateur : `{ pattern?, rawText?, regexPattern?, usernameTemplate?, transliterate, checkConflicts, maxItems }`.
Réponse : `{ items: [...], count, details?: [{ value, exists }] }`. Voir
[Fonctionnalités → Générateur d'identifiants](features.md#générateur-didentifiants).

### Groupes

| Méthode | Chemin | Permission | |
| --- | --- | --- | --- |
| GET | `/groups` | `groups.read` | Paginé ; `filter` sur le nom, le DN, la description |
| GET | `/groups/{id}` | `groups.read` | |
| POST | `/groups` | `groups.manage` | `{ name, parentDistinguishedName, description, memberDistinguishedNames: [...] }` → `201` |
| PUT | `/groups/{id}` | `groups.manage` | N'importe lequel de `{ name, parentDistinguishedName, description, memberDistinguishedNames }` ; champs omis inchangés ; membres remplacés en bloc lorsqu'ils sont fournis |
| DELETE | `/groups/{id}` | `groups.manage` | `204` |

```json
{ "id": "…", "name": "axia-admins", "distinguishedName": "cn=axia-admins,ou=groups,dc=example,dc=org",
  "parentDistinguishedName": "ou=groups,dc=example,dc=org", "description": "…", "members": [ "…" ] }
```

### Unités d'organisation

| Méthode | Chemin | Permission | |
| --- | --- | --- | --- |
| GET | `/organizational-units` | `orgunits.read` | Paginé ; `filter` sur le nom, le DN, la description |
| GET | `/organizational-units/{id}` | `orgunits.read` | |
| POST | `/organizational-units` | `orgunits.manage` | `{ name, parentDistinguishedName, description }` → `201` |
| PUT | `/organizational-units/{id}` | `orgunits.manage` | N'importe lequel des mêmes champs ; modifier le nom ou le parent renomme/déplace |
| DELETE | `/organizational-units/{id}` | `orgunits.manage` | `204` ; `409` si non vide |

### Ordinateurs

| Méthode | Chemin | Permission | |
| --- | --- | --- | --- |
| GET | `/computers` | `computers.read` | Paginé ; `filter` sur le nom, le DN, la description, le nom DNS, l'OS |
| GET | `/computers/{id}` | `computers.read` | |
| POST | `/computers` | `computers.manage` | `{ name, parentDistinguishedName, description, dnsHostName }` → `201` |
| PUT | `/computers/{id}` | `computers.manage` | N'importe lequel de `{ name, parentDistinguishedName, description, dnsHostName, enabled }` |
| DELETE | `/computers/{id}` | `computers.manage` | `204` ; révoque la relation d'approbation d'une machine jointe |

```json
{ "id": "…", "name": "ALA-WS-00001", "distinguishedName": "…", "parentDistinguishedName": "…",
  "description": "…", "dnsHostName": "ala-ws-00001.example.org",
  "operatingSystem": "Windows 11 Enterprise", "operatingSystemVersion": "10.0 (22631)", "enabled": true }
```

`enabled` vaut `null` pour les entrées qui n'ont pas `userAccountControl` (RFC 4519 `device`).

### Annuaires

| Méthode | Chemin | Permission | |
| --- | --- | --- | --- |
| GET | `/providers/selectable` | anon, soumis à une limite de débit | `[{ id, name }]` des annuaires actifs |
| GET | `/providers` | `providers.manage` | Tous |
| GET | `/providers/{id}` | `providers.manage` | |
| POST | `/providers` | `providers.manage` | → `201` |
| PUT | `/providers/{id}` | `providers.manage` | |
| DELETE | `/providers/{id}` | `providers.manage` | `204` |

Corps de création/mise à jour :

```json
{
  "name": "Corp AD", "host": "dc01.corp.example.com", "port": 636, "security": "Ldaps",
  "providerType": "StandardLdap", "isActive": true, "failoverHosts": "dc02.corp.example.com,dc03.corp.example.com",
  "baseDn": "DC=corp,DC=example,DC=com", "adminUsername": "svc-axia@corp.example.com",
  "adminPassword": "…",
  "userSearchFilter": "(&(objectClass=person)(|(uid={0})(sAMAccountName={0})(userPrincipalName={0})(mail={0})))",
  "userSearchPageSize": 500
}
```

`adminPassword` est en écriture seule et n'est jamais retourné. Lors d'une mise à jour, omettez-le pour conserver celui qui est stocké,
sauf si un changement d'hôte, de port ou d'hôtes de basculement l'exige.

### Correspondances de rôles et rôles

| Méthode | Chemin | Permission | |
| --- | --- | --- | --- |
| GET | `/role-mappings` | `roles.manage` | `[{ id, providerId, groupName, roleName, priority, identifiesGroupByNameOnly }]` |
| GET | `/role-mappings/{id}` | `roles.manage` | |
| POST | `/role-mappings` | `roles.manage` | `{ providerId?, groupName (DN), roleName, priority }` → `201` |
| PUT | `/role-mappings/{id}` | `roles.manage` | même corps |
| DELETE | `/role-mappings/{id}` | `roles.manage` | `204` |
| GET | `/roles` | `roles.manage` | `{ permissions: [...all], roles: [{ roleName, permissions, isEditable }] }` |
| PUT | `/roles/{roleName}/permissions` | `roles.manage` | `{ permissions: [...] }` : remplace l'ensemble du rôle |

### Limites de débit

| Méthode | Chemin | Permission | |
| --- | --- | --- | --- |
| GET | `/rate-limit-settings` | `ratelimits.manage` | `[{ id, policyName, permitLimit, windowSeconds, queueLimit, enabled }]` |
| GET | `/rate-limit-settings/{policyName}` | `ratelimits.manage` | |
| PUT | `/rate-limit-settings/{policyName}` | `ratelimits.manage` | `{ permitLimit ≥ 1, windowSeconds ≥ 1, queueLimit ≥ 0, enabled }` |

### Audit

| Méthode | Chemin | Permission | |
| --- | --- | --- | --- |
| GET | `/audit-events` | `audit.read` | Paginé, du plus récent au plus ancien : `{ id, eventType, objectId, objectDn, actor, action, success, details, timestamp }` |

## Exemples de scripts

Parcourir chaque ordinateur page par page :

```bash
token=""; while :; do
  page=$(curl -s -H "Authorization: Bearer $TOKEN" \
    "http://localhost:5063/api/v1/computers?pageSize=200${token:+&pageToken=$token}")
  echo "$page" | jq -r '.items[].name'
  [ "$(echo "$page" | jq -r .hasMore)" = "true" ] || break
  token=$(echo "$page" | jq -r .pageToken)
done
```

Mettre un lot en file d'attente et attendre sa fin :

```bash
job=$(curl -s -X POST http://localhost:5063/api/v1/users/bulk \
  -H "Authorization: Bearer $TOKEN" -H 'Content-Type: application/json' \
  -d @batch.json | jq -r .jobId)

until state=$(curl -s -H "Authorization: Bearer $TOKEN" \
        http://localhost:5063/api/v1/users/bulk/status/$job | jq -r .state);
      [ "$state" = completed ] || [ "$state" = failed ]; do sleep 2; done
```

Désactiver un ordinateur :

```bash
curl -s -X PUT http://localhost:5063/api/v1/computers/$ID \
  -H "Authorization: Bearer $TOKEN" -H 'Content-Type: application/json' \
  -d '{"enabled": false}'
```
