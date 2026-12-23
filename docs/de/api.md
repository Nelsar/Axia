---
title: REST-API
parent: Deutsch
nav_order: 10
lang: de
description: >-
  Die Nelsar.Axia REST-API für Active Directory und LDAP: Authentifizierung, Header, Paginierung,
  Fehler und alle Endpunkte.
---

# REST-API

Alle Endpunkte befinden sich unter `/api/v1`. Anfragen und Antworten verwenden JSON mit Eigenschaftsnamen in camelCase.
Im Entwicklungsmodus sind die OpenAPI-Beschreibung und die Swagger-UI unter `/swagger` verfügbar; sie werden aus
dem Code generiert und stimmen daher immer mit ihm überein.

## Konventionen

### Authentifizierung

Melden Sie sich an und senden Sie das Token anschließend als Bearer-Token:

```bash
TOKEN=$(curl -s -X POST http://localhost:5063/api/v1/auth/login \
  -H 'Content-Type: application/json' \
  -d '{"email":"admin.demo","password":"Axia-Demo-1"}' | jq -r .token)

curl -s http://localhost:5063/api/v1/users/search?filter=petrov \
  -H "Authorization: Bearer $TOKEN"
```

Tokens sind `Jwt:ExpiresInMinutes` (60) Minuten lang gültig. Es gibt kein Refresh; melden Sie sich bei `401` erneut an.

### Header

| Header | Richtung | Zweck |
| --- | --- | --- |
| `Authorization: Bearer <token>` | Anfrage | Jeder Endpunkt außer Anmeldung, Registrierung und `providers/selectable`. |
| `X-LDAP-Provider-Id: <id>` | Anfrage | Welches Verzeichnis verwendet wird. Bei der Anmeldung: wo das Passwort geprüft wird. Danach: optional, muss aber mit dem Verzeichnis übereinstimmen, für das das Token ausgestellt wurde. |
| `Accept-Language: ru` | Anfrage | Sprache der Meldungen in Antworten: `en`, `ru`, `kk`, `de`, `es`, `fr`, `zh`, `ar`, `he`. |
| `X-Correlation-ID` | Anfrage & Antwort | Anfrage-ID. Wird in jeder Antwort zurückgesendet; wenn Sie eine eigene (kurz, alphanumerisch) mitsenden, wird diese verwendet. Geben Sie sie bei Problemberichten an; jede Protokollzeile der Anfrage enthält sie. |
| `Cache-Control: no-store`, `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy: no-referrer`, `Content-Security-Policy: default-src 'none'; frame-ancestors 'none'` | Antwort | In jeder Antwort, einschließlich Fehlern und Ablehnungen: Nichts, was die API zurückgibt, darf zwischengespeichert, gesnifft, in einem Frame eingebettet oder gerendert werden. Es gibt keinen `Server`-Header. |
| `Retry-After` | Antwort | Bei `429` und `503`: Sekunden, bis die Anfrage angenommen wird. |

### Paginierung

Listen-Endpunkte für Gruppen, Organisationseinheiten, Computer, die Benutzersuche und das Audit-Protokoll akzeptieren:

| Query-Parameter | Standard | |
| --- | --- | --- |
| `filter` | — | Freitext; siehe jeweiligen Endpunkt |
| `pageSize` | `50` | 1–200; Werte außerhalb liefern `400` |
| `pageToken` | — | Aus dem `pageToken` der vorherigen Seite |

und antworten mit:

```json
{
  "items": [ … ],
  "pageSize": 200,
  "pageToken": "MjAw",
  "hasMore": true,
  "isComplete": true
}
```

- Fragen Sie mit dem zurückgegebenen `pageToken` weiter ab, bis `hasMore` gleich `false` ist.
- Das Token ist opak (derzeit ein Offset). Einträge, die zwischen zwei Seiten hinzugefügt oder entfernt werden, können die Ergebnisse verschieben.
- `isComplete: false` bedeutet, dass das Verzeichnis den zugrunde liegenden Lesevorgang vorzeitig beendet hat (ein Serverlimit oder eine
  abgebrochene Verbindung): Die Einträge sind real, aber die Menge umfasst nicht das gesamte Verzeichnis.

`GET /api/v1/users` ist die Ausnahme: das gesamte Verzeichnis auf einmal, `{ "items": [...], "isComplete": true }`.

### IDs

Benutzer, Gruppen, Organisationseinheiten und Computer haben eine GUID `id`, die aus dem Eintrag abgeleitet und nicht gespeichert wird. Sie ändert sich,
wenn der Eintrag umbenannt oder verschoben wird; eine veraltete ID liefert `404`.

### Fehler

Fehler enthalten einen JSON-Body mit einer menschenlesbaren `message` in der Sprache der Anfrage:

```json
{ "message": "The directory rejected the creation of the entry." }
```

Fehler beim Model-Binding (ein fehlendes Pflichtfeld, ein falscher Typ) verwenden stattdessen die standardmäßigen
Validation Problem Details von ASP.NET Core (`errors` pro Feld).

| Status | Bedeutung |
| --- | --- |
| `400` | Ungültige Eingabe: Validierung, ein fehlerhafter DN oder eine ungültige Adresse, eine unbekannte Verzeichnis-ID, ein leerer Batch. |
| `401` | Nicht angemeldet, Token abgelaufen oder ungültig oder falsches Passwort bei der Anmeldung. |
| `403` | Angemeldet, aber fehlende Berechtigung oder das Ziel ist geschützt. Gibt nicht an, welche Berechtigung. |
| `404` | Kein solcher Eintrag (oder die ID ist nach einer Umbenennung veraltet). |
| `409` | Konflikt mit dem Zustand des Verzeichnisses: existiert bereits, Organisationseinheit nicht leer, Adresse bereits vergeben. |
| `429` | Rate-Limit. `Retry-After` gibt an, wann das Zeitfenster wieder geöffnet wird. |
| `501` | Von diesem Provider nicht unterstützt (Gruppen bei `ActiveDirectory`). |
| `502` | Das Verzeichnis: nicht erreichbar, fehlkonfiguriert oder es hat den Vorgang abgelehnt. |
| `503` | Die Warteschlange für Massen-Jobs ist voll. Es wurde nichts eingereiht; `Retry-After` gibt an, wann erneut gesendet werden kann. |
| `500` | Alles andere; die Meldung ist generisch und das Detail steht unter der Korrelations-ID im Protokoll. |

Meldungen nennen niemals ein Konto; sie werden ebenfalls protokolliert.

## Endpunkte

Berechtigung in Klammern. *anon* = kein Token erforderlich.

### Auth

| Methode | Pfad | | |
| --- | --- | --- | --- |
| POST | `/auth/login` | anon, Rate-Limiting | Anmelden. |
| POST | `/auth/register` | anon, Rate-Limiting; deaktiviert außer bei `Auth:AllowSelfRegistration` | Konto erstellen. |
| GET | `/me/permissions` | angemeldet | Die Berechtigungen des Aufrufers. |

`POST /auth/login`

```json
// Anfrage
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

`email` akzeptiert jeden Anmeldenamen. `401` bei falschem Anmeldenamen oder Passwort, ohne anzugeben, was falsch war.

`POST /auth/register`: `{ "email", "name", "password" }` → `201` mit dem Benutzer.

### Benutzer

| Methode | Pfad | Berechtigung | |
| --- | --- | --- | --- |
| GET | `/users` | `users.list` | Alle; `{ items, isComplete }` |
| GET | `/users/search` | `users.read` | Paginiert; `filter` wird mit mail, Namen, uid, sAMAccountName, UPN abgeglichen |
| GET | `/users/{id}` | `users.read` | Ein Benutzer |
| GET | `/users/{id}/attributes` | `users.read` | `{ id, dn, attributes: [{ name, values, isBinary, isRedacted }] }` |
| POST | `/users` | `users.create` | `{ email, name, password }` → `201` |
| PUT | `/users/{id}` | `users.update` | `{ name, email?, password? }` → `200` |
| DELETE | `/users/{id}` | `users.delete` | `204` |
| POST | `/users/bulk/sync` | `users.bulk` (+ create/update) | Array von Zeilen → `207` mit Ergebnissen pro Zeile |
| POST | `/users/bulk` | `users.bulk` (+ create/update) | Array von Zeilen → `202 { jobId }` |
| GET | `/users/bulk/status/{jobId}` | `users.bulk` | Job-Status; `404` falls unbekannt (oder durch einen Neustart verloren) |
| POST | `/users/generate` | `users.generate` | Login-Generator |

Benutzer:

```json
{ "id": "…", "email": "…", "username": "…", "name": "…", "role": "User", "dn": "…", "groups": [ "…" ] }
```

Bulk-Zeile: `{ "operation": "create" | "update", "email", "name", "password"?, "newEmail"? }`.
Bulk-Antwort:

```json
{
  "jobId": "…", "state": "completed",
  "completedCount": 2, "failedCount": 1, "errorMessage": null,
  "items": [ { "email": "…", "status": "completed" | "failed", "message": "…", "user": { … } } ]
}
```

Generator-Anfrage: `{ pattern?, rawText?, regexPattern?, usernameTemplate?, transliterate, checkConflicts, maxItems }`.
Antwort: `{ items: [...], count, details?: [{ value, exists }] }`. Siehe
[Funktionen → Login-Generator](features.md#login-generator).

### Gruppen

| Methode | Pfad | Berechtigung | |
| --- | --- | --- | --- |
| GET | `/groups` | `groups.read` | Paginiert; `filter` auf Name, DN, Beschreibung |
| GET | `/groups/{id}` | `groups.read` | |
| POST | `/groups` | `groups.manage` | `{ name, parentDistinguishedName, description, memberDistinguishedNames: [...] }` → `201` |
| PUT | `/groups/{id}` | `groups.manage` | Beliebige Felder aus `{ name, parentDistinguishedName, description, memberDistinguishedNames }`; ausgelassene Felder bleiben unverändert; Mitglieder werden bei Angabe vollständig ersetzt |
| DELETE | `/groups/{id}` | `groups.manage` | `204` |

```json
{ "id": "…", "name": "axia-admins", "distinguishedName": "cn=axia-admins,ou=groups,dc=example,dc=org",
  "parentDistinguishedName": "ou=groups,dc=example,dc=org", "description": "…", "members": [ "…" ] }
```

### Organisationseinheiten

| Methode | Pfad | Berechtigung | |
| --- | --- | --- | --- |
| GET | `/organizational-units` | `orgunits.read` | Paginiert; `filter` auf Name, DN, Beschreibung |
| GET | `/organizational-units/{id}` | `orgunits.read` | |
| POST | `/organizational-units` | `orgunits.manage` | `{ name, parentDistinguishedName, description }` → `201` |
| PUT | `/organizational-units/{id}` | `orgunits.manage` | Beliebige der gleichen Felder; Ändern von Name oder übergeordnetem Element benennt um bzw. verschiebt |
| DELETE | `/organizational-units/{id}` | `orgunits.manage` | `204`; `409` falls nicht leer |

### Computer

| Methode | Pfad | Berechtigung | |
| --- | --- | --- | --- |
| GET | `/computers` | `computers.read` | Paginiert; `filter` auf Name, DN, Beschreibung, DNS-Name, Betriebssystem |
| GET | `/computers/{id}` | `computers.read` | |
| POST | `/computers` | `computers.manage` | `{ name, parentDistinguishedName, description, dnsHostName }` → `201` |
| PUT | `/computers/{id}` | `computers.manage` | Beliebige Felder aus `{ name, parentDistinguishedName, description, dnsHostName, enabled }` |
| DELETE | `/computers/{id}` | `computers.manage` | `204`; entzieht einem beigetretenen Rechner die Vertrauensstellung |

```json
{ "id": "…", "name": "ALA-WS-00001", "distinguishedName": "…", "parentDistinguishedName": "…",
  "description": "…", "dnsHostName": "ala-ws-00001.example.org",
  "operatingSystem": "Windows 11 Enterprise", "operatingSystemVersion": "10.0 (22631)", "enabled": true }
```

`enabled` ist `null` bei Einträgen, die kein `userAccountControl` besitzen (RFC 4519 `device`).

### Verzeichnisse

| Methode | Pfad | Berechtigung | |
| --- | --- | --- | --- |
| GET | `/providers/selectable` | anon, Rate-Limiting | `[{ id, name }]` der aktiven Verzeichnisse |
| GET | `/providers` | `providers.manage` | Alle |
| GET | `/providers/{id}` | `providers.manage` | |
| POST | `/providers` | `providers.manage` | → `201` |
| PUT | `/providers/{id}` | `providers.manage` | |
| DELETE | `/providers/{id}` | `providers.manage` | `204` |

Body zum Erstellen/Aktualisieren:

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

`adminPassword` ist schreibgeschützt (write-only) und wird niemals zurückgegeben. Lassen Sie es bei einer Aktualisierung weg, um das gespeicherte beizubehalten,
außer dass eine Änderung von Host, Port oder Failover-Hosts es erfordert.

### Rollenzuordnungen und Rollen

| Methode | Pfad | Berechtigung | |
| --- | --- | --- | --- |
| GET | `/role-mappings` | `roles.manage` | `[{ id, providerId, groupName, roleName, priority, identifiesGroupByNameOnly }]` |
| GET | `/role-mappings/{id}` | `roles.manage` | |
| POST | `/role-mappings` | `roles.manage` | `{ providerId?, groupName (DN), roleName, priority }` → `201` |
| PUT | `/role-mappings/{id}` | `roles.manage` | gleicher Body |
| DELETE | `/role-mappings/{id}` | `roles.manage` | `204` |
| GET | `/roles` | `roles.manage` | `{ permissions: [...all], roles: [{ roleName, permissions, isEditable }] }` |
| PUT | `/roles/{roleName}/permissions` | `roles.manage` | `{ permissions: [...] }`: ersetzt die Berechtigungsmenge der Rolle |

### Rate-Limits

| Methode | Pfad | Berechtigung | |
| --- | --- | --- | --- |
| GET | `/rate-limit-settings` | `ratelimits.manage` | `[{ id, policyName, permitLimit, windowSeconds, queueLimit, enabled }]` |
| GET | `/rate-limit-settings/{policyName}` | `ratelimits.manage` | |
| PUT | `/rate-limit-settings/{policyName}` | `ratelimits.manage` | `{ permitLimit ≥ 1, windowSeconds ≥ 1, queueLimit ≥ 0, enabled }` |

### Audit

| Methode | Pfad | Berechtigung | |
| --- | --- | --- | --- |
| GET | `/audit-events` | `audit.read` | Paginiert, neueste zuerst: `{ id, eventType, objectId, objectDn, actor, action, success, details, timestamp }` |

## Skript-Beispiele

Alle Computer seitenweise abrufen:

```bash
token=""; while :; do
  page=$(curl -s -H "Authorization: Bearer $TOKEN" \
    "http://localhost:5063/api/v1/computers?pageSize=200${token:+&pageToken=$token}")
  echo "$page" | jq -r '.items[].name'
  [ "$(echo "$page" | jq -r .hasMore)" = "true" ] || break
  token=$(echo "$page" | jq -r .pageToken)
done
```

Einen Massen-Batch einreihen und auf Abschluss warten:

```bash
job=$(curl -s -X POST http://localhost:5063/api/v1/users/bulk \
  -H "Authorization: Bearer $TOKEN" -H 'Content-Type: application/json' \
  -d @batch.json | jq -r .jobId)

until state=$(curl -s -H "Authorization: Bearer $TOKEN" \
        http://localhost:5063/api/v1/users/bulk/status/$job | jq -r .state);
      [ "$state" = completed ] || [ "$state" = failed ]; do sleep 2; done
```

Einen Computer deaktivieren:

```bash
curl -s -X PUT http://localhost:5063/api/v1/computers/$ID \
  -H "Authorization: Bearer $TOKEN" -H 'Content-Type: application/json' \
  -d '{"enabled": false}'
```
