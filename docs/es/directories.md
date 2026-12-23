---
title: Directorios
parent: Español
nav_order: 7
lang: es
description: >-
  Gestión de Active Directory y OpenLDAP con Nelsar.Axia: LDAPS y StartTLS, varios directorios
  a la vez, conmutación por error (failover), y qué se lee y qué se escribe.
---

# Directorios

Cómo se conecta la aplicación a servidores Active Directory y LDAP, cómo funciona con varios a la
vez, qué lee y qué escribe. Esto último es lo que más importa antes de apuntarla a producción.

## Directorios compatibles

| Directorio | Leer, buscar, iniciar sesión | Gestionar | Notas |
| --- | --- | --- | --- |
| **OpenLDAP** | sí | usuarios, grupos, unidades, equipos (con un esquema similar al de AD) | |
| **Active Directory** | sí | usuarios, grupos, unidades, equipos | Las cuentas y los grupos se crean como `user` y `group` de seguridad propios de AD. |
| **Samba AD** | sí | como Active Directory | Probado en CI contra Samba 4.22. Consulte [Samba AD](#samba-ad). |
| **Novell eDirectory** | sí | como OpenLDAP | Menos probado. |
| Otros servidores LDAP v3 | probable | probable | Cualquiera con entradas `person`, enlace simple y paginación RFC 2696. |

## Tipos de proveedor

| | `StandardLdap` | `ActiveDirectory` |
| --- | --- | --- |
| Biblioteca | Novell LDAP (RFC 4511) | `System.DirectoryServices` |
| SO | cualquiera | **Solo Windows**; en cualquier otro lugar rechaza iniciarse |
| Directorios | AD, Samba AD, OpenLDAP, eDirectory | AD |
| Seguridad de la conexión | LDAPS, StartTLS, None | LDAPS, None (sin StartTLS) |
| Grupos | completa | `501 Not Implemented` |
| Recomendado | **sí** | no |

El resto de esta página trata sobre `StandardLdap` salvo que se indique lo contrario.

## Seguridad de la conexión

| `Security` | Puerto | En la red |
| --- | --- | --- |
| `Ldaps` (predeterminado) | 636 | TLS desde el primer byte. |
| `StartTls` | 389 | Conexión sin cifrar actualizada con StartTLS; falla si la actualización falla y nunca retrocede a texto plano. |
| `None` | 389 | LDAP sin cifrar. **La contraseña de cada usuario al iniciar sesión y la contraseña de enlace en cada conexión cruzan la red de forma legible.** Se registra una advertencia cada vez. |

El inicio de sesión es un enlace simple con la contraseña del usuario. Por eso aquí TLS importa más
que en la mayoría de clientes LDAP.

**Los certificados se verifican siempre.** El certificado del servidor debe encadenarse a una CA en
la que confíe el anfitrión o que esté indicada en `Ldap:TrustedCaCertificatePath`, y debe incluir el
nombre del anfitrión al que se conecta la API. No existe ningún ajuste que omita alguna de estas dos
comprobaciones. Para confiar en una CA interna sin instalarla en todo el sistema:

```jsonc
"Ldap": { "TrustedCaCertificatePath": "/etc/nelsar-axia/corp-ca.pem" }
```

El archivo puede contener el certificado de la CA o, en el caso de un servidor con certificado
autofirmado, el propio certificado del servidor. Un mismo archivo se aplica a todos los directorios
`StandardLdap`, incluidos los almacenados en la base de datos.

No se comprueba la revocación (CRL/OCSP). Consulte
[SECURITY.md](https://github.com/Nelsar/Axia/blob/main/SECURITY.md#known-limitations).

**Active Directory** necesita un certificado en sus controladores de dominio para LDAPS (AD CS, o
cualquier CA en la que confíe el anfitrión de la API). AD solo acepta cambios de contraseña
(`unicodePwd`) a través de una conexión cifrada, por lo que `Security=None` contra AD hace que falle
el establecimiento de contraseñas.

**Global Catalog**: se aceptan los puertos 3268 y 3269 para lectura. Toda escritura se rechaza con
un mensaje que lo indica, porque el Global Catalog es de solo lectura.

## Varios directorios

Una instancia puede dar servicio a varios directorios: dos bosques de AD, AD más OpenLDAP, un
directorio de pruebas y uno de producción.

### De dónde proceden los directorios

| Origen | Gestionado mediante | Contraseña de enlace | Se muestra en el selector de inicio de sesión |
| --- | --- | --- | --- |
| Sección `Ldap` | configuración | configuración / entorno | como «default» (sin id) |
| Filas de la base de datos | `/api/v1/providers`, consola → *LDAP providers* | cifrada con `Encryption:Key` | sí, cuando está activo |
| Secciones `Ldap:Providers:{id}` | configuración | configuración / entorno | no |

Un directorio en base de datos tiene: nombre, anfitrión, puerto, seguridad, tipo de proveedor, hosts
de conmutación por error (failover), DN base, cuenta y contraseña de enlace, filtro de búsqueda de
usuarios, tamaño de página y un indicador de activo. Uno inactivo no se puede usar ni seleccionar.

Una base de datos recién creada no tiene filas de directorio: solo existe el directorio
predeterminado hasta que se añade uno. (La API también escribe una fila en una tabla heredada
`LdapConfigurations` en el primer arranque, apuntando a `localhost:389`. Nada la lee; no es un
directorio ni aparece en ningún sitio.)

### Elegir uno por petición

La cabecera `X-LDAP-Provider-Id` indica el directorio, mediante el GUID de la fila o la clave
`Ldap:Providers:{id}`.

- **Sin cabecera**: el directorio predeterminado (sección `Ldap`).
- **Al iniciar sesión**: la cabecera elige el directorio contra el que se comprueban las
  credenciales. La consola muestra un selector cuando hay más de uno (lee
  `GET /api/v1/providers/selectable`, anónimo y con límite de tasa, que devuelve solo ids y
  nombres).
- **Después de iniciar sesión**: el token queda vinculado al directorio en el que inició sesión. Una
  petición que indique otro directorio es rechazada y nunca se atiende desde uno distinto. Omitir la
  cabecera es válido.

Los fallos se mantienen separados:

| Situación | Estado |
| --- | --- |
| Id de directorio desconocido o inactivo | `400` |
| Directorio mal configurado (p. ej., el puerto contradice la seguridad) | `502` |
| Ningún anfitrión del directorio es accesible | `502` |

### Conmutación por error (failover)

Los *hosts de conmutación por error* de un directorio (separados por comas) se prueban en orden
después del anfitrión principal, cada uno con una sonda de conexión TCP de 2 segundos. Se utiliza el
primero que responda. La respuesta se almacena en caché durante 30 segundos; un fallo se almacena en
caché durante 5 segundos, para no sondear un directorio caído en cada petición.

Cambiar el anfitrión, el puerto o los hosts de conmutación por error de un directorio **requiere
volver a introducir su contraseña de enlace**. De lo contrario, la contraseña almacenada se enviaría
a donde apunte la nueva dirección. Cambiar su seguridad a `None` también lo requiere: de lo
contrario, la contraseña almacenada cruzaría la red sin cifrar. Pasar entre `Ldaps` y `StartTls`, o
activar el cifrado, no lo requiere.

Los directorios creados antes de que existiera LDAPS fueron establecidos a `None` por la migración
`AddProviderSecurity` para que siguieran funcionando. La consola los marca como *not encrypted* (sin
cifrar).

## Qué lee la aplicación

### Cuentas

- Una cuenta es cualquier entrada con `objectClass=person` que **no** sea `computer` ni `contact`.
  Los equipos y contactos quedan excluidos de toda búsqueda, listado y escritura de usuarios.
- El inicio de sesión busca el nombre de usuario bajo el DN base, probando por orden:
  `Ldap:UserSearchFilter` (`{0}` sustituido por el inicio de sesión escapado), luego `mail`,
  `userPrincipalName`, `sAMAccountName` y `uid` iguales al inicio de sesión, y, para un inicio de
  sesión `user@domain`, `sAMAccountName` o `uid` iguales a la parte anterior a `@`. Este último paso
  es para cuentas de AD que enlazan mediante un UPN implícito sin tener el atributo
  `userPrincipalName`. La primera entrada de cuenta encontrada es aquella contra la que se enlaza la
  contraseña. Si dos cuentas comparten un inicio de sesión o una dirección, gana la primera que se
  encuentre, así que manténgalos únicos.
- Atributos leídos: `cn`, `displayName`, `mail`, `uid`, `sAMAccountName`, `userPrincipalName`,
  `memberOf`, `objectClass`, `adminCount`, `objectSid`.
- `GET /api/v1/users/{id}/attributes` devuelve cada atributo de la entrada, listando por nombre los
  atributos de tipo credencial (contraseñas, LAPS) y ocultando sus valores.

### Pertenencia a grupos

La pertenencia, tanto para roles como para visualización, se lee desde ambos lados, de modo que un
directorio sin el overlay `memberof` también funciona:

| Clase de grupo | Atributo de pertenencia | Emparejado por |
| --- | --- | --- |
| `group` de AD, `groupOfNames` | `member` | DN de la cuenta |
| `groupOfUniqueNames` | `uniqueMember` | DN de la cuenta |
| `posixGroup` | `memberUid` | inicio de sesión de la cuenta |
| cualquiera | el propio `memberOf` de la cuenta | DN del grupo |

**Los grupos anidados no se siguen.** Asigne el grupo al que pertenece directamente una cuenta.

`memberUid` nombra un inicio de sesión, no una entrada, y permanece en el grupo después de eliminar
la cuenta. Por ello, crear una cuenta cuyo inicio de sesión siga figurando en un `posixGroup` se
rechaza con `409`, ya que la nueva cuenta se uniría a ese grupo —y obtendría su rol— en cuanto
iniciara sesión. Retire primero el inicio de sesión del grupo o utilice otra dirección.

### Listados

Los listados de todo el directorio (todos los usuarios, grupos, unidades, equipos) utilizan
resultados paginados RFC 2696, con tamaño de página `UserSearchPageSize` (500). Leen todo el
directorio y paginan el resultado para el cliente. Cuando el directorio detiene un listado a mitad
de camino, las páginas ya leídas se devuelven con `isComplete: false` en lugar de presentarse como el
conjunto completo. Las causas habituales son un límite de tamaño o de tiempo en el servidor, o una
pérdida de conexión.

### Equipos

Entradas con `objectClass=computer` (AD) o `objectClass=device` (RFC 4519, como usa OpenLDAP para
impresoras y dispositivos). En las entradas `device`, el sistema operativo y el estado habilitado se
informan como vacíos/`null`, sin suponerlos.

## Qué escribe la aplicación

Todo se escribe con la cuenta de enlace. Los nombres distintivos y los valores de filtro se escapan.

### Contraseñas

Se establecen según el método con el que el directorio las cifra (hash), nunca como un atributo en
texto plano. El método se detecta a partir del root DSE del directorio:

| El directorio anuncia | Método |
| --- | --- |
| Capacidades de AD | reemplazo de `unicodePwd` (requiere conexión cifrada) |
| Operación extendida Password Modify (RFC 3062) | Password Modify |
| ninguno de los dos | rechazado: no se escribe ninguna contraseña |

Cuando se crea una cuenta nueva y su contraseña es rechazada después (por ejemplo, por directiva), la
cuenta creada a medias se vuelve a eliminar.

### Cuentas nuevas

`POST /api/v1/users`, las filas de creación masiva y el autorregistro escriben primero una cuenta y
luego establecen su contraseña. El tipo de cuenta se decide por el root DSE del directorio: Active
Directory, el de Windows o el de Samba, lo indica en `supportedCapabilities`.

En Active Directory:

```
dn: CN=<name>,<Ldap:BaseDn>
objectClass: top, person, organizationalPerson, user
cn, displayName: <name>
sn: <last word of name>
mail: <e-mail>
sAMAccountName: <local part of the e-mail>
```

AD la crea deshabilitada; una vez establecida la contraseña, `userAccountControl` pasa a `512`
(`NORMAL_ACCOUNT`: habilitada, contraseña obligatoria). El inicio de sesión debe ser un
`sAMAccountName` válido —como máximo 20 caracteres y ninguno de `" / \ [ ] : ; | = , + * ? < >`—;
de lo contrario, se rechaza con `400` antes de escribir nada. Un nombre ya ocupado en el DN base
devuelve `409`.

En los demás directorios:

```
dn: uid=<local part of the e-mail>,<Ldap:BaseDn>
objectClass: top, person, organizationalPerson, inetOrgPerson
cn, displayName: <name>
sn: <last word of name>
mail: <e-mail>
uid: <local part>
```

- Las cuentas nuevas siempre van al **DN base**, no a una OU elegida. Muévalas después con las
  herramientas de su directorio.
- Si la contraseña es rechazada, o la cuenta no se puede habilitar, la entrada creada a medias se
  vuelve a eliminar.

### Cambios en cuentas

| Cambio | Atributo |
| --- | --- |
| Nombre | `displayName` |
| Correo electrónico | solo `mail`. El RDN y `uid` permanecen igual, por lo que el inicio de sesión no cambia. |
| Contraseña | como arriba |
| Eliminar | la entrada |

Las cuentas se direccionan siempre por DN, nunca volviendo a buscar un inicio de sesión o una
dirección.

### Grupos

- Crear, en Active Directory, escribe `objectClass: top, group` con `cn`, `sAMAccountName` (el mismo
  nombre), `groupType: -2147483646` —un grupo de seguridad global, lo que crean las propias
  herramientas de AD— y los miembros. En otros directorios `objectClass: top, groupOfNames` con
  `cn` y los miembros. En cualquier caso se requiere al menos un miembro, y una `description` si se
  proporciona.
- Renombrar un grupo de AD cambia su `cn`, no su `sAMAccountName` (su nombre anterior a Windows 2000).
- Renombrar, mover, descripción y pertenencia funcionan tanto en `group` de AD como en
  `groupOfNames` y `groupOfUniqueNames`. Guardar la pertenencia **la sustituye por completo** por la
  lista enviada.

### Unidades organizativas

`objectClass: top, organizationalUnit` con `ou` y `description`. Renombrar y mover son operaciones
LDAP ModDN. Eliminar una unidad que todavía tiene entradas es rechazado por el directorio y se
informa como `409`; no se elimina nada de forma recursiva.

### Equipos

Al crear se escribe la forma de AD:

```
objectClass: top, person, organizationalPerson, user, computer
cn: <name>
sAMAccountName: <name>$
userAccountControl: 4096           (WORKSTATION_TRUST_ACCOUNT)
description, dNSHostName           (when given)
```

Esto *preaprovisiona* una cuenta que una máquina puede reclamar cuando se une al dominio. No une a la
máquina al dominio. En OpenLDAP la clase `computer` debe existir en el esquema, y `person` de
OpenLDAP requiere `sn`, que no se escribe, por lo que **crear equipos falla contra OpenLDAP**
(`502`). Todo lo demás funciona.

Habilitar y deshabilitar alternan el bit `0x2` de `userAccountControl`, dejando intactas las demás
banderas. Renombrar actualiza `cn` y `sAMAccountName`. **Eliminar una cuenta de equipo revoca la
confianza de la máquina unida**; tendrá que volver a unirse al dominio.

### Qué no se modifica nunca

- La propia cuenta de enlace (`Ldap:AdminUsername`), por nadie.
- Nada privilegiado —en Active Directory cualquiera de sus grupos protegidos, localizados por SID, o
  un miembro de uno de ellos por muy anidado que esté, o cualquier objeto con `adminCount=1`; o un
  grupo incluido en `DirectoryProtection:ProtectedGroups` y sus miembros— salvo por quien llama si
  posee todos los permisos.

Consulte [Control de acceso](access-control.md#objetivos-protegidos).

## Preparación de un directorio

### Active Directory

1. LDAPS en los controladores de dominio, con un certificado cuyo nombre coincida con el que se
   conecta la API.
2. Una cuenta de servicio para el enlace (consulte
   [Despliegue en producción → La cuenta de enlace](production.md#la-cuenta-de-enlace)), no un Domain
   Admin.
3. Grupos de seguridad para los roles (p. ej. `Axia-Admins`, `Axia-Editors`). Incluya a las
   personas directamente en ellos; no se sigue el anidamiento.
4. `RoleMappings:GroupDns:Admin` establecido al DN del grupo de administradores.
5. `UserSearchFilter`: el valor predeterminado funciona. La propia API excluye del inicio de sesión a
   equipos y contactos, diga lo que diga el filtro.
6. `UserSearchPageSize` igual o inferior a `MaxPageSize` de AD (1000).

### Samba AD

Un controlador de dominio Samba es Active Directory para la API, a través de
`ProviderType: StandardLdap`: se aplican los pasos anteriores y todo lo que dice esta página sobre
AD. Lo que difiere:

1. **LDAPS o StartTLS.** Samba rechaza por defecto un enlace simple sobre LDAP sin cifrar
   (`ldap server require strong auth = yes`), por lo que `Security: None` falla en el enlace; déjelo
   así.
2. **El certificado.** Samba genera uno autofirmado en su primer arranque, en
   `/var/lib/samba/private/tls/`, solo para el propio nombre del servidor. Conéctese por ese nombre
   y confíe en su `ca.pem` con `Ldap:TrustedCaCertificatePath`, o —mejor aún— proporcione a Samba un
   certificado de su CA con todos los nombres que pueda usar la API (`tls certfile`, `tls keyfile`,
   `tls cafile` en `smb.conf`).
3. **La delegación** se configura con `samba-tool dsacl set`, o con ADUC de Windows conectado al DC
   de Samba, igual que en Windows AD. La cuenta de enlace tampoco debe ser Domain Admin.
4. **Sin SDProp.** Samba nunca establece `adminCount` en un administrador creado después de crear el
   dominio ([error 13954 de Samba](https://bugzilla.samba.org/show_bug.cgi?id=13954)). La API no
   depende de ello: los grupos protegidos se localizan por SID y sus miembros mediante la regla de
   cadena de pertenencia de AD, a ambas cosas responde Samba.
5. **Una contraseña restablecida** no anula la anterior de inmediato: Samba acepta la contraseña
   previa durante `old password allowed period` minutos, 60 por defecto.
6. `ProviderType: ActiveDirectory` (`System.DirectoryServices` de Windows) no está probado contra
   Samba; utilice `StandardLdap`.

[`deploy/dev/samba`](https://github.com/Nelsar/Axia/tree/main/deploy/dev/samba) construye un
controlador de dominio Samba con cuentas de demostración; CI ejecuta `SambaAdTests` contra él en cada
pull request. Consulte [Directorio de pruebas local](local-directory.md#samba-ad).

### OpenLDAP

1. TLS (`olcTLSCertificateFile`, etc.) y `Security: Ldaps` o `StartTls`.
2. Una cuenta de enlace con acceso de escritura a los subárboles que gestiona, mediante ACLs. Evite
   enlazar como el root DN de la base de datos en producción: omite las ACLs y los límites.
3. La operación extendida Password Modify (habilitada por defecto en `slapd`), para que las
   contraseñas sean cifradas (hash) por el servidor.
4. Grupos de rol (`groupOfNames` es el más sencillo).
5. `DirectoryProtection:ProtectedGroups` con los grupos cuyos miembros administran el directorio y
   el grupo Admin.
6. Para cuentas de equipo, un esquema con la clase `computer` de AD.
   [`deploy/dev/ad-schema.ldif`](https://github.com/Nelsar/Axia/blob/main/deploy/dev/ad-schema.ldif)
   es uno. Tenga en cuenta la limitación de `sn` indicada arriba.
