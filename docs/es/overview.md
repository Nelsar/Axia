---
title: Descripción general
parent: Español
nav_order: 2
lang: es
description: >-
  De qué está compuesto Nelsar.Axia y los conceptos que utiliza el resto de la documentación:
  directorios, sesiones, roles, permisos e identificadores de entrada.
---

# Descripción general

Esta página describe de qué está compuesto Nelsar.Axia y define los términos que utiliza el resto
de la documentación.

## Las piezas

```
 navegador ──► consola (React, archivos estáticos) ──► API (ASP.NET Core, :5063 / :8080) ──► directorio (LDAP/LDAPS)
                                                        │
                                                        └──► base de datos PostgreSQL (configuración, registro de auditoría)
```

| Pieza | Qué es | Dónde se encuentra |
| --- | --- | --- |
| **API** | `Nelsar.Axia.Api`, una aplicación ASP.NET Core en .NET 10. Todas las operaciones pasan por ella y realiza todas las comprobaciones. | Proyectos `Nelsar.Axia.*` |
| **Consola** | Una aplicación de página única en React + TypeScript. No mantiene estado más allá de la sesión y no impone reglas; es una interfaz cómoda sobre la API. | `frontend/` |
| **Directorio** | Su Active Directory, OpenLDAP u otro servidor LDAP. Las cuentas, grupos, unidades y equipos residen allí y solo allí. | El suyo |
| **Base de datos** | PostgreSQL, o SQLite para una única instancia pequeña. Guarda lo que no está en el directorio: conexiones de directorio adicionales, asignaciones de roles, permisos de roles, ajustes de límites de tasa y el registro de auditoría. Se crea y migra en el primer inicio. | Un servidor PostgreSQL; o, para SQLite, un archivo junto a la API o en un volumen |

La aplicación nunca copia objetos del directorio en su base de datos. Cada listado y cada consulta
es una petición LDAP en vivo; cada cambio se escribe directamente en el directorio.

## Conceptos

### Directorio (proveedor)

Un *directorio* es un servidor LDAP, o un conjunto de servidores con conmutación por error
(*failover*), con un DN base y una cuenta de enlace (*bind*). El código y la API lo denominan
*proveedor* (*provider*). Puede proceder de tres lugares:

1. **El directorio predeterminado**: la sección `Ldap` de la configuración. Siempre existe uno; una
   petición que no nombra ningún directorio utiliza este.
2. **Directorios almacenados en la base de datos**: creados mediante `POST /api/v1/providers` o la
   pantalla *Proveedores LDAP* de la consola. Sus contraseñas de enlace se cifran con `Encryption:Key`.
3. **Directorios declarados en la configuración** bajo `Ldap:Providers:{id}`, principalmente para
   despliegues automatizados mediante scripts.

Una petición selecciona un directorio con la cabecera `X-LDAP-Provider-Id`. Consulte
[Directorios](directories.md).

### Tipo de proveedor

Cómo se comunica la API con un directorio:

- **`StandardLdap`** (el predeterminado y el recomendado): LDAP v3 estándar (RFC 4511) a través de
  la biblioteca Novell LDAP. Funciona contra Active Directory, OpenLDAP y eDirectory, en cualquier
  sistema operativo, sobre LDAPS o StartTLS.
- **`ActiveDirectory`**: `System.DirectoryServices`. Solo se ejecuta en Windows, la API rechaza
  iniciarse con él en otros sistemas y gestiona menos tipos de objetos: los grupos devuelven
  `501 Not Implemented`. Prefiera `StandardLdap` incluso contra AD.

### Sesión

Iniciar sesión es un *bind* LDAP con el propio nombre de usuario y contraseña del usuario contra el
directorio elegido. Si el enlace tiene éxito, la API emite un token portador JWT. El token
registra:

- la entrada del directorio (su DN) que demostró la contraseña;
- el directorio en el que inició sesión.

Cada petición posterior se realiza *como esa entrada, en ese directorio*. Una petición que indique
un directorio diferente en `X-LDAP-Provider-Id` es rechazada en lugar de atenderse desde otro.

Los tokens duran `Jwt:ExpiresInMinutes` (60 por defecto) y no se pueden revocar. No hay cierre de
sesión en el servidor ni token de actualización (*refresh token*), pero una cuenta deshabilitada en
el directorio pierde su sesión en un plazo de 30 segundos. Consulte
[SECURITY.md](https://github.com/Nelsar/Axia/blob/main/SECURITY.md#known-limitations).

### Roles y permisos

- Un **permiso** es una operación protegida, por ejemplo `users.create` o `groups.manage`. El
  catálogo es fijo en el código; hay 17. Consulte [Control de acceso](access-control.md#permisos).
- Un **rol** es un conjunto con nombre de permisos: `Admin`, `UserCreator`, `UserEditor`,
  `UserDeleter`, `User`. El conjunto de roles es fijo; lo que contiene cada uno es editable, excepto
  `Admin`, que siempre lo tiene todo.
- Una **asignación de rol** concede un rol a los miembros de un grupo del directorio, identificado
  por su DN.

Los permisos se calculan en cada petición (con caché de 30 segundos) a partir de la pertenencia
actual a grupos de la entrada que ha iniciado sesión. Nunca se leen del token, por lo que eliminar
a alguien de un grupo surte efecto en medio minuto sin necesidad de cerrar su sesión.

Una cuenta que no pertenece a ningún grupo asignado inicia sesión con el rol `User`, que solo puede
leer.

### Identificadores de entrada

Los usuarios, grupos, unidades y equipos se direccionan en la API mediante un `id` (un GUID). El
identificador no se almacena en ningún sitio. Se deriva de la propia entrada (en el caso de grupos,
unidades y equipos, a partir del DN), por lo que **cambia cuando una entrada se renombra o se
mueve**. Un cliente que conserve un `id` tras un cambio de nombre recibirá un `404` y deberá volver
a listar.

### Registro de auditoría

Cada inicio de sesión, y cada intento de modificar el directorio o los ajustes de la aplicación, se
escribe en el registro de auditoría: quién lo hizo, sobre qué, si se permitió y cuándo. Esto incluye
los intentos rechazados. Consulte [Funcionalidades → Registro de auditoría](features.md#registro-de-auditoría).

## Estructura del código

```
Nelsar.Axia.Domain          entidades, objetos de valor (DistinguishedName, Email), servicios puros
Nelsar.Axia.Application     casos de uso como comandos y consultas de MediatR; validación, comprobaciones
                            de permisos, auditoría y registro como comportamientos de la canalización (pipeline behaviours)
Nelsar.Axia.Infrastructure  proveedores LDAP, EF Core (PostgreSQL, SQLite), cifrado, tokens, trabajos en segundo plano
Nelsar.Axia.Migrations.*    las migraciones del esquema, un proyecto por base de datos
Nelsar.Axia.Api             controladores, middleware, raíz de composición, observabilidad
Nelsar.Axia.Contracts       DTOs e interfaces de módulo compartidas entre capas
Nelsar.Axia.Tests           pruebas xUnit (unitarias, de integración, de arquitectura)
frontend/                   la consola (React, TypeScript, Vite)
deploy/quickstart           lo que monta el inicio rápido de Docker: LDIF de demostración, generador de claves/certificados
deploy/dev                  el directorio de pruebas local para desarrollo
```

Las comprobaciones de permisos ocurren en la capa Application, antes de que se ejecute un caso de
uso, no en los controladores. No es posible alcanzar un manejador (*handler*) sin superar la
comprobación, y una prueba verifica esto para cada caso de uso protegido. Consulte
[Desarrollo](development.md).
