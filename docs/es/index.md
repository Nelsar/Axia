---
title: Español
nav_order: 24
has_children: true
permalink: /es/
lang: es
description: >-
  Consola web autoalojada y API REST para Active Directory y OpenLDAP: usuarios, grupos,
  unidades organizativas y cuentas de equipo, con control de acceso basado en roles, registro de
  auditoría y aprovisionamiento masivo.
---

# Nelsar.Axia — consola web y API REST de código abierto para Active Directory y LDAP

**Nelsar.Axia** es una interfaz web autoalojada y una API REST para gestionar **Active Directory**,
**Samba AD**, **OpenLDAP** y otros directorios LDAP desde el navegador: usuarios, grupos, unidades organizativas (OU)
y cuentas de equipo, en varios directorios desde una sola instancia — con acceso basado en roles,
un registro de auditoría y aprovisionamiento masivo de usuarios.

Desarrollado sobre .NET 10 (ASP.NET Core) con una consola en React/TypeScript. Bajo licencia Apache 2.0.

[Pruébelo en cinco minutos](#pruébelo-en-cinco-minutos){: .btn .btn-primary .mr-2 }
[Leer la documentación](README.md){: .btn .mr-2 }
[Blog](blog/index.md){: .btn .mr-2 }
[Código fuente en GitHub](https://github.com/Nelsar/Axia){: .btn }

![La pantalla de usuarios: cada cuenta con el rol con el que inicia sesión](../screenshots/users.png)

## A quién va dirigido

- **Administradores de TI** que desean delegar las tareas rutinarias del directorio —crear cuentas,
  restablecer atributos, añadir personas a grupos— al personal de soporte técnico o de RR. HH. a través
  de un navegador, sin darles RSAT, un equipo Windows unido al dominio ni un cliente LDAP directo.
- **Equipos que utilizan OpenLDAP o una combinación de AD y LDAP** que desean una única consola y una
  única API para todos sus directorios.
- **Desarrolladores que automatizan el ciclo de vida de las identidades** —altas, bajas, creación
  masiva de cuentas— que prefieren invocar una API REST documentada (OpenAPI/Swagger) en lugar de
  escribir scripts LDAP manualmente.

## Qué hace

- **Usuarios** — búsqueda, lectura, creación, actualización y eliminación; atributos sin procesar del
  directorio bajo demanda; operaciones masivas; un generador de patrones para nombres de cuenta en
  lote con transliteración y vista previa de conflictos en LDAP. Consulte [Funcionalidades](features.md).
- **Grupos, unidades organizativas, cuentas de equipo** — operaciones CRUD completas sobre el árbol del directorio.
- **Varios directorios a la vez** — Active Directory y OpenLDAP uno junto al otro, sobre LDAPS o
  StartTLS, con servidores de respaldo (failover). Consulte [Directorios](directories.md).
- **Asignaciones de roles** — los grupos del directorio se asignan a roles de la aplicación, de forma
  global o por directorio, y nadie puede actuar sobre una cuenta que pueda hacer más que la propia.
  Consulte [Control de acceso](access-control.md).
- **Registro de auditoría** — cada inicio de sesión y cada intento de modificar un directorio o la
  configuración de la aplicación, permitido o rechazado, con quién lo realizó.
- **API REST** — todo lo que hace la consola, documentado y versionado. Consulte [API REST](api.md).
- **Nueve idiomas de interfaz**, incluidos árabe y hebreo con diseño invertido.

| | |
| --- | --- |
| ![Generador de patrones: nombres cirílicos transliterados en nombres de inicio de sesión y comprobados contra el directorio](../screenshots/generator.png) | ![Registro de auditoría: cambios realizados e intentos rechazados, con quién los realizó](../screenshots/audit.png) |
| **Generador de patrones** — nombres transliterados en inicios de sesión, cada uno comprobado contra el directorio. | **Registro de auditoría** — cambios e intentos rechazados, con quién los realizó. |
| ![Asignaciones de roles: grupos del directorio asignados a los roles de la consola](../screenshots/role-mappings.png) | ![Grupos bajo el DN base con sus miembros](../screenshots/groups.png) |
| **Asignaciones de roles** — qué grupo del directorio concede qué rol. | **Grupos** — los grupos del directorio y sus miembros. |

## Comparativa

| | Nelsar.Axia | ADUC / RSAT | phpLDAPadmin | Apache Directory Studio |
| --- | --- | --- | --- | --- |
| Se ejecuta en un navegador | sí | no — aplicación de escritorio para Windows | sí | no — aplicación de escritorio |
| API REST para automatización | sí | no (PowerShell) | no | no |
| Active Directory y OpenLDAP | ambos | solo AD | ambos | ambos |
| Varios directorios en una sola instancia | sí | un dominio cada vez | sí | sí |
| Permisos asignados desde grupos del directorio | sí | delegación de AD | no — los derechos de la cuenta de enlace | no |
| Registro de auditoría de cambios | sí | registro de eventos de Windows | no | no |
| Creación masiva con patrones de nombres | sí | no — csvde o PowerShell | importación LDIF | importación LDIF |
| LDAPS / StartTLS hacia el directorio | sí — LDAPS de forma predeterminada | sí | sí | sí |

## Pruébelo en cinco minutos

La API, la consola y un OpenLDAP con cuentas de demostración, en Docker. Solo requiere Docker con
Compose v2 y nada más.

```bash
git clone https://github.com/Nelsar/Axia.git
cd Axia
docker compose up
```

Descarga las imágenes publicadas para amd64 y arm64. Cuando la API muestre `Now listening on`, abra <http://localhost:8080> e inicie sesión como `admin.demo`
con la contraseña `Axia-Demo-1`. Las demás cuentas de demostración, así como las dos formas de ejecutarlo contra su
propio directorio, se encuentran en [Instalación](installation.md). En un servidor Windows sin Docker, el
[Instalador de Windows](installation-windows.md) adjunto a cada versión instala la API y su consola
como un servicio. Antes de ponerlo frente a usuarios reales, lea
[Despliegue en producción](production.md) y las
[limitaciones conocidas](https://github.com/Nelsar/Axia/blob/main/SECURITY.md#known-limitations).
