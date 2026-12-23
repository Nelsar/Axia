---
title: Documentación
parent: Español
nav_order: 1
permalink: /es/documentation/
lang: es
description: >-
  Dónde empezar y qué cubre cada página de la documentación de Nelsar.Axia.
---

# Documentación de Nelsar.Axia

Nelsar.Axia es una consola web autoalojada y una API REST para gestionar Active Directory, OpenLDAP y
otros directorios LDAP: usuarios, grupos, unidades organizativas y cuentas de equipo, con roles
asignados desde grupos del directorio, un registro de auditoría y aprovisionamiento masivo.

El [README](https://github.com/Nelsar/Axia#readme) es la versión breve. Esta carpeta es la
completa: cada funcionalidad, cada ajuste y los detalles que solo importan cuando se ejecuta contra
un directorio real.

## Por dónde empezar

| Si desea… | Lea |
| --- | --- |
| Verlo funcionando en cinco minutos | [Instalación → Inicio rápido](installation.md#opción-1-inicio-rápido-con-docker) |
| Ejecutarlo desde el código fuente contra su propio directorio | [Instalación → Desde el código fuente](installation.md#opción-2-desde-el-código-fuente-contra-su-directorio) |
| Desarrollar contra un directorio realista en su máquina | [Directorio de pruebas local](local-directory.md) |
| Instalarlo en Windows como un servicio | [Instalador de Windows](installation-windows.md) |
| Ponerlo frente a usuarios reales | [Despliegue en producción](production.md) |

## Referencia

| Página | Qué cubre |
| --- | --- |
| [Descripción general](overview.md) | De qué está compuesta la aplicación y los conceptos que utiliza el resto de la documentación: directorios, sesiones, roles, permisos e identificadores de entrada. |
| [Instalación](installation.md) | Requisitos y dependencias, y las tres formas de poner en marcha una instancia. |
| [Instalador de Windows](installation-windows.md) | El MSI: un servicio de Windows sin Docker, instalaciones desatendidas, actualizaciones y despliegue por catálogo. |
| [Directorio de pruebas local](local-directory.md) | El OpenLDAP de desarrollo en `deploy/dev`: un dominio con estructura de AD con ~1500 cuentas, ~2000 equipos y ~110 grupos. |
| [Despliegue en producción](production.md) | Imagen de contenedor, secretos, proxy inverso y TLS, la cuenta de enlace, persistencia, actualizaciones y una lista de comprobación. |
| [Referencia de configuración](configuration.md) | Cada ajuste, su valor predeterminado y los casos en los que la API rechaza iniciarse. |
| [Directorios](directories.md) | Active Directory y OpenLDAP, seguridad de la conexión, varios directorios a la vez, conmutación por error (failover), qué se lee y qué se escribe. |
| [Control de acceso](access-control.md) | Roles, el catálogo de permisos, asignación de roles, cuentas y grupos protegidos. |
| [Funcionalidades](features.md) | Usuarios, operaciones masivas, el generador de nombres de inicio de sesión, grupos, unidades organizativas, equipos, registro de auditoría, límites de tasa y la consola. |
| [API REST](api.md) | Convenciones —autenticación, cabeceras, paginación y errores— y cada endpoint. |
| [Operaciones](operations.md) | Registro (logging) y envío de logs, la base de datos y migraciones, cachés y copias de seguridad. |
| [Solución de problemas](troubleshooting.md) | Rechazos al iniciar, fallos de inicio de sesión y listados anómalos, con sus causas. |
| [Desarrollo](development.md) | Arquitectura, compilación, pruebas y las convenciones que imponen las pruebas. |

## En otras partes del repositorio

- [SECURITY.md](https://github.com/Nelsar/Axia/blob/main/SECURITY.md) — el modelo de confianza, las
  limitaciones conocidas y cómo informar de una vulnerabilidad. Lea las limitaciones conocidas antes de desplegar.
- [CONTRIBUTING.md](https://github.com/Nelsar/Axia/blob/main/CONTRIBUTING.md) — cómo ejecutar lo que
  ejecuta CI y las convenciones que debe cumplir un pull request.
- [ROADMAP.md](https://github.com/Nelsar/Axia/blob/main/ROADMAP.md) — qué está planificado y qué aún
  no está hecho.
- [frontend/README.md](https://github.com/Nelsar/Axia/blob/main/frontend/README.md) — la estructura
  propia de la consola.
