---
title: Desarrollo
parent: Español
nav_order: 13
lang: es
description: >-
  Arquitectura de Nelsar.Axia, compilación, pruebas y las convenciones que las pruebas hacen
  cumplir.
---

# Desarrollo

Cómo está organizado el código, cómo compilarlo y probarlo, y las convenciones que debe cumplir
cualquier cambio. [CONTRIBUTING.md](https://github.com/Nelsar/Axia/blob/main/CONTRIBUTING.md) es
la versión resumida para pull requests.

## Configuración inicial

```bash
dotnet restore
npm --prefix frontend ci
cp Nelsar.Axia.Api/appsettings.json.example Nelsar.Axia.Api/appsettings.json
cp Nelsar.Axia.Api/appsettings.Development.json.example Nelsar.Axia.Api/appsettings.Development.json
docker compose -f deploy/dev/docker-compose.ldap.yml up -d --wait
```

Después, configure la API para el directorio local como se indica en
[Instalación, opción 3](installation.md#opción-3-desde-el-código-fuente-contra-el-directorio-de-pruebas-local),
y ejecute:

```bash
dotnet run --project Nelsar.Axia.Api --launch-profile http     # API en :5063, Swagger en /swagger
npm --prefix frontend run dev                                   # consola en :5500
```

`.claude/launch.json` describe el servidor de desarrollo de la consola para las herramientas que lo leen.

## Arquitectura

```
Api ──► Application ──► Domain
 │           ▲
 └──► Infrastructure ──┘        (todos usan Contracts)
```

| Proyecto | Contiene | Puede depender de |
| --- | --- | --- |
| `Nelsar.Axia.Domain` | Entidades (`RoleMapping`, `Provider`, …), objetos de valor (`DistinguishedName`, `Email`, `EncryptedSecret`), el catálogo de permisos, servicios puros (`UserPatternGenerator`) | nada |
| `Nelsar.Axia.Contracts` | DTOs, tipos de petición/respuesta, interfaces de módulo (`IUsersModule`, …), excepciones que cruzan capas | nada |
| `Nelsar.Axia.Application` | Casos de uso como comandos y consultas de MediatR, validadores, los comportamientos de la canalización (pipeline behaviours), resolución de permisos y roles, `PrivilegeGuard` | Domain, Contracts |
| `Nelsar.Axia.Infrastructure` | Proveedores LDAP, `DefaultLdapProviderFactory`, `AppDbContext` de EF Core y `AxiaDatabase`, cifrado AES-GCM, emisión de JWT, el worker de trabajos masivos | Application, Domain, Contracts |
| `Nelsar.Axia.Migrations.PostgreSql`, `.Sqlite` | Migraciones de cada base de datos; consulte [Migraciones de base de datos](#migraciones-de-base-de-datos) | Infrastructure |
| `Nelsar.Axia.Api` | Controladores, middleware (id de correlación, cabecera de proveedor, manejador de excepciones), CORS, limitación de tasa, configuración de Serilog, arranque | todos |

`LayerBoundaryTests` hace cumplir estas reglas.

### El recorrido de una petición

```
HTTP ─► CorrelationIdMiddleware ─► CORS ─► limitador de tasa ─► autenticación JWT ─► ProviderHeaderMiddleware
     ─► controlador ([Authorize(Policy = permission)]) ─► módulo (IUsersModule …) ─► MediatR
     ─► LoggingBehaviour ─► AuditBehaviour ─► AuthorizationBehaviour ─► ValidationBehaviour
     ─► manejador ─► PrivilegeGuard (para escrituras en cuentas/grupos) ─► ILdapService ─► proveedor ─► directorio
```

- **La autorización** se comprueba dos veces a propósito: la política del controlador y
  `AuthorizationBehaviour` a partir de `IRequirePermission.RequiredPermission` de la petición. La
  segunda es la que cuenta; también cubre peticiones que no llegan por HTTP (tareas masivas en
  cola, ejecutadas como la persona que las puso en cola).
- **La auditoría** se sitúa fuera de la autorización, de modo que los intentos rechazados quedan
  registrados. Los comandos se adhieren con `IAuditedCommand`; una prueba exige que todo comando lo haga.
- **Los errores** son excepciones de dominio (`DomainValidationException` → 400,
  `DomainNotFoundException` → 404, `DomainConflictException` → 409,
  `PermissionDeniedException` → 403, `DirectoryUnavailableException` → 502,
  `FeatureNotImplementedException` → 501), mapeadas de forma centralizada por
  `GlobalExceptionHandler`. Los controladores no capturan excepciones.

### Acceso al directorio

`ILdapService` (Application) → `ILdapProviderFactory` elige el proveedor para la petición (cabecera,
sesión, caché) → `StandardLdapProvider` (Novell) o `ActiveDirectoryProvider`
(System.DirectoryServices). Todo lo específico del directorio reside en los proveedores: filtros,
escape de caracteres, nombres de atributos, modo de escritura de contraseñas, paginación.

### Frontend

React 19 + TypeScript (estricto) + Vite. Lógica en hooks, marcado en componentes de presentación,
conexión en contenedores. Los DTOs en `src/api/dto.ts` replican a mano `Nelsar.Axia.Contracts`.
Detalles: [frontend/README.md](https://github.com/Nelsar/Axia/blob/main/frontend/README.md).

## Compilación y pruebas

Lo que ejecuta CI:

```bash
dotnet build Nelsar.Axia.sln -warnaserror
dotnet test
npm --prefix frontend run build      # comprobación de tipos + compilación de producción
```

La compilación debe estar libre de advertencias. CI también ejecuta el inicio rápido con Docker de
principio a fin, CodeQL, y falla si hay dependencias con avisos de seguridad de gravedad alta conocidos.

Las pruebas (xUnit, ~780) cubren, más allá de las pruebas unitarias:

| Área | Ejemplos |
| --- | --- |
| Arquitectura | `LayerBoundaryTests` |
| Autorización de cada caso de uso | `PermissionAuthorizationTests`, `UseCaseAuthorizationTests`, `BulkPermissionTests`, `PrivilegeGuardTests` |
| Aislamiento de directorios | `MultiDomainIntegrationTests`, `SelectableProvidersTests`, `DefaultLdapProviderFactoryTests` |
| Ajustes de seguridad | `DeploymentHardeningTests`, `CorsPolicyTests`, `ReverseProxyOptionsTests`, `DirectoryTlsTests`, `JwtSettingsTests` |
| Qué llega a los logs | `LogMaskingTests`, `ObservabilityTests`, `SecretAndFilterTests` |
| Comportamiento HTTP | `*ControllerIntegrationTests` (mediante `ApiTestFactory`, entorno `Testing`) |
| Traducciones | `ResourceMessageTests` |
| Bases de datos: el ajuste de proveedor, las migraciones de cada una, el cambio entre ellas | `DatabaseTests` (SQLite), `PostgreSqlTests` (un servidor real; se omite salvo que `AXIA_TEST_POSTGRES` indique uno, como hace CI) |
| Active Directory frente a uno real: cuentas y grupos creados como propios de AD, inicio de sesión, directiva de contraseñas, protección sin `adminCount` | `SambaAdTests` (el DC de Samba en `deploy/dev/samba`; se omite salvo que `AXIA_TEST_SAMBA` lo indique, como hace CI), `ProtectedSecurityIdentifiersTests` |

Para ejecutar las pruebas de PostgreSQL en local, contra el servidor de `deploy/dev` o cualquier otro
en el que la cuenta pueda crear bases de datos:

```bash
AXIA_TEST_POSTGRES="Host=localhost;Username=nelsar_axia;Password=nelsar-axia-dev;Database=nelsar_axia" dotnet test --filter PostgreSqlTests
```

Y las pruebas de Samba, contra el controlador de dominio de `deploy/dev` (consulte
[Directorio de pruebas local](local-directory.md#samba-ad)), mediante `127.0.0.1` en lugar de
`localhost`, que puede resolver primero a `::1`:

```bash
AXIA_TEST_SAMBA=127.0.0.1:1636 AXIA_TEST_SAMBA_CA=samba-ca.crt dotnet test --filter SambaAdTests
```

Las pruebas de integración leen `Nelsar.Axia.Api/appsettings.json` si está presente. Una prueba espera
que `Ldap:Server` no esté configurado; consulte [Solución de problemas → Pruebas](troubleshooting.md#tests).

No hay pruebas contra un directorio real; LDAP se simula en el límite del proveedor. El
[directorio de pruebas local](local-directory.md) sirve para pruebas manuales y exploratorias.

### El instalador de Windows

`deploy/windows` compila el MSI descrito en [Instalador de Windows](installation-windows.md), con
[WiX 5](https://docs.firegiant.com/wix/), que `dotnet build` descarga. Solo en Windows, y no forma
parte de `Nelsar.Axia.sln`. Desde la raíz del repositorio, para `x64` o `arm64`:

```powershell
cd frontend; $env:VITE_API_SAME_ORIGIN = "true"; npm ci; npm run build; cd ..
dotnet publish Nelsar.Axia.Api -c Release -r win-x64 --self-contained -p:AxiaConsoleDist=../frontend/dist -o artifacts/publish/win-x64
dotnet build deploy/windows/Nelsar.Axia.Installer.wixproj -c Release -p:Platform=x64 -p:AxiaPublishDir=artifacts/publish/win-x64 -o artifacts/msi
```

El resultado es `artifacts/msi/Nelsar.Axia-<version>-x64.msi`, con la versión tomada de
`Directory.Build.props`. La compilación se detiene si falta la plataforma, la publicación o la consola
en ella.

Lo que el paquete hace en la máquina se comprueba con `deploy/windows/test-install.ps1`, que el flujo
de trabajo *Installers* ejecuta en cada pull request que toca la API o el instalador: instalar con
ajustes, el servicio ejecutándose como `NT SERVICE\NelsarAxia`, la consola y la API respondiendo, el
archivo de ajustes cerrado para todos los demás, una actualización conservando las claves, una
desinstalación conservando los datos. Instala un servicio de verdad, así que ejecútelo por su cuenta
solo en una máquina desechable.

El archivo de ajustes lo escribe la propia API —`Nelsar.Axia.Api init-settings <path>
[Section:Key=value]…`, que el paquete ejecuta como acción personalizada— por lo que lo que escribe se
verifica mediante pruebas unitarias en `SettingsFileTests` en lugar de en WiX.

## Migraciones de base de datos

El modelo —`AppDbContext` y las configuraciones bajo `Persistence/Configurations`— es único, y no
sabe sobre qué base de datos está. Las migraciones son por base de datos, porque una migración es SQL
para un motor concreto: `Nelsar.Axia.Migrations.PostgreSql/Migrations` y
`Nelsar.Axia.Migrations.Sqlite/Migrations`. `AxiaDatabase` elige el conjunto que indica
`Database:Provider`, y la API lo aplica al arrancar.

Un cambio en el modelo necesita una migración **en cada una**, con el mismo nombre. Cada proyecto es su
propio proyecto de inicio, con un `DesignTimeContextFactory` que conoce su base de datos, así que no
hace falta que nada esté ejecutándose:

```bash
dotnet tool install -g dotnet-ef        # una sola vez
dotnet ef migrations add <Name> --project Nelsar.Axia.Migrations.PostgreSql --startup-project Nelsar.Axia.Migrations.PostgreSql
dotnet ef migrations add <Name> --project Nelsar.Axia.Migrations.Sqlite --startup-project Nelsar.Axia.Migrations.Sqlite
```

`EachDatabasesMigrations_DescribeTheModel` falla cuando cualquiera de los dos conjuntos está atrasado
respecto al modelo. Lea lo que se ha generado: ambos diferirán allí donde lo hagan los motores. Las
migraciones de datos escritas como SQL deben escribirse para cada uno.

Una migración que cambia el comportamiento para bases de datos existentes (como hicieron
`RevokeAccidentalDefaultGrants` y `AddProviderSecurity`) necesita una nota de actualización en el README.

### Otra base de datos

`DatabaseProvider` enumera las bases de datos. Para añadir una: su paquete de proveedor de EF Core en
Infrastructure, un valor en el enum y una rama en `AxiaDatabase.UseAxiaDatabase`, un proyecto
`Nelsar.Axia.Migrations.<Name>` creado como los otros dos con su propio `DesignTimeContextFactory`,
referenciado desde la API y copiado en el `Dockerfile`, y su migración inicial. Todo lo que un motor
necesite y otro no deba tener va en `AppDbContext.OnModelCreating`, detrás de `Database.Is…()`, como
hacen la marca de tiempo de auditoría de SQLite y la conversión a UTC de PostgreSQL. `copy-database`
traslada un despliegue existente a ella.

## Añadir elementos

### Un endpoint

1. Un tipo de petición/respuesta en `Contracts` si cruza la frontera.
2. Un comando o consulta en `Application/Features/<Area>`, `internal`, que implemente
   `IRequirePermission` (y `IAuditedCommand` si es un cambio), con un validador de FluentValidation.
3. Un método de módulo en `Application/Modules` y una acción de controlador con
   `[Authorize(Policy = Permissions.X)]`.
4. Pruebas de autorización (rechazado sin sesión iniciada, rechazado sin el permiso, el rechazo no
   lo nombra) y pruebas de comportamiento.
5. Texto visible para el usuario en los recursos `.resx`, en todos los idiomas.
6. El DTO en `frontend/src/api/dto.ts` y un método en `frontend/src/api/index.ts`.
7. Esta documentación: [api.md](api.md) y [features.md](features.md).

### Un permiso

Añádalo a `Domain/Authorization/Permissions.cs` (y `All`), decida sus concesiones predeterminadas en
`DbInitializer.DefaultGrants`, y recuerde que las bases de datos existentes no obtienen nuevas
concesiones predeterminadas automáticamente: necesita una migración o una nota de actualización.
Actualice [access-control.md](access-control.md).

### Un ajuste

Una clase de opciones con un `SectionName`, validación (`IValidateOptions`, `ValidateOnStart`) que
nombre la clave y la solución, el archivo `.example`, y [configuration.md](configuration.md).

### Un idioma

Un archivo `frontend/src/lib/i18n/messages.<code>.ts` (tipado frente al inglés, de modo que si falta
una clave falla `tsc`) y tres archivos `.resx` (`ApplicationMessages`, `ApiMessages`, `DomainMessages`).

## Convenciones

Las que hace cumplir una prueba están en
[CONTRIBUTING.md](https://github.com/Nelsar/Axia/blob/main/CONTRIBUTING.md#conventions-worth-knowing-before-you-write).
El resto, brevemente:

- Nada de texto visible para el usuario en el código; ninguna lógica que compare texto traducido.
- Comentarios y mensajes de commit en inglés; los mensajes de commit dicen por qué.
- Ningún nombre de host, dominio, inicio de sesión o contraseña real en el repositorio, pruebas o
  comentarios. Use `example.com` / `example.org`.
- CSS: solo propiedades lógicas (`margin-inline-start`, no `margin-left`), para idiomas de derecha a
  izquierda.
- Un cambio de comportamiento viene acompañado de una prueba que falle sin él.
