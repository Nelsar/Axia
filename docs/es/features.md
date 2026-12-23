---
title: Funcionalidades
parent: Español
nav_order: 9
lang: es
description: >-
  Usuarios, operaciones masivas, el generador de inicios de sesión, grupos, unidades
  organizativas, equipos, el registro de auditoría, límites de tasa y la consola de Nelsar.Axia.
---

# Funcionalidades

Todo lo que hace la aplicación, organizado por áreas. Cada sección indica el permiso necesario, los
endpoints de la API correspondientes y la pantalla de la consola. Los detalles de los endpoints se
encuentran en la referencia de la [API REST](api.md).

- [Inicio de sesión](#inicio-de-sesión)
- [Usuarios](#usuarios)
- [Operaciones masivas](#operaciones-masivas)
- [Generador de nombres de inicio de sesión](#generador-de-nombres-de-inicio-de-sesión)
- [Grupos](#grupos)
- [Unidades organizativas](#unidades-organizativas)
- [Equipos](#equipos)
- [Directorios (proveedores)](#directorios-proveedores)
- [Asignaciones de roles y permisos de rol](#asignaciones-de-roles-y-permisos-de-rol)
- [Límites de tasa](#límites-de-tasa)
- [Registro de auditoría](#registro-de-auditoría)
- [Consola](#consola)
- [Idiomas](#idiomas)

## Inicio de sesión

`POST /api/v1/auth/login` · sin permiso · con límite de tasa (`auth-login`, 5 por minuto por dirección; `auth-login-account`, 5 fallidos cada 15 minutos por cuenta)

- El campo `email` acepta cualquier identificador de inicio de sesión: `uid`, `sAMAccountName`,
  `userPrincipalName` o correo electrónico. Cómo se busca: [Directorios → Cuentas](directories.md#cuentas).
- La contraseña se comprueba realizando un bind al directorio con esa cuenta. La aplicación nunca
  almacena ni compara contraseñas.
- Si hay varios directorios, la consola muestra un selector; la API acepta `X-LDAP-Provider-Id`.
- La respuesta incluye el token, el usuario (nombre, correo electrónico, DN, grupos, rol) y los
  permisos actuales.
- Cada intento, tenga éxito o no, queda registrado en la auditoría.

**Autorregistro**: `POST /api/v1/auth/register` crea una cuenta en el directorio para una petición
no autenticada. Desactivado salvo que `Auth:AllowSelfRegistration=true`. Manténgalo desactivado.

## Usuarios

| Acción | Permiso | Endpoint |
| --- | --- | --- |
| Buscar | `users.read` | `GET /api/v1/users/search?filter=&pageSize=&pageToken=` |
| Leer uno | `users.read` | `GET /api/v1/users/{id}` |
| Leer todos los atributos sin procesar | `users.read` | `GET /api/v1/users/{id}/attributes` |
| Listar todos | `users.list` | `GET /api/v1/users` |
| Crear | `users.create` | `POST /api/v1/users` |
| Editar nombre, correo electrónico y contraseña | `users.update` | `PUT /api/v1/users/{id}` |
| Eliminar | `users.delete` | `DELETE /api/v1/users/{id}` |

**Buscar** divide el texto por espacios, comas y punto y coma, y busca cada término como subcadena
en `mail`, `displayName`, `cn`, `uid`, `sAMAccountName`, `userPrincipalName`, `givenName` o `sn`.
La búsqueda se ejecuta en el directorio y luego se pagina el resultado.

**Listar todos** lee todo el directorio en una sola respuesta (sin paginación) e indica
`isComplete: false` si el directorio detuvo la lectura a mitad de camino.

**Atributos sin procesar** muestra cada atributo de la entrada con los nombres propios del
directorio. Los valores binarios se marcan como tales; los valores de atributos de credenciales
(contraseñas, LAPS) se omiten y se marcan con `isRedacted`.

**Crear** recibe nombre, correo electrónico y contraseña y escribe un `inetOrgPerson` en
`uid=<local part>,<BaseDn>`; consulte [qué se escribe](directories.md#cuentas-nuevas), incluida la
particularidad de Active Directory. Un correo ya en uso devuelve `409`, al igual que un nombre de
usuario que ya tenga otra entrada o que siga figurando como miembro de un `posixGroup` (consulte
[pertenencia a grupos](directories.md#pertenencia-a-grupos)).

**Editar** modifica `displayName`, `mail` y/o la contraseña. El nombre de inicio de sesión (RDN,
`uid`) no cambia con el correo electrónico. Un correo nuevo no puede pertenecer a otra cuenta.

**Objetivos protegidos**: se deniega editar, restablecer la contraseña o eliminar una cuenta cuando
tiene más privilegios que usted, es privilegiada en el directorio o es la cuenta de enlace. Consulte
[Control de acceso](access-control.md#objetivos-protegidos).

Los equipos y los contactos nunca aparecen aquí, aunque en AD sean entradas de tipo `person`.

## Operaciones masivas

`users.bulk`, además de `users.create` para las filas de creación y `users.update` para las filas de actualización.

| Modo | Endpoint | Respuesta |
| --- | --- | --- |
| Sincrónico | `POST /api/v1/users/bulk/sync` | `207 Multi-Status` con un resultado por fila |
| En cola | `POST /api/v1/users/bulk` | `202 Accepted` con `{ "jobId": "…" }` |
| Estado del trabajo en cola | `GET /api/v1/users/bulk/status/{jobId}` | estado, recuentos, resultados por fila |

Un lote es un array JSON de filas:

```json
[
  { "operation": "create", "email": "ivan.petrov@example.org", "name": "Ivan Petrov", "password": "S3cure-Pass!" },
  { "operation": "update", "email": "olga.sidorova@example.org", "name": "Olga Sidorova", "newEmail": "o.sidorova@example.org" },
  { "operation": "update", "email": "john.smith@example.org", "name": "John Smith", "password": "N3w-Pass!" }
]
```

| Campo | create | update |
| --- | --- | --- |
| `operation` | `"create"` (predeterminado) | `"update"` |
| `email` | dirección de la nueva cuenta | localiza la cuenta a modificar |
| `name` | obligatorio | obligatorio; nuevo nombre para mostrar |
| `password` | obligatorio | opcional; establece una nueva contraseña |
| `newEmail` | — | opcional; cambia la dirección |

Comportamiento:

- **Las filas son independientes.** Una fila incorrecta falla por separado con un mensaje; las demás
  continúan. Los resultados son `completed` o `failed` por cada fila.
- **El permiso se comprueba por lote** al enviarlo (y de nuevo cuando se ejecuta un trabajo en cola,
  como la persona que lo puso en cola): un lote con filas de creación necesita `users.create`, y con
  filas de actualización `users.update`. Las comprobaciones de objetivos protegidos se aplican por fila.
- **Cada fila se audita** bajo el nombre de quien la envió, incluidos los restablecimientos de contraseña.
- **Los trabajos en cola viven en memoria.** Se pierden si la API se reinicia y no se comparten entre
  instancias. Estados del trabajo: `pending`, `inprogress`, `completed`, `failed`.
- **Tamaños.** Un lote sincrónico admite como máximo 100 filas, ya que quien llama espera su respuesta;
  uno en cola, hasta 10 000, tantos nombres de inicio de sesión como la vista previa del generador.
  Si es mayor o está vacío, devuelve `400`.
- **La cola admite 10 trabajos** además del que está en ejecución. Una cola llena responde `503` con
  `Retry-After`; no se encola nada, de modo que el mismo lote puede simplemente volver a enviarse.
- **El estado de un trabajo pertenece a su propietario.** Solo la cuenta que lo puso en cola, tras
  iniciar sesión en el mismo directorio, puede leerlo; cualquier otra recibe `404`, igual que para un
  trabajo que no existe.

En la consola: *Usuarios → Operaciones masivas*, que acepta filas pegadas y muestra los resultados por
fila, consultando periódicamente los trabajos en cola.

## Generador de nombres de inicio de sesión

`users.generate` · `POST /api/v1/users/generate`

Produce nombres de inicio de sesión candidatos para una creación masiva y, opcionalmente, comprueba
cuáles ya existen. No escribe nada.

### A partir de una máscara

Los rangos `{a..b}` se expanden y combinan:

| Patrón | Produce |
| --- | --- |
| `node-{01..03}` | `node-01`, `node-02`, `node-03` (el relleno con ceros sigue al extremo más ancho) |
| `srv-{a..c}` | `srv-a`, `srv-b`, `srv-c` |
| `lab{1..2}-pc{01..02}` | `lab1-pc01`, `lab1-pc02`, `lab2-pc01`, `lab2-pc02` |

Un rango mal formado (`{01-03}` o uno descendente `{03..01}`) se conserva literalmente. Las llaves
anidadas no producen nada.

### A partir de texto pegado

Pegue un registro por línea en `rawText`, indique una expresión regular con grupos con nombre en
`regexPattern` y construya cada nombre de inicio de sesión con `usernameTemplate`:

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

→ `igor.ivanov`, `asel.qanat`, cada uno con `exists: true/false` en `details`.

- Sin plantilla, se usa la coincidencia completa.
- `transliterate` convierte el cirílico, incluidas las letras kazajas, al alfabeto latino (`Щербак` →
  `Shcherbak`, `Қанат` → `Qanat`).
- Los resultados se recortan, se pasan a minúsculas y se eliminan duplicados.
- La expresión regular tiene un tiempo límite de 500 ms por línea; las líneas que agotan el tiempo o no
  coinciden se omiten. Para todo el texto dispone de 2 segundos, tras los cuales la petición se
  rechaza con `400`.
- `maxItems`: de 1 a 10 000 (predeterminado 50).
- Longitudes: `pattern` y `usernameTemplate` hasta 256 caracteres, `regexPattern` hasta 512, `rawText`
  hasta 1 000 000.
- `checkConflicts` busca cada nombre de inicio de sesión en el directorio. Si el directorio no está
  accesible, la petición falla en lugar de responder «sin conflictos».

## Grupos

| Acción | Permiso | Endpoint |
| --- | --- | --- |
| Listar / buscar | `groups.read` | `GET /api/v1/groups?filter=&pageSize=&pageToken=` |
| Leer uno | `groups.read` | `GET /api/v1/groups/{id}` |
| Crear | `groups.manage` | `POST /api/v1/groups` |
| Renombrar, mover, describir, fijar miembros | `groups.manage` | `PUT /api/v1/groups/{id}` |
| Eliminar | `groups.manage` | `DELETE /api/v1/groups/{id}` |

- Lista grupos `group` de AD, `groupOfNames` y `groupOfUniqueNames` bajo el DN base. Las entradas
  `posixGroup` se usan para la pertenencia a roles, pero **no se listan** aquí.
- La búsqueda comprueba cada término contra el nombre, el DN o la descripción (deben coincidir todos
  los términos). No se busca en los DN de los miembros.
- Los miembros son DN. **Al guardar se reemplaza toda la pertenencia** por la lista enviada. Un
  `groupOfNames` no puede quedar vacío (regla del esquema), por lo que la API rechaza una lista vacía
  para ese tipo.
- Crear escribe un `groupOfNames` con al menos un miembro. En AD eso **no es un grupo de seguridad**;
  consulte [Directorios](directories.md#grupos).
- Se deniega modificar o eliminar un grupo asignado a un rol que usted no posea por completo, o un
  grupo protegido. También se deniega renombrar un grupo a un nombre que utilice una asignación más
  privilegiada.
- Contra el proveedor `ActiveDirectory` de Windows, todos los endpoints de grupos responden `501`.

## Unidades organizativas

| Acción | Permiso | Endpoint |
| --- | --- | --- |
| Listar / buscar | `orgunits.read` | `GET /api/v1/organizational-units?filter=&pageSize=&pageToken=` |
| Leer una | `orgunits.read` | `GET /api/v1/organizational-units/{id}` |
| Crear | `orgunits.manage` | `POST /api/v1/organizational-units` |
| Renombrar, mover, describir | `orgunits.manage` | `PUT /api/v1/organizational-units/{id}` |
| Eliminar | `orgunits.manage` | `DELETE /api/v1/organizational-units/{id}` |

- Una lista plana (nombre, DN, DN padre, descripción), no un árbol.
- El padre puede ser cualquier contenedor dentro del DN base, incluidos los que no aparecen en la lista
  (el propio DN base o `CN=Users` en AD cuando el DN base es el dominio). Un padre fuera de él
  devuelve `400`; lo mismo se aplica a grupos y equipos al crearlos o moverlos.
- Eliminar una unidad que aún contiene entradas es rechazado por el directorio: `409`. No se elimina
  nada de forma recursiva.
- Renombrar o mover una unidad se evalúa según lo que contiene, ya que todo lo que hay debajo se mueve
  con ella: un grupo asignado a un rol que no posee, o cualquier objeto privilegiado en el directorio,
  devuelve `403` salvo que tenga todos los permisos, y la unidad que contiene la cuenta de enlace no
  se renombra ni se mueve en ningún caso. Consulte
  [objetivos protegidos](access-control.md#objetivos-protegidos).
- El `id` se deriva del DN, por lo que cambia al renombrar o mover.

## Equipos

| Acción | Permiso | Endpoint |
| --- | --- | --- |
| Listar / buscar | `computers.read` | `GET /api/v1/computers?filter=&pageSize=&pageToken=` |
| Leer uno | `computers.read` | `GET /api/v1/computers/{id}` |
| Preparar previamente una cuenta | `computers.manage` | `POST /api/v1/computers` |
| Renombrar, mover, describir, fijar nombre DNS, activar/desactivar | `computers.manage` | `PUT /api/v1/computers/{id}` |
| Eliminar | `computers.manage` | `DELETE /api/v1/computers/{id}` |

- Lista entradas `computer` de AD y `device` de RFC 4519. Muestra nombre, DN, nombre DNS, sistema
  operativo y versión, descripción y estado de habilitación (`null` para entradas `device`, que no
  tienen ese estado).
- La búsqueda coincide por nombre, DN, descripción, nombre DNS y sistema operativo.
- Estas acciones gestionan **entradas del directorio, no máquinas.** Crear prepara previamente una
  cuenta que una máquina puede reclamar al unirse al dominio; renombrar no cambia el nombre de la
  máquina; **eliminar revoca la confianza de una máquina unida** y deberá volver a unirse.
- Activar/desactivar únicamente cambia el bit `ACCOUNTDISABLE` de `userAccountControl`.
- Los controladores de dominio (de escritura o de solo lectura), los objetos críticos del sistema y
  los equipos que pertenecen a un grupo protegido o tienen `adminCount` solo pueden ser modificados o
  eliminados por alguien que posea todos los permisos; de lo contrario, `403`.
- La creación falla contra OpenLDAP; consulte [Directorios](directories.md#equipos-1).

## Directorios (proveedores)

`providers.manage` · `/api/v1/providers` · consola: *Proveedores LDAP*

Añada, edite, desactive y elimine directorios almacenados en la base de datos. Campos: nombre, host,
puerto, seguridad (`Ldaps`/`StartTls`/`None`), tipo de proveedor, hosts de conmutación por error, DN
base, cuenta de enlace, contraseña de enlace (solo escritura; nunca se devuelve), filtro de búsqueda de
usuarios, tamaño de página y activo.

- La contraseña de enlace se cifra con `Encryption:Key` antes de guardarse.
- Cambiar el host, el puerto o los hosts de conmutación por error exige volver a introducir la
  contraseña, al igual que cambiar la seguridad a `None`.
- `GET /api/v1/providers/selectable` es **anónimo** (para el selector de inicio de sesión), devuelve
  únicamente identificadores y nombres de los directorios activos y tiene límite de tasa
  (`providers-selectable`, 30 por minuto).
- La consola marca los directorios que usan `None` como *sin cifrar*.

Detalles: [Directorios → Varios directorios](directories.md#varios-directorios).

## Asignaciones de roles y permisos de rol

`roles.manage` · `/api/v1/role-mappings`, `/api/v1/roles` · consola: *Asignaciones de roles*, *Roles*

Asigne grupos del directorio (por DN) a roles, de forma global o por directorio, y elija qué puede
hacer cada rol. Admin es fijo. Consulte [Control de acceso](access-control.md).

## Límites de tasa

`ratelimits.manage` · `/api/v1/rate-limit-settings` · consola: *Limitación de tasa*

Límites de ventana fija, reajustables sin reiniciar (se recogen en un plazo de 30 segundos): por
dirección de cliente y, para el inicio de sesión, también por cuenta.

| Política | Se aplica a | Predeterminado |
| --- | --- | --- |
| `auth-login` | `/api/v1/auth/login`, `/api/v1/auth/register` | 5 peticiones / 60 s |
| `providers-selectable` | `/api/v1/providers/selectable` | 30 peticiones / 60 s |
| `auth-login-account` | `/api/v1/auth/login`, por usuario y directorio, desde cualquier dirección | 5 inicios de sesión **fallidos** / 900 s, luego `429` con `Retry-After` hasta que termine la ventana; un inicio de sesión correcto reinicia el contador |

Cada una tiene `permitLimit`, `windowSeconds`, `queueLimit` (peticiones retenidas en lugar de
rechazadas, predeterminado 0) y `enabled`. Al superar el límite: `429` con un mensaje y
`Retry-After`.

La dirección del cliente es el par TCP o el valor de `X-Forwarded-For` de un proxy incluido en
`ReverseProxy`. Detrás de un proxy no listado, todo el mundo comparte un único cubo.

## Registro de auditoría

`audit.read` · `GET /api/v1/audit-events?pageSize=&pageToken=` · consola: *Registro de auditoría*, y el
panel

Se escribe para cada inicio de sesión y para cada comando que modifica el directorio o la configuración
de la aplicación, **tanto si fue permitido como rechazado o fallido**. Los más recientes primero.

| Campo | |
| --- | --- |
| `eventType` | La operación, por ejemplo `CreateUser`, `UpdateGroup`, `DeleteComputer`, `UpsertRateLimitSettings` |
| `actor` | Quién: la cuenta que inició sesión o, en un trabajo masivo en cola, quien lo puso en cola. Nunca se toma del cuerpo de la petición. |
| `objectId`, `objectDn` | Sobre qué objeto se actuó, cuando se conoce |
| `action`, `details` | Descripción, incluidos el tipo y mensaje de error en caso de fallo |
| `success` | Si se completó correctamente |
| `timestamp` | UTC |

Los lotes masivos generan una entrada para el lote y una por fila. El registro de auditoría vive en la
misma base de datos que todo lo demás y lo escribe el mismo proceso; registra lo ocurrido, pero no es
a prueba de manipulaciones.

## Consola

La consola React en `frontend/`. En desarrollo se ejecuta en <http://localhost:5500>; en el
contenedor la sirve nginx en el puerto 8080.

| Pantalla | Muestra | Necesita |
| --- | --- | --- |
| Inicio de sesión | usuario, contraseña, selector de directorio, idioma; un campo de dirección de la API solo en el servidor de desarrollo | — |
| Panel | recuentos (usuarios, directorios, asignaciones de roles, grupos, unidades), eventos de auditoría recientes; los mosaicos que el rol no puede ver lo indican | cualquiera |
| Usuarios | buscar, crear, editar, eliminar, atributos sin procesar; pestaña *Operaciones masivas* con el generador | `users.read` y superiores |
| Grupos | listar, buscar, crear, editar, miembros, eliminar | `groups.read` |
| Unidades organizativas | listar, buscar, crear, renombrar/mover, eliminar | `orgunits.read` |
| Equipos | listar, buscar, preparar previamente, editar, activar/desactivar, eliminar | `computers.read` |
| Proveedores LDAP | directorios en la base de datos | `providers.manage` |
| Asignaciones de roles, Roles | asignaciones grupo → rol; rol → permisos | `roles.manage` |
| Limitación de tasa | las dos políticas | `ratelimits.manage` |
| Registro de auditoría | eventos paginados | `audit.read` |

El pie de la barra lateral tiene el selector de tema (claro/oscuro), el selector de idioma y cerrar
sesión (que olvida el token en el navegador; el token en sí sigue siendo válido hasta que caduca).

Los menús y botones se ocultan según el rol solo por comodidad. La API aplica todas las comprobaciones.

## Idiomas

Inglés (predeterminado), ruso, kazajo, alemán, español, francés, chino, árabe y hebreo. El árabe y el
hebreo invierten el diseño en espejo.

La consola envía el idioma elegido en `Accept-Language`, de modo que los mensajes propios de la API
(errores, validaciones) también llegan en ese idioma. Cualquier cliente de la API puede hacer lo mismo.

Las traducciones distintas del inglés y del ruso son de calidad automática. Añadir un idioma consiste
en un diccionario en `frontend/src/lib/i18n/` y tres archivos `.resx` en el lado de la API; ambos lados
hacen fallar la compilación o las pruebas si falta algún mensaje.
