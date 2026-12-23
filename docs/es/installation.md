---
title: Instalación
parent: Español
nav_order: 3
lang: es
description: >-
  Requisitos y dependencias de Nelsar.Axia y las tres formas de poner en marcha una instancia:
  inicio rápido con Docker, desde el código fuente contra su directorio o contra un directorio
  de pruebas local.
---

# Instalación

Tres formas de poner en marcha una instancia, de la más rápida a la más cercana a un entorno real:

1. [Inicio rápido con Docker](#opción-1-inicio-rápido-con-docker): API, consola y un OpenLDAP de
   demostración, un solo comando. Para probarlo.
2. [Desde el código fuente, contra su directorio](#opción-2-desde-el-código-fuente-contra-su-directorio):
   la API y la consola se ejecutan desde el árbol de trabajo, apuntando a un servidor AD o LDAP
   que ya tenga.
3. [Desde el código fuente, contra el directorio de pruebas local](#opción-3-desde-el-código-fuente-contra-el-directorio-de-pruebas-local):
   lo mismo, contra un OpenLDAP desechable con estructura de AD en Docker. Para desarrollo.

La puesta en producción tiene su propia página: [Despliegue en producción](production.md). En Windows también
hay un MSI que lo instala como servicio, sin Docker: [Instalador de Windows](installation-windows.md).

## Requisitos

### Qué necesita según la opción

| | Inicio rápido | Desde el código fuente | Directorio de pruebas local |
| --- | --- | --- | --- |
| Docker Engine con Compose v2 | **sí** | — | **sí** |
| .NET SDK 10 | — | **sí** | **sí** |
| Node.js 22 (o 20.19+) y npm | — | **sí** | **sí** |
| Un servidor LDAP / AD accesible | — | **sí** | — (incluido) |
| PostgreSQL | — (incluido) | **sí**, o SQLite, o el de `deploy/dev` | — (incluido) |
| Herramientas cliente de OpenLDAP (`ldapsearch`, `ldapadd`) | — | opcional | opcional, para inspeccionarlo |
| Python 3 | — | — | solo para regenerar los datos de prueba |
| `openssl` | — | para generar claves | para generar claves |

Versiones con las que se compila y prueba el proyecto:

| Dependencia | Versión | Notas |
| --- | --- | --- |
| .NET SDK | 10.0 (10.0.112) | `global.json` no está fijado; cualquier SDK 10.0 debería servir. |
| ASP.NET Core runtime | 10.0 | Para ejecutar una compilación publicada sin el SDK. |
| Node.js | 22 (20.19+ funciona) | Vite 8 necesita 20.19 o 22.12 y posteriores. CI y la imagen Docker de la consola compilan con Node 22. |
| Docker / Compose | Compose v2 (`docker compose`, no `docker-compose`) | |
| Imagen de OpenLDAP (inicio rápido, dev) | `osixia/openldap:1.5.0` | |
| PostgreSQL | 17 (`postgres:17-alpine` en inicio rápido, dev y CI) | Cualquier versión compatible debería servir. |
| Imagen de nginx (contenedor de la consola) | `nginxinc/nginx-unprivileged:1.27-alpine` | |

### Sistema operativo

- **Linux, macOS, Windows**: todos funcionan bien para la API con `ProviderType=StandardLdap`.
- **Solo Windows**: `ProviderType=ActiveDirectory`. En cualquier otro sistema operativo, la API rechaza
  iniciarse con ese valor. `StandardLdap` se comunica igual de bien con Active Directory y es la opción recomendada.

### Bibliotecas de las que depende la API

Se restauran automáticamente con `dotnet restore`; se enumeran aquí para que sepa qué está ejecutando.

| Paquete | Para qué se usa |
| --- | --- |
| `Novell.Directory.Ldap.NETStandard` 3.6 | LDAP para el proveedor `StandardLdap` |
| `System.DirectoryServices` (+ `.AccountManagement`) 10.0 | el proveedor `ActiveDirectory` exclusivo de Windows |
| `Npgsql.EntityFrameworkCore.PostgreSQL` 10.0 | la base de datos, en PostgreSQL |
| `Microsoft.EntityFrameworkCore.Sqlite` 10.0 | la base de datos, en SQLite |
| `Microsoft.AspNetCore.Authentication.JwtBearer` 10.0 | tokens portadores (bearer) |
| `MediatR` 12, `FluentValidation` 12 | canalización de casos de uso y validación |
| `Serilog.AspNetCore` 10, `Serilog.Sinks.Http`, `Serilog.Sinks.Grafana.Loki` | registro estructurado y envío de logs |
| `Swashbuckle.AspNetCore` 6.6 | Swagger UI (solo en Development) |

La consola: React 19, TypeScript 7, Vite 8. Nada más en tiempo de ejecución.

### Red

| Origen | Destino | Puerto | Motivo |
| --- | --- | --- | --- |
| Navegador | consola | 5500 (dev) / 8080 (contenedor) | la interfaz de usuario |
| Navegador | API | 5063 (dev) | la consola llama directamente a la API en desarrollo; en la configuración con contenedores, nginx hace de proxy de `/api/` en su lugar |
| API | directorio | 636 (LDAPS, predeterminado), 389 (StartTLS o sin cifrar), 3268/3269 (Global Catalog, solo lectura) | todas las operaciones |
| API | PostgreSQL | 5432 | su propio estado; no se usa con SQLite |
| API | Logstash / Loki | según configuración | solo si el envío de logs está activado |

La API no realiza ninguna otra conexión saliente.

## Opción 1: Inicio rápido con Docker

Solo necesita Docker con Compose v2 y nada más.

```bash
git clone https://github.com/Nelsar/Axia.git
cd Axia
docker compose up
```

El primer arranque descarga las imágenes publicadas de la API y la consola desde GitHub Container
Registry, para amd64 y arm64. `docker compose up --build` las compila desde la copia local en su lugar,
lo que tarda unos minutos; también es lo que ocurre cuando la versión indicada en `docker-compose.yml` aún
no se ha publicado. Cuando la API muestre `Now listening on` en los logs, abra <http://localhost:8080>.

Todas las contraseñas de demostración son `Axia-Demo-1`:

| Usuario | Rol |
| --- | --- |
| `admin.demo` | Admin |
| `creator.demo` | UserCreator |
| `editor.demo` | UserEditor |
| `user.demo` | User |

Qué inicia `docker compose up` (consulte
[`docker-compose.yml`](https://github.com/Nelsar/Axia/blob/main/docker-compose.yml)):

| Servicio | Qué hace |
| --- | --- |
| `init` | Se ejecuta antes que los demás. Genera una CA y un certificado para el directorio, `Jwt__Key` y `Encryption__Key` de la API, y la contraseña de la base de datos en volúmenes de Docker. Solo crea lo que falta, así que se mantienen iguales entre reinicios. |
| `openldap` | OpenLDAP con el contenido de demostración de [`deploy/quickstart/bootstrap.ldif`](https://github.com/Nelsar/Axia/blob/main/deploy/quickstart/bootstrap.ldif), solo LDAPS, sin publicar al host. |
| `postgres` | PostgreSQL 17, la base de datos de la API, en el volumen `db-data`. Sin publicar al host. |
| `api` | La API: `ghcr.io/nelsar/axia-api`, o el árbol de trabajo con `--build`. Se conecta al directorio por LDAPS y verifica su certificado. |
| `console` | `ghcr.io/nelsar/axia-console`: nginx que sirve la consola compilada en `127.0.0.1:8080` y hace de proxy de `/api/` hacia la API. Es el único servicio publicado. |

El puerto se puede cambiar con `CONSOLE_PORT=9090 docker compose up`, y la versión de las imágenes con
`AXIA_VERSION=x.y.z docker compose up`.

`docker compose down` lo detiene; `docker compose down -v` también elimina el directorio, sus
certificados, las claves y la base de datos.

Un inicio rápido configurado en la versión 0.2 o anterior guardaba su base de datos en SQLite, en el volumen `api-data`, que
ya no se utiliza; el nuevo arranca vacío. [Migrar a otra base de datos](operations.md#moving-to-another-database)
explica cómo trasladar la anterior.

El directorio del inicio rápido solo es accesible dentro de Docker. Para ejecutar la API desde el código fuente contra un
directorio en su máquina, utilice la opción 3.

## Opción 2: Desde el código fuente, contra su directorio

### 1. Obtenga el código y restaure las dependencias

```bash
git clone https://github.com/Nelsar/Axia.git
cd Axia
dotnet restore
npm --prefix frontend ci
```

### 2. Cree los archivos de configuración

La API lee `Nelsar.Axia.Api/appsettings.json` y, en Development,
`appsettings.Development.json` encima de aquel. Ninguno está en el repositorio, porque ambos contienen
secretos. Parta de los ejemplos:

```bash
cp Nelsar.Axia.Api/appsettings.json.example Nelsar.Axia.Api/appsettings.json
cp Nelsar.Axia.Api/appsettings.Development.json.example Nelsar.Axia.Api/appsettings.Development.json
```

### 3. Genere las dos claves

```bash
openssl rand -base64 48   # Jwt:Key: clave de firma de tokens, de al menos 32 bytes
openssl rand -base64 32   # Encryption:Key: clave AES para las contraseñas de enlace almacenadas
```

Coloque la primera en `Jwt:Key` y la segunda en `Encryption:Key`. La API rechaza iniciarse
si falta cualquiera de las dos, es demasiado corta, tiene un formato incorrecto o sigue siendo el valor de marcador del archivo de ejemplo.

> Conserve `Encryption:Key` una vez que esté en uso. Las contraseñas de enlace de los directorios almacenadas en la base de datos
> se cifran con ella; una clave distinta las vuelve ilegibles hasta que se vuelvan a introducir.

### 4. Proporciónele una base de datos

El ejemplo de Development apunta al PostgreSQL en `deploy/dev`, que solo requiere Docker:

```bash
docker compose -f deploy/dev/docker-compose.ldap.yml up -d --wait postgres
```

Para usar su propio servidor, configure `ConnectionStrings:DefaultConnection` en
`appsettings.Development.json` con él. Para ejecutar sin ningún servidor de base de datos, utilice SQLite:

```jsonc
"Database": { "Provider": "Sqlite" },
"ConnectionStrings": { "DefaultConnection": "Data Source=nelsar-axia-dev.db" }
```

La API crea sus tablas en el primer arranque. Consulte
[Configuración](configuration.md#database-and-connectionstrings).

### 5. Apúntela a su directorio

Edite la sección `Ldap`. Para Active Directory sobre LDAPS:

```jsonc
"Ldap": {
  "Server": "dc01.corp.example.com",        // debe coincidir con un nombre del certificado del DC
  "Security": "Ldaps",                       // valor predeterminado; puerto 636
  "BaseDn": "DC=corp,DC=example,DC=com",
  "AdminUsername": "svc-axia@corp.example.com",
  "AdminPassword": "…",
  "ProviderType": "StandardLdap"
}
```

Para OpenLDAP con StartTLS en el puerto 389:

```jsonc
"Ldap": {
  "Server": "ldap.example.org",
  "Security": "StartTls",
  "BaseDn": "dc=example,dc=org",
  "AdminUsername": "cn=axia,ou=services,dc=example,dc=org",
  "AdminPassword": "…"
}
```

Si el certificado del directorio ha sido emitido por una CA interna en la que la máquina no confía, añada
`"TrustedCaCertificatePath": "/path/to/ca.pem"`. La verificación de certificados no se puede desactivar.

Cada ajuste se describe en la [Referencia de configuración](configuration.md#ldap). Lo que debe tener permitido
hacer la cuenta de enlace está en [Producción → La cuenta de enlace](production.md#the-bind-account).

### 6. Indique quiénes son los administradores

La API no se iniciará hasta que algún grupo del directorio, indicado por su DN completo, esté asignado al rol
`Admin`:

```jsonc
"RoleMappings": {
  "GroupDns": {
    "Admin":       "CN=Axia-Admins,OU=Groups,DC=corp,DC=example,DC=com",
    "UserCreator": "CN=Axia-Creators,OU=Groups,DC=corp,DC=example,DC=com",
    "UserEditor":  "CN=Axia-Editors,OU=Groups,DC=corp,DC=example,DC=com",
    "UserDeleter": "CN=Axia-Deleters,OU=Groups,DC=corp,DC=example,DC=com"
  }
}
```

Solo `Admin` es obligatorio. Utilice el DN real del grupo; la API comprueba el formato, no que el grupo
exista. Un DN incorrecto permite que se inicie sin problemas, pero no deja a nadie con permisos para administrarla. Consulte
[Solución de problemas](troubleshooting.md#no-role-mapping-grants-the-admin-role).

En OpenLDAP, incluya también los grupos cuyos miembros administran el propio directorio, de modo que solo un
`Admin` de la aplicación pueda modificarlos (AD los marca por su cuenta):

```jsonc
"DirectoryProtection": { "ProtectedGroups": [ "cn=axia-admins,ou=groups,dc=example,dc=org" ] }
```

### 7. Ejecute la API

```bash
dotnet run --project Nelsar.Axia.Api --launch-profile http
```

El perfil `http` establece `ASPNETCORE_ENVIRONMENT=Development` y escucha en
<http://localhost:5063>. En el primer arranque, la API crea sus tablas en la base de datos, aplica
las migraciones y carga los valores iniciales. Swagger UI está en <http://localhost:5063/swagger> en Development.

El perfil de lanzamiento `https` se ejecuta como **Production**: no carga `appsettings.Development.json`
y no sirve Swagger.

### 8. Ejecute la consola

```bash
npm --prefix frontend run dev
```

Abra <http://localhost:5500>. La consola llama a la API en `http://localhost:5063` de forma predeterminada; la
pantalla de inicio de sesión tiene un campo **Dirección de la API** para cambiarlo. La API admite navegadores en cualquier puerto de
loopback sin configuración. Este campo solo existe en el servidor de desarrollo: la consola de la imagen Docker
siempre llama a la API en su propio origen.

### 9. Inicie sesión

Inicie sesión con una cuenta de su directorio: un identificador (`uid`, `sAMAccountName`), un
`userPrincipalName` o una dirección de correo electrónico, según `Ldap:UserSearchFilter`. Los miembros del
grupo asignado a Admin obtienen el rol Admin. Todos los demás obtienen `User` hasta que se añadan más asignaciones.

## Opción 3: Desde el código fuente, contra el directorio de pruebas local

[`deploy/dev`](https://github.com/Nelsar/Axia/tree/main/deploy/dev) contiene un OpenLDAP para
desarrollo: publicado en `127.0.0.1:389` en LDAP sin cifrar, con las cuentas de demostración del inicio rápido más
un dominio con estructura de Active Directory de unas 1500 cuentas, 2000 equipos y 110 grupos — y un
PostgreSQL en `127.0.0.1:5432` para el propio estado de la API. [Directorio de pruebas local](local-directory.md)
describe qué contiene.

1. Pasos 1–3 de la opción 2 (código, archivos de configuración, claves).
2. Inicie el directorio y, junto a él, la base de datos:

   ```bash
   docker compose -f deploy/dev/docker-compose.ldap.yml up -d --wait
   ```

   En Linux, si su usuario no está en el grupo `docker`, anteponga `sudo`. El primer arranque
   carga todos los datos y tarda unos 40 segundos; `--wait` finaliza cuando termina.

3. En `appsettings.Development.json`, apunte la API hacia él:

   ```jsonc
   "Ldap": {
     "Server": "localhost",
     "Port": 389,
     "Security": "None",
     "BaseDn": "dc=example,dc=org",
     "AdminUsername": "cn=admin,dc=example,dc=org",
     "AdminPassword": "adminpassword",
     "UserSearchFilter": "(&(objectClass=person)(|(uid={0})(sAMAccountName={0})(userPrincipalName={0})(mail={0})))",
     "ProviderType": "StandardLdap"
   },
   "RoleMappings": {
     "GroupDns": {
       "Admin":       "cn=axia-admins,ou=groups,dc=example,dc=org",
       "UserCreator": "cn=axia-creators,ou=groups,dc=example,dc=org",
       "UserEditor":  "cn=axia-editors,ou=groups,dc=example,dc=org",
       "UserDeleter": "cn=axia-deleters,ou=groups,dc=example,dc=org"
     }
   },
   "DirectoryProtection": {
     "ProtectedGroups": [ "cn=axia-admins,ou=groups,dc=example,dc=org" ]
   }
   ```

   `Security: None` es LDAP sin cifrar. Aquí es aceptable solo porque el directorio está en la
   misma máquina; la API registra una advertencia al respecto en cada conexión.

4. Pasos 7–8 de la opción 2. Inicie sesión como `admin.demo` / `Axia-Demo-1`.

## Comprobación de que funciona

- `http://localhost:5063/swagger` carga (solo en Development).
- `POST /api/v1/auth/login` con una cuenta del directorio responde `200` con un token:

  ```bash
  curl -s -X POST http://localhost:5063/api/v1/auth/login \
       -H 'Content-Type: application/json' \
       -d '{"email":"admin.demo","password":"Axia-Demo-1"}'
  ```

  El campo se llama `email`, pero acepta cualquier identificador que coincida con el filtro de búsqueda.
- El panel de control de la consola muestra el nombre con el que ha iniciado sesión y su rol.

Si la API se detiene al arrancar, la última línea del log indica el ajuste responsable. Consulte
[Solución de problemas](troubleshooting.md).
