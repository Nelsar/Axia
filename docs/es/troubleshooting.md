---
title: Solución de problemas
parent: Español
nav_order: 12
lang: es
description: >-
  Rechazos de arranque de Nelsar.Axia, fallos de inicio de sesión y listados anómalos, con sus causas.
---

# Solución de problemas

Encuentre el síntoma y luego la causa. Para cualquier petición fallida, `X-Correlation-ID` en la respuesta localiza
todas las líneas de log que produjo: consulte [Operaciones → Seguimiento de una petición](operations.md#seguimiento-de-una-petición).

## La API no se inicia

Las últimas líneas del log indican la opción de configuración. Las más habituales:

### Ninguna asignación de rol concede el rol Admin

```
[ERR] Role mapping … names its group as 'Administrators' and grants Admin to nobody: mappings by name are ignored. …
[FTL] … No role mapping grants the Admin role by distinguished name, so nobody could administer this application. …
```

**Causa.** Ninguna asignación nombra al grupo Admin por su DN. O bien `RoleMappings:GroupDns:Admin` no está
establecido, o bien la base de datos contiene asignaciones de una compilación anterior que nombran a los grupos por su CN (`Administrators`),
las cuales se ignoran.

**Solución.** Establezca el DN real del grupo Admin y reinicie:

```bash
RoleMappings__GroupDns__Admin="CN=Axia-Admins,OU=Groups,DC=corp,DC=example,DC=com"
```

En el siguiente inicio, las asignaciones globales por nombre para los roles que indique se convierten a estos DN, una sola vez.

**Asegúrese de que el DN sea correcto.** La API comprueba el formato, no que el grupo exista. Un DN incorrecto se guarda
en la base de datos, la API se inicia y nadie puede administrarla. Para encontrar el DN de un grupo:

```bash
# Active Directory (PowerShell)
Get-ADGroup Axia-Admins | Select-Object DistinguishedName
# cualquier LDAP
ldapsearch -H ldaps://dc01.corp.example.com -D 'svc-axia@corp.example.com' -W \
  -b 'DC=corp,DC=example,DC=com' '(cn=Axia-Admins)' dn
```

**¿Guardó un DN incorrecto?** Corríjalo con alguien que tenga `roles.manage`, o en la base de datos:

```bash
sqlite3 nelsar-axia.db "SELECT Id, GroupName, RoleName FROM RoleMappings;"
sqlite3 nelsar-axia.db "UPDATE RoleMappings SET GroupName='cn=axia-admins,ou=groups,dc=example,dc=org' WHERE RoleName='Admin';"
```

En una base de datos de desarrollo también puede eliminar el archivo y dejar que la API lo vuelva a crear.

**Nota sobre los marcadores de posición.** Un marcador como `"<DN of the admins group>"` es seguro: no es un
DN, por lo que el arranque se rechaza antes de escribir nada. Un DN inventado pero bien formado no es seguro.

### `RoleMappings:GroupDns:X is '…', which is not a distinguished name`

El valor debe ser un DN completo (`CN=…,OU=…,DC=…`), no un nombre de grupo.

### `Jwt:Key …` / `Encryption:Key …`

Falta, es un marcador de posición (`CHANGE_ME…`), es demasiado corta o (para `Encryption:Key`) no es base64 de 16, 24
o 32 bytes. Genérela:

```bash
openssl rand -base64 48   # Jwt:Key
openssl rand -base64 32   # Encryption:Key
```

### `Ldap:Security is Ldaps … and Ldap:Port is 389`

Una configuración anterior a que LDAPS fuera el valor predeterminado. Elija: puerto 636 (LDAPS), `Security: StartTls`
en el 389, o `Security: None` (LDAP sin cifrar; las contraseñas son legibles en la red).

### Proveedor `ActiveDirectory` en Linux/macOS

`ProviderType=ActiveDirectory` necesita Windows. Use `StandardLdap`, que funciona contra AD.

### `appsettings.Development.json` parece ignorarse

Solo se lee cuando `ASPNETCORE_ENVIRONMENT=Development`. El perfil de inicio `http` establece eso; el
perfil `https` se ejecuta como **Production**. `dotnet run` sin perfil utiliza el primero (`http`).

### Puerto ya en uso

Otra instancia de la API está en ejecución (`ss -ltnp | grep 5063`), o el puerto 8080/5500 de la consola está ocupado.

## El inicio de sesión falla

| Respuesta | Causa probable |
| --- | --- |
| `401` | Contraseña incorrecta o ninguna cuenta coincide con el identificador de inicio de sesión. Ambos casos tienen el mismo aspecto a propósito. Compruebe el inicio de sesión con `ldapsearch` usando el filtro de búsqueda. |
| `401` o `502` para todas las cuentas | Compruebe la cuenta de enlace (`Ldap:AdminUsername`/`AdminPassword`): el inicio de sesión se busca con ella antes del bind del propio usuario. El log contiene el error del directorio. |
| `429` "Too many requests" | Límite de `auth-login`: 5 por minuto por dirección. O `auth-login-account`: 5 inicios de sesión fallidos en esta cuenta en 15 minutos, desde cualquier lugar. Espere a `Retry-After` o aumente el límite en *Límites de tasa*. Detrás de un proxy que no figure en `ReverseProxy`, todos comparten un único bloque de dirección. |
| `502` "…no server configured" | `Ldap:Server` está vacío y la petición no indicó ningún directorio. |
| `502` inaccesible | Red, cortafuegos, host/puerto incorrecto o fallo en el protocolo de enlace TLS. |
| `400` sobre el directorio | `X-LDAP-Provider-Id` indica un directorio desconocido o inactivo. |
| Inicia sesión, pero solo como `User` | Ninguna asignación de rol coincide con los grupos de la cuenta. Compruebe que el DN de la asignación corresponda al grupo al que la cuenta pertenece **directamente** (no se sigue el anidamiento) y que la pertenencia del grupo sea visible: `GET /api/v1/users/{id}` muestra `groups`. |

### Errores de TLS

- **Certificado no de confianza**: la CA del directorio no está en el almacén del host. Establezca
  `Ldap:TrustedCaCertificatePath` al archivo PEM de la CA.
- **Discordancia de nombre**: `Ldap:Server` debe ser un nombre incluido en el certificado. Conectar por IP a un
  certificado emitido para `dc01.corp.example.com` falla; use el nombre.
- **StartTLS falla**: el servidor no lo ofrece en el 389, o su certificado no supera las mismas comprobaciones.
- La verificación no se puede desactivar. Para un laboratorio sin TLS, use `Security: None` únicamente en un directorio en el
  mismo host.

## Los listados parecen incorrectos

### Exactamente 1000 entradas, `isComplete: false`

El log muestra `Error enumerating LDAP … after 1000 entries. Size Limit Exceeded`. Dos causas
posibles:

- **El límite propio de la aplicación.** La biblioteca LDAP envía un límite de tamaño predeterminado de 1000 en cada
  búsqueda, y el servidor aplica ese límite al listado paginado en su conjunto. Las compilaciones que incluyen
  `PagedSearchConstraints` en `StandardLdapProvider` lo eliminan; las anteriores detienen cada listado en
  1000. Actualice.
- **El límite del servidor para la cuenta de enlace.** Auméntelo (en OpenLDAP `olcLimits … size.prtotal`, en AD
  `MaxPageSize` / `MaxResultSetSize`) o reduzca `UserSearchPageSize`.

### Menos entradas de las esperadas, `isComplete: false`

El directorio detuvo la búsqueda: un límite de tiempo, un límite de tamaño o una conexión interrumpida. El log contiene
el error LDAP.

### Falta un grupo

Las entradas `posixGroup` no se listan (siguen utilizándose para los roles). Solo se listan `group`, `groupOfNames`
y `groupOfUniqueNames` bajo el DN base.

### Las tarjetas del panel dicen "API unavailable" para grupos o unidades

Un problema conocido: el panel solicita 1000 entradas por página para contarlas y el máximo de la API
es 200, por lo que responde con `400` (`Page size must be between 1 and 200` en el log). Las páginas de Grupos y
Unidades organizativas en sí funcionan.

## Los cambios se rechazan

| Respuesta | Causa |
| --- | --- |
| `403` | Le falta el permiso o el objetivo está protegido: tiene más privilegios que usted, pertenece a uno de los grupos protegidos de Active Directory o lleva `adminCount`, figura en `DirectoryProtection:ProtectedGroups`, o es la cuenta de enlace. La línea del log del rechazo indica cuál es. |
| `409` | Ya existe; o está intentando eliminar una unidad que aún tiene entradas; o un correo electrónico ya está en uso por otra cuenta. |
| `502` "The directory rejected …" | El directorio rechazó la escritura. Habitual: la cuenta de enlace carece del permiso (delegación/ACL); una infracción de esquema (por ejemplo, crear un equipo en OpenLDAP, donde `person` exige `sn`); una contraseña que la política del directorio rechaza; un puerto de Global Catalog, que es de solo lectura. |
| `502` al cambiar la contraseña contra AD | AD acepta `unicodePwd` solo a través de una conexión cifrada: use `Ldaps`. |
| `404` tras un cambio de nombre | Los id se derivan del DN; vuelva a listar para obtener el nuevo id. |
| `501` | Grupos en el proveedor `ActiveDirectory` de Windows; use `StandardLdap`. |

## Trabajos masivos

- **Estado `404`**: la API se reinició; los trabajos en cola residen en memoria y se pierden.
- **Las filas fallan con "not found for update"**: el campo `email` de una fila de actualización debe encontrar la cuenta.
- **Cada fila falla con un mensaje de permiso**: el lote tiene filas de creación y le falta
  `users.create`, o filas de actualización y le falta `users.update`.

## Directorio de pruebas local (`deploy/dev`)

- **`permission denied … docker.sock`**: su usuario no pertenece al grupo `docker`. Use `sudo` o añada
  el usuario al grupo (`sudo usermod -aG docker $USER` y vuelva a iniciar sesión).
- **Los cambios de datos no aparecen**: los archivos LDIF solo se cargan en el primer arranque de un directorio vacío:
  `down -v` y luego `up`.
- **Una cuenta deshabilitada hace bind con `ldapsearch` pero no puede iniciar sesión**: es el comportamiento esperado. OpenLDAP no actúa
  sobre `userAccountControl`; la API lo lee y rechaza la cuenta.
- Más detalles en [Directorio de pruebas local](local-directory.md#en-qué-se-diferencia-de-un-active-directory-real).

## Pruebas

`SigningIn_ToADirectoryWithNoServer_IsAGatewayFailure_NotAnUnexpectedError` falla cuando su
`Nelsar.Axia.Api/appsettings.json` local establece `Ldap:Server`: la prueba espera que no haya un servidor predeterminado, y el
host de pruebas lee ese archivo. CI no tiene ese archivo. Ejecute las pruebas apartando ese archivo o ignore
esa prueba en local.
