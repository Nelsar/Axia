---
title: API REST
parent: Español
nav_order: 10
lang: es
description: >-
  La API REST de Nelsar.Axia para Active Directory y LDAP: autenticación, cabeceras, paginación,
  errores y cada endpoint.
---

# API REST

Todos los endpoints están bajo `/api/v1`. Las peticiones y respuestas usan JSON con nombres de
propiedad en camelCase. En Development, la descripción OpenAPI y Swagger UI están en `/swagger`;
se generan a partir del código, por lo que siempre coinciden con él.

## Convenciones

### Autenticación

Inicie sesión y envíe el token como token portador (bearer token):

```bash
TOKEN=$(curl -s -X POST http://localhost:5063/api/v1/auth/login \
  -H 'Content-Type: application/json' \
  -d '{"email":"admin.demo","password":"Axia-Demo-1"}' | jq -r .token)

curl -s http://localhost:5063/api/v1/users/search?filter=petrov \
  -H "Authorization: Bearer $TOKEN"
```

Los tokens duran `Jwt:ExpiresInMinutes` (60). No hay renovación; vuelva a iniciar sesión ante un `401`.

### Cabeceras

| Cabecera | Dirección | Propósito |
| --- | --- | --- |
| `Authorization: Bearer <token>` | petición | Todos los endpoints excepto el inicio de sesión, el registro y `providers/selectable`. |
| `X-LDAP-Provider-Id: <id>` | petición | Qué directorio usar. Al iniciar sesión: dónde comprobar la contraseña. Después: opcional, y debe coincidir con el directorio para el que se emitió el token. |
| `Accept-Language: ru` | petición | Idioma de los mensajes en las respuestas: `en`, `ru`, `kk`, `de`, `es`, `fr`, `zh`, `ar`, `he`. |
| `X-Correlation-ID` | petición y respuesta | Identificador de la petición. Se devuelve en cada respuesta; si envía uno (corto, alfanumérico), se utiliza ese. Cítelo al informar de un problema; cada línea de log de la petición lo incluye. |
| `Cache-Control: no-store`, `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy: no-referrer`, `Content-Security-Policy: default-src 'none'; frame-ancestors 'none'` | respuesta | En cada respuesta, incluidos errores y rechazos: nada de lo que responde la API debe almacenarse en caché, inspeccionarse (sniff), enmarcarse ni renderizarse. No hay cabecera `Server`. |
| `Retry-After` | respuesta | En `429` y `503`: segundos hasta que se aceptará la petición. |

### Paginación

Los endpoints de listado para grupos, unidades, equipos, búsqueda de usuarios y el registro de auditoría aceptan:

| Parámetro de consulta | Predeterminado | |
| --- | --- | --- |
| `filter` | — | Texto libre; consulte cada endpoint |
| `pageSize` | `50` | 1–200; fuera de ese rango devuelve `400` |
| `pageToken` | — | El `pageToken` de la página anterior |

y responden:

```json
{
  "items": [ … ],
  "pageSize": 200,
  "pageToken": "MjAw",
  "hasMore": true,
  "isComplete": true
}
```

- Siga enviando peticiones con el `pageToken` devuelto hasta que `hasMore` sea `false`.
- El token es opaco (actualmente un desplazamiento). Las entradas añadidas o eliminadas entre páginas pueden desplazar los resultados.
- `isComplete: false` significa que el directorio detuvo la lectura subyacente a mitad de camino (un
  límite del servidor o una conexión caída): los elementos son reales, pero el conjunto no representa todo el directorio.

`GET /api/v1/users` es la excepción: devuelve todo el directorio de una vez, `{ "items": [...], "isComplete": true }`.

### Identificadores

Los usuarios, grupos, unidades y equipos tienen un GUID `id` derivado de la entrada, no almacenado.
Cambia cuando la entrada se renombra o se mueve; un id obsoleto devuelve `404`.

### Errores

Los errores incluyen un cuerpo JSON con un campo `message` legible por humanos, en el idioma de la petición:

```json
{ "message": "The directory rejected the creation of the entry." }
```

Los fallos de enlace de modelo (un campo obligatorio ausente, un tipo incorrecto) utilizan en su lugar el
formato estándar de detalles de problema de validación de ASP.NET Core (`errors` por campo).

| Estado | Significado |
| --- | --- |
| `400` | Entrada no válida: validación, un DN o dirección mal formados, un id de directorio desconocido, un lote vacío. |
| `401` | Sesión no iniciada, token caducado o no válido, o contraseña incorrecta al iniciar sesión. |
| `403` | Sesión iniciada, pero falta el permiso o el objetivo está protegido. No indica qué permiso falta. |
| `404` | No existe esa entrada (o el id quedó obsoleto tras un cambio de nombre). |
| `409` | Conflicto con el estado del directorio: ya existe, unidad no vacía, dirección en uso. |
| `429` | Límite de tasa. `Retry-After` indica cuándo vuelve a abrirse la ventana. |
| `501` | No compatible con este proveedor (grupos en `ActiveDirectory`). |
| `502` | El directorio: inaccesible, mal configurado o rechazó la operación. |
| `503` | La cola de trabajos masivos está llena. No se puso nada en cola; `Retry-After` indica cuándo volver a enviarlo. |
| `500` | Cualquier otro error; el mensaje es genérico y el detalle está en el log bajo el identificador de correlación. |

Los mensajes nunca nombran una cuenta; también se registran en el log.

## Endpoints

Permiso entre corchetes. *anon* = no requiere token.

### Autenticación

| Método | Ruta | | |
| --- | --- | --- | --- |
| POST | `/auth/login` | anon, con límite de tasa | Iniciar sesión. |
| POST | `/auth/register` | anon, con límite de tasa; desactivado salvo que `Auth:AllowSelfRegistration` | Crear una cuenta. |
| GET | `/me/permissions` | sesión iniciada | Los permisos de quien llama. |

`POST /auth/login`

```json
// petición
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

`email` acepta cualquier inicio de sesión. `401` si el inicio de sesión o la contraseña son incorrectos, sin indicar cuál.

`POST /auth/register`: `{ "email", "name", "password" }` → `201` con el usuario.

### Usuarios

| Método | Ruta | Permiso | |
| --- | --- | --- | --- |
| GET | `/users` | `users.list` | Todos; `{ items, isComplete }` |
| GET | `/users/search` | `users.read` | Paginado; `filter` busca coincidencias en mail, nombres, uid, sAMAccountName, UPN |
| GET | `/users/{id}` | `users.read` | Un usuario |
| GET | `/users/{id}/attributes` | `users.read` | `{ id, dn, attributes: [{ name, values, isBinary, isRedacted }] }` |
| POST | `/users` | `users.create` | `{ email, name, password }` → `201` |
| PUT | `/users/{id}` | `users.update` | `{ name, email?, password? }` → `200` |
| DELETE | `/users/{id}` | `users.delete` | `204` |
| POST | `/users/bulk/sync` | `users.bulk` (+ create/update) | Array de filas → `207` con resultados por fila |
| POST | `/users/bulk` | `users.bulk` (+ create/update) | Array de filas → `202 { jobId }` |
| GET | `/users/bulk/status/{jobId}` | `users.bulk` | Estado del trabajo; `404` si es desconocido (o se perdió tras un reinicio) |
| POST | `/users/generate` | `users.generate` | Generador de nombres de inicio de sesión |

Usuario:

```json
{ "id": "…", "email": "…", "username": "…", "name": "…", "role": "User", "dn": "…", "groups": [ "…" ] }
```

Fila masiva: `{ "operation": "create" | "update", "email", "name", "password"?, "newEmail"? }`.
Respuesta masiva:

```json
{
  "jobId": "…", "state": "completed",
  "completedCount": 2, "failedCount": 1, "errorMessage": null,
  "items": [ { "email": "…", "status": "completed" | "failed", "message": "…", "user": { … } } ]
}
```

Petición del generador: `{ pattern?, rawText?, regexPattern?, usernameTemplate?, transliterate, checkConflicts, maxItems }`.
Respuesta: `{ items: [...], count, details?: [{ value, exists }] }`. Consulte
[Funcionalidades → Generador de nombres de inicio de sesión](features.md#generador-de-nombres-de-inicio-de-sesión).

### Grupos

| Método | Ruta | Permiso | |
| --- | --- | --- | --- |
| GET | `/groups` | `groups.read` | Paginado; `filter` sobre nombre, DN, descripción |
| GET | `/groups/{id}` | `groups.read` | |
| POST | `/groups` | `groups.manage` | `{ name, parentDistinguishedName, description, memberDistinguishedNames: [...] }` → `201` |
| PUT | `/groups/{id}` | `groups.manage` | Cualquiera de `{ name, parentDistinguishedName, description, memberDistinguishedNames }`; los campos omitidos no cambian; los miembros se reemplazan por completo cuando se indican |
| DELETE | `/groups/{id}` | `groups.manage` | `204` |

```json
{ "id": "…", "name": "axia-admins", "distinguishedName": "cn=axia-admins,ou=groups,dc=example,dc=org",
  "parentDistinguishedName": "ou=groups,dc=example,dc=org", "description": "…", "members": [ "…" ] }
```

### Unidades organizativas

| Método | Ruta | Permiso | |
| --- | --- | --- | --- |
| GET | `/organizational-units` | `orgunits.read` | Paginado; `filter` sobre nombre, DN, descripción |
| GET | `/organizational-units/{id}` | `orgunits.read` | |
| POST | `/organizational-units` | `orgunits.manage` | `{ name, parentDistinguishedName, description }` → `201` |
| PUT | `/organizational-units/{id}` | `orgunits.manage` | Cualquiera de los mismos campos; cambiar el nombre o el padre renombra/mueve |
| DELETE | `/organizational-units/{id}` | `orgunits.manage` | `204`; `409` si no está vacía |

### Equipos

| Método | Ruta | Permiso | |
| --- | --- | --- | --- |
| GET | `/computers` | `computers.read` | Paginado; `filter` sobre nombre, DN, descripción, nombre DNS, SO |
| GET | `/computers/{id}` | `computers.read` | |
| POST | `/computers` | `computers.manage` | `{ name, parentDistinguishedName, description, dnsHostName }` → `201` |
| PUT | `/computers/{id}` | `computers.manage` | Cualquiera de `{ name, parentDistinguishedName, description, dnsHostName, enabled }` |
| DELETE | `/computers/{id}` | `computers.manage` | `204`; revoca la confianza de una máquina unida al dominio |

```json
{ "id": "…", "name": "ALA-WS-00001", "distinguishedName": "…", "parentDistinguishedName": "…",
  "description": "…", "dnsHostName": "ala-ws-00001.example.org",
  "operatingSystem": "Windows 11 Enterprise", "operatingSystemVersion": "10.0 (22631)", "enabled": true }
```

`enabled` es `null` para las entradas que no tienen `userAccountControl` (RFC 4519 `device`).

### Directorios

| Método | Ruta | Permiso | |
| --- | --- | --- | --- |
| GET | `/providers/selectable` | anon, con límite de tasa | `[{ id, name }]` de los directorios activos |
| GET | `/providers` | `providers.manage` | Todos |
| GET | `/providers/{id}` | `providers.manage` | |
| POST | `/providers` | `providers.manage` | → `201` |
| PUT | `/providers/{id}` | `providers.manage` | |
| DELETE | `/providers/{id}` | `providers.manage` | `204` |

Cuerpo para crear/actualizar:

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

`adminPassword` es de solo escritura y nunca se devuelve. Al actualizar, omítalo para conservar el
almacenado, salvo que cambiar el host, el puerto o los hosts de conmutación por error (failover) lo requiera.

### Asignaciones de roles y roles

| Método | Ruta | Permiso | |
| --- | --- | --- | --- |
| GET | `/role-mappings` | `roles.manage` | `[{ id, providerId, groupName, roleName, priority, identifiesGroupByNameOnly }]` |
| GET | `/role-mappings/{id}` | `roles.manage` | |
| POST | `/role-mappings` | `roles.manage` | `{ providerId?, groupName (DN), roleName, priority }` → `201` |
| PUT | `/role-mappings/{id}` | `roles.manage` | mismo cuerpo |
| DELETE | `/role-mappings/{id}` | `roles.manage` | `204` |
| GET | `/roles` | `roles.manage` | `{ permissions: [...all], roles: [{ roleName, permissions, isEditable }] }` |
| PUT | `/roles/{roleName}/permissions` | `roles.manage` | `{ permissions: [...] }`: reemplaza el conjunto del rol |

### Límites de tasa

| Método | Ruta | Permiso | |
| --- | --- | --- | --- |
| GET | `/rate-limit-settings` | `ratelimits.manage` | `[{ id, policyName, permitLimit, windowSeconds, queueLimit, enabled }]` |
| GET | `/rate-limit-settings/{policyName}` | `ratelimits.manage` | |
| PUT | `/rate-limit-settings/{policyName}` | `ratelimits.manage` | `{ permitLimit ≥ 1, windowSeconds ≥ 1, queueLimit ≥ 0, enabled }` |

### Auditoría

| Método | Ruta | Permiso | |
| --- | --- | --- | --- |
| GET | `/audit-events` | `audit.read` | Paginado, el más reciente primero: `{ id, eventType, objectId, objectDn, actor, action, success, details, timestamp }` |

## Ejemplos de scripts

Paginar por todos los equipos:

```bash
token=""; while :; do
  page=$(curl -s -H "Authorization: Bearer $TOKEN" \
    "http://localhost:5063/api/v1/computers?pageSize=200${token:+&pageToken=$token}")
  echo "$page" | jq -r '.items[].name'
  [ "$(echo "$page" | jq -r .hasMore)" = "true" ] || break
  token=$(echo "$page" | jq -r .pageToken)
done
```

Poner en cola un lote masivo y esperar a que termine:

```bash
job=$(curl -s -X POST http://localhost:5063/api/v1/users/bulk \
  -H "Authorization: Bearer $TOKEN" -H 'Content-Type: application/json' \
  -d @batch.json | jq -r .jobId)

until state=$(curl -s -H "Authorization: Bearer $TOKEN" \
        http://localhost:5063/api/v1/users/bulk/status/$job | jq -r .state);
      [ "$state" = completed ] || [ "$state" = failed ]; do sleep 2; done
```

Deshabilitar un equipo:

```bash
curl -s -X PUT http://localhost:5063/api/v1/computers/$ID \
  -H "Authorization: Bearer $TOKEN" -H 'Content-Type: application/json' \
  -d '{"enabled": false}'
```
