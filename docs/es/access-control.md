---
title: Control de acceso
parent: Español
nav_order: 8
lang: es
description: >-
  Acceso basado en roles en Nelsar.Axia: roles, el catálogo de permisos, asignaciones de roles
  desde grupos del directorio, cuentas y grupos protegidos.
---

# Control de acceso

Quién puede hacer qué y cómo se decide.

En resumen: **iniciar sesión demuestra quién es usted** (un enlace LDAP, o *bind*). **Sus grupos del
directorio deciden sus roles** (asignaciones de roles). **Sus roles deciden sus permisos**
(concesiones de rol). **Cada operación comprueba un permiso**, y las operaciones sobre otras cuentas y
grupos añaden la comprobación de que el objetivo no tenga más privilegios que usted.

## Permisos

El catálogo es fijo en el código. Cada permiso protege exactamente un tipo de operación.

| Permiso | Permite |
| --- | --- |
| `users.read` | Consultar una cuenta, buscar cuentas y leer los atributos sin procesar de una cuenta. |
| `users.list` | Enumerar todas las cuentas del directorio (`GET /api/v1/users`). |
| `users.create` | Crear una cuenta. |
| `users.update` | Cambiar el nombre, el correo electrónico o la contraseña de una cuenta. |
| `users.delete` | Eliminar una cuenta. |
| `users.bulk` | Enviar lotes masivos, síncronos o en cola, y leer su estado. Cada fila también necesita `users.create` o `users.update`. |
| `users.generate` | Ejecutar el generador de nombres de inicio de sesión y su comprobación de conflictos. |
| `groups.read` | Listar y leer grupos. |
| `groups.manage` | Crear, renombrar, mover, editar la pertenencia y eliminar grupos. |
| `orgunits.read` | Listar y leer unidades organizativas. |
| `orgunits.manage` | Crear, renombrar, mover y eliminar unidades. |
| `computers.read` | Listar y leer cuentas de equipo. |
| `computers.manage` | Crear, renombrar, mover, habilitar/deshabilitar y eliminar cuentas de equipo. |
| `audit.read` | Leer el registro de auditoría. |
| `providers.manage` | Gestionar los directorios almacenados en la base de datos. |
| `ratelimits.manage` | Leer y cambiar la configuración de límites de tasa. |
| `roles.manage` | Editar las asignaciones de roles y lo que cada rol puede hacer. **Equivalente a root**: quien lo posee puede concederse todo lo demás. |

`GET /api/v1/me/permissions` responde con el conjunto actual de quien llama.

## Roles

Cinco, fijos: `Admin`, `UserCreator`, `UserEditor`, `UserDeleter`, `User`.

Lo que contiene cada uno en una base de datos recién creada:

| Permiso | User | UserCreator | UserEditor | UserDeleter | Admin |
| --- | :-: | :-: | :-: | :-: | :-: |
| `users.read` | ✓ | ✓ | ✓ | ✓ | ✓ |
| `groups.read` | ✓ | ✓ | ✓ | ✓ | ✓ |
| `orgunits.read` | ✓ | ✓ | ✓ | ✓ | ✓ |
| `computers.read` | ✓ | ✓ | ✓ | ✓ | ✓ |
| `users.list` | | ✓ | | | ✓ |
| `users.create` | | ✓ | | | ✓ |
| `users.generate` | | ✓ | | | ✓ |
| `users.bulk` | | ✓ | ✓ | | ✓ |
| `users.update` | | | ✓ | | ✓ |
| `users.delete` | | | | ✓ | ✓ |
| `groups.manage`, `orgunits.manage`, `computers.manage` | | | | | ✓ |
| `audit.read`, `providers.manage`, `ratelimits.manage`, `roles.manage` | | | | | ✓ |

Notas:

- **`User`** es el que recibe todo el mundo. Una cuenta que no pertenece a ningún grupo asignado
  inicia sesión como `User`, por lo que puede leer y nada más.
- **Cambiar la estructura del directorio** (grupos, unidades, equipos) está reservado de forma
  predeterminada a Admin, porque la gestión de grupos es una vía hacia cualquier rol: añadirse al
  grupo asignado a Admin.
- **`users.bulk` nunca añade permisos.** Las filas de creación de un lote necesitan `users.create` y
  las de actualización `users.update`, lo cual se comprueba al enviarlo y de nuevo cuando se ejecuta
  un trabajo en cola.

### Editar lo que contiene un rol

`PUT /api/v1/roles/{role}/permissions`, o la pantalla de roles de la consola, requiere
`roles.manage`. Se aplican tres reglas:

- `Admin` no se puede editar. Siempre lo tiene todo.
- `roles.manage` no se puede conceder a ningún otro rol.
- Nadie puede conceder un permiso que no tenga él mismo.

Los cambios llegan a las sesiones iniciadas en un plazo de 30 segundos (caché de permisos).

Nota de actualización: una compilación temprana concedía a todas las cuentas con sesión iniciada los
permisos de gestión. La migración `RevokeAccidentalDefaultGrants` elimina exactamente esas
concesiones al actualizar.

## Asignaciones de roles

Una asignación de rol indica: *los miembros de este grupo del directorio obtienen este rol*.

| Campo | Significado |
| --- | --- |
| `groupName` | El **nombre distintivo completo** del grupo. Se almacena normalizado. |
| `roleName` | Uno de los cinco roles. |
| `providerId` | Un id de directorio para aplicarlo solo allí, o vacío para todos los directorios. |
| `priority` | Orden para el rol *mostrado* de una cuenta. El valor menor va primero. |

Cómo se aplican, en cada petición:

1. Lee los grupos de la cuenta con sesión iniciada (consulte [Directorios → Pertenencia a grupos](directories.md#pertenencia-a-grupos)).
2. Recopila todas las asignaciones cuyo grupo sea uno de ellos, tanto de las asignaciones de este
   directorio como de las globales.
3. **Los permisos son la unión** de todo lo que conceden esos roles. Cuando no coincide ninguna
   asignación, la cuenta tiene el rol `User` y sus permisos. `User` no se añade además de los roles
   asignados, por lo que un rol que edite hasta dejarlo sin permisos realmente no concede nada; las
   concesiones predeterminadas incluyen los permisos de lectura en cada rol.
4. El único rol que se muestra en la consola y en `UserDto.role` es la primera coincidencia: una
   asignación limitada a este directorio prevalece sobre una global para el mismo grupo y, después,
   gana la `priority` menor. Esto es solo para visualización; no limita los permisos del paso 3.

Las asignaciones proceden de dos sitios:

- **Configuración**, `RoleMappings:GroupDns`: se inicializan como asignaciones globales en una base
  de datos recién creada. Consulte [Configuración](configuration.md#rolemappings).
- **La API y la consola**: `/api/v1/role-mappings`, que requiere `roles.manage`. Las asignaciones
  nuevas y editadas deben indicar el grupo por su DN.

### Asignaciones por nombre (heredado)

Las compilaciones anteriores a las asignaciones por DN almacenaban solo el CN del grupo
(`Administrators`). Una asignación así coincide con **todos** los grupos con ese CN en cualquier
lugar del directorio, de modo que cualquiera con permiso para crear un grupo podría crear su propio
`Administrators`. Por lo tanto:

- se **ignoran** de forma predeterminada, registrando un error por cada una en cada inicio y
  marcándolas en la consola;
- se convierten a DN automáticamente, una sola vez, para las asignaciones globales de los roles
  listados en `RoleMappings:GroupDns`;
- solo se vuelven a tener en cuenta si `RoleMappings:AllowMappingsByName=true`, lo que vuelve a
  abrir la brecha.

La API se niega a iniciar a menos que alguna asignación conceda Admin por DN.

## Objetivos protegidos

Un permiso indica qué tipo de cambio puede hacer, no a quién. El trabajo sobre el directorio se
ejecuta con la cuenta de enlace, que puede modificar a cualquiera. Así que las operaciones sobre otra
cuenta o grupo añaden una segunda comprobación: **el objetivo no debe tener más privilegios que
quien llama.**

| Objetivo | Quién puede cambiarlo |
| --- | --- |
| Una cuenta cuyos permisos aquí no sean un subconjunto de los suyos | nadie salvo alguien que tenga al menos esos |
| Un grupo asignado a un rol que concede algo que a usted le falta | lo mismo |
| Una cuenta o grupo que Active Directory protege: uno de sus grupos protegidos (Domain Admins, Enterprise Admins, Schema Admins, Administrators, Account/Server/Backup/Print Operators, …), cualquier miembro de uno de ellos por muy anidado que esté, el Administrator integrado y `krbtgt`, y cualquier objeto que tenga `adminCount=1` | solo quien tenga **todos** los permisos |
| Un grupo incluido en `DirectoryProtection:ProtectedGroups`, y sus miembros | solo quien tenga **todos** los permisos |
| La cuenta de enlace (`Ldap:AdminUsername`) | **nadie** |
| Un equipo que sea controlador de dominio (de escritura o de solo lectura), un objeto crítico del sistema, miembro de un grupo protegido o que tenga `adminCount=1` | solo quien tenga **todos** los permisos |
| Una unidad organizativa, para renombrarla o moverla, evaluada según lo que hay debajo de ella: un grupo asignado a un rol, cualquiera de los elementos anteriores o la cuenta de enlace | igual que para lo que hay debajo de ella |

La pertenencia se consulta al directorio cuando importa —por los SID de los grupos y la regla de
cadena de pertenencia de AD— en lugar de leerse solo a partir de `adminCount`. `adminCount` lo
establece SDProp, que en Windows se ejecuta una vez cada hora, por lo que un nuevo administrador de
dominio quedaba desprotegido hasta la siguiente ejecución; Samba no tiene SDProp y nunca lo
establece en un administrador creado después de crear el dominio.

Esto se aplica a actualizar, restablecer la contraseña y eliminar cuentas (individualmente y en
lote), a cambiar, modificar la pertenencia y eliminar grupos, a cambiar, habilitar, deshabilitar y
eliminar equipos, y a renombrar y mover unidades organizativas. Una fila rechazada en un lote solo
hace fallar esa fila.

Una unidad se evalúa por su contenido porque renombrarla o moverla cambia la dirección de todo lo que
hay debajo de ella: un grupo asignado a un rol por DN deja de coincidir con su asignación, y un grupo
en `ProtectedGroups` deja de estar protegido. Cambiar solo la descripción de una unidad, o
eliminarla (el directorio rechaza eliminar una que no esté vacía), no arrastra nada consigo y no se
comprueba.

Ejemplos:

- Un editor puede restablecer la contraseña de un compañero, no la de un administrador.
- Alguien con `groups.manage` no puede añadirse a sí mismo al grupo asignado a Admin a menos que
  ya tenga todo lo que tiene Admin.
- Un administrador de dominio cuyos grupos no están asignados a ningún rol es un simple `User` aquí,
  pero su cuenta sigue protegida porque pertenece a Domain Admins.
- Alguien con `orgunits.manage` no puede mover la unidad que contiene el grupo asignado a Admin, lo
  que le habría permitido, con `users.update`, restablecer la contraseña de un administrador mientras
  la asignación no coincidía con nadie y volver a moverla después.
- Alguien con `computers.manage` puede deshabilitar una estación de trabajo, no un controlador de
  dominio.

El rechazo es un `403` que no indica qué permiso tiene el objetivo; el registro contiene el
detalle.

## Sesiones y tokens

- Se emite un token tras un enlace (bind) correcto y dura `Jwt:ExpiresInMinutes` (60).
- Lleva el DN de la entrada y el directorio. Los permisos **no** están en él; se vuelven a leer en
  cada petición (caché de 30 segundos).
- Sacar a alguien de un grupo asignado surte efecto en un plazo de 30 segundos.
- Eliminar la cuenta, o desactivarla en el directorio, cierra su sesión en un plazo de 30 segundos:
  la siguiente petición recibe un `401`. Desactivada significa deshabilitada o caducada en Active
  Directory (`userAccountControl`, `accountExpires`), bloqueada por un administrador mediante la
  política de contraseñas de OpenLDAP (`pwdAccountLockedTime` con valor `000001010000Z`) o
  `loginDisabled` en eDirectory.
- Un bloqueo tras inicios de sesión fallidos **no** cierra una sesión, a propósito: cualquiera puede
  provocarlo escribiendo mal una contraseña. Impide un nuevo inicio de sesión en el enlace (bind).
- No hay cierre de sesión ni revocación en el servidor, por lo que un token robado sigue siendo
  utilizable hasta que caduca. Acorte la duración cuando esto importe.
- Los tokens emitidos por compilaciones anteriores a las sesiones vinculadas a DN carecen del DN y se
  rechazan; al iniciar sesión de nuevo se emite uno nuevo.

## La consola no es un control

La consola oculta menús y botones según el rol, por comodidad. Todas las comprobaciones descritas
aquí las realiza la API. Una petición elaborada manualmente obtiene exactamente la misma respuesta
que una desde la consola.
