---
title: Referencia de configuración
parent: Español
nav_order: 6
lang: es
description: >-
  Cada ajuste de Nelsar.Axia, su valor predeterminado y con qué rechaza iniciarse la API.
---

# Referencia de configuración

Cada ajuste que lee la API, su valor predeterminado y qué rechaza.

## Cómo se lee la configuración

Configuración estándar de ASP.NET Core, en este orden, prevaleciendo las fuentes posteriores:

1. `Nelsar.Axia.Api/appsettings.json`
2. `Nelsar.Axia.Api/appsettings.{Environment}.json`, p. ej. `appsettings.Development.json`
3. El archivo indicado mediante `--SettingsFile <path>`, cuando la API se inicia con él
4. Variables de entorno
5. Argumentos de línea de comandos

Ninguno de los dos archivos JSON está en el repositorio; cópielos desde los archivos `.example`
situados junto a ellos. Los archivos admiten comentarios `//`.

**`--SettingsFile`** mantiene los ajustes fuera de la carpeta de los binarios, que es lo que necesita
una copia instalada: el [Instalador de Windows](installation-windows.md) inicia su servicio con
`--SettingsFile "%ProgramData%\Nelsar.Axia\appsettings.json"`. Si se indica un archivo y no existe,
el arranque se detiene. `Nelsar.Axia.Api init-settings <path> [Section:Key=value]…` crea uno
—nuevas claves `Jwt:Key` y `Encryption:Key`, SQLite, la base de datos y los logs junto al archivo,
puerto 8080— o actualiza uno existente: añade lo que falta, escribe los ajustes indicados y deja
todo lo demás, sobre todo las claves, tal como estaba. No conserva los comentarios `//` cuando
reescribe un archivo. `copy-database` también acepta `--SettingsFile`.

**Las variables de entorno** utilizan un doble guion bajo por cada nivel de anidamiento y un índice
para los elementos de un array:

```bash
Ldap__Server=dc01.corp.example.com
RoleMappings__GroupDns__Admin="CN=Axia-Admins,OU=Groups,DC=corp,DC=example,DC=com"
Cors__AllowedOrigins__0=https://axia.example.com
DirectoryProtection__ProtectedGroups__0="cn=axia-admins,ou=groups,dc=example,dc=org"
```

**El nombre del entorno** proviene de `ASPNETCORE_ENVIRONMENT` (`Production` por defecto). Decide si
se lee `appsettings.Development.json`, si se sirve Swagger (solo en Development) y si se envía HSTS
(en todos los entornos salvo Development).

**Una imagen de contenedor nunca contiene `appsettings.json`.** `.dockerignore` deja fuera de la
imagen este archivo, la base de datos y los logs, de modo que los secretos que contienen no puedan
viajar con ella. Configure un contenedor mediante el entorno o un archivo montado.

**Los ajustes se comprueban al arrancar.** La mayoría de los errores detienen la API antes de que
acepte ninguna petición, con una línea de log que indica el ajuste y la solución. Consulte
[Qué detiene el arranque](#qué-detiene-el-arranque).

## Índice rápido

| Sección | Obligatorio | Propósito |
| --- | --- | --- |
| [`Jwt`](#jwt) | **sí** (`Key`) | Firma de tokens |
| [`Encryption`](#encryption) | **sí** (`Key`) | Cifrado de contraseñas de enlace almacenadas |
| [`Ldap`](#ldap) | **sí** en la práctica | El directorio predeterminado |
| [`RoleMappings`](#rolemappings) | **sí** (`GroupDns:Admin`) | Qué grupos obtienen qué rol |
| [`DirectoryProtection`](#directoryprotection) | en OpenLDAP | Grupos que solo un Admin puede modificar |
| [`Database`](#database-y-connectionstrings) | **sí** (`Provider`) | Qué base de datos |
| [`ConnectionStrings`](#database-y-connectionstrings) | **sí** con PostgreSQL | Dónde está |
| [`Auth`](#auth) | no | Autorregistro |
| [`Cors`](#cors) | cuando la consola no está en localhost | Qué sitios web pueden llamar a la API |
| [`ReverseProxy`](#reverseproxy) | detrás de un proxy | De qué `X-Forwarded-*` fiarse |
| [`Https`](#https) | cuando la API aloja el certificado | Redirección HTTP → HTTPS |
| [`Console`](#console) | no | Servir la consola desde la propia API |
| [`Observability`](#observability) | no | Destinos de logs (sinks) e identificadores de correlación |
| [`Serilog`](#serilog) | no | Niveles de log |

## `Jwt`

| Clave | Predeterminado | Descripción |
| --- | --- | --- |
| `Jwt:Key` | ninguno, **obligatorio** | Clave de firma HMAC-SHA256 para tokens portadores (bearer). Al menos 32 bytes (UTF-8). Genérela con `openssl rand -base64 48`. |
| `Jwt:Issuer` | `Nelsar.Axia.Api` | Se escribe en cada token y se exige a su vuelta. |
| `Jwt:Audience` | `Nelsar.Axia.Api` | Igual, para la notificación (claim) de audiencia. |
| `Jwt:ExpiresInMinutes` | `60` | Duración del token. Los tokens no se pueden revocar, así que este es el tiempo que un token robado sigue siendo utilizable. Desactivar la cuenta en el directorio cierra su sesión antes, en un plazo de 30 segundos (consulte [Control de acceso](access-control.md#sesiones-y-tokens)). |

Rechazado al arrancar: clave ausente, una clave que contenga `CHANGE_ME` (el marcador publicado), una
clave de menos de 32 bytes, un `Issuer` o `Audience` vacío, o una duración inferior a un minuto.

Cambiar la clave cierra la sesión de todos: los tokens existentes dejan de validarse.

## `Encryption`

| Clave | Predeterminado | Descripción |
| --- | --- | --- |
| `Encryption:Key` | ninguno, **obligatorio** | Base64 de una clave AES de 16, 24 o 32 bytes. Se usa con AES-GCM para cifrar las contraseñas de enlace de los directorios almacenados en la base de datos. Genérela con `openssl rand -base64 32`. |

Rechazado al arrancar: ausente, marcador `CHANGE_ME`, no es base64 válido o longitud incorrecta.

No existe procedimiento de rotación. Con una clave distinta, todas las contraseñas de enlace
almacenadas se vuelven ilegibles; los directorios afectados lo notifican (en lugar de provocar un
fallo crítico) hasta que cada contraseña se vuelva a introducir.

## `Ldap`

El directorio predeterminado, utilizado por toda petición que no indique otro.

| Clave | Predeterminado | Descripción |
| --- | --- | --- |
| `Ldap:Server` | vacío | Nombre de host o dirección. Para LDAPS y StartTLS debe coincidir con un nombre en el certificado del servidor. Vacío significa que no hay directorio predeterminado (todos los directorios proceden de la base de datos); iniciar sesión sin un directorio responde entonces con `502` «no server configured». |
| `Ldap:Security` | `Ldaps` | `Ldaps` (TLS desde el primer byte), `StartTls` (conexión sin cifrar promovida a TLS; falla en lugar de continuar sin cifrar) o `None` (LDAP sin cifrar; cada contraseña viaja legible por la red; se registra como advertencia en cada conexión). |
| `Ldap:Port` | `636` para `Ldaps`; `389` para `StartTls`/`None` | Déjelo sin establecer para el puerto estándar. Un puerto que contradiga el modo detiene el arranque (LDAPS en 389, StartTLS/None en 636). Se aceptan `3268`/`3269` (Global Catalog), pero son de **solo lectura**: se rechaza cualquier escritura. |
| `Ldap:TrustedCaCertificatePath` | vacío | Archivo PEM o DER con una CA (o el propio certificado de un servidor autofirmado) en la que confiar además del almacén del sistema operativo. Se aplica a todos los directorios `StandardLdap`, incluidos los de la base de datos. El nombre del host se sigue comprobando; la verificación no puede desactivarse. Un archivo ilegible detiene el arranque. |
| `Ldap:BaseDn` | vacío | Donde comienzan las búsquedas. También donde **se crean las cuentas nuevas** (consulte [Directorios](directories.md#qué-escribe-la-aplicación)). |
| `Ldap:AdminUsername` | vacío | La cuenta de enlace: un DN (`cn=admin,dc=example,dc=org`) o, para AD, un UPN (`svc-axia@corp.example.com`). Todas las operaciones se realizan con ella. Nunca se puede modificar a través de la aplicación; esa protección la reconoce por su DN o por sus atributos de inicio de sesión, así que evite la forma `DOMAIN\name`, que AD acepta pero la protección no puede emparejar. |
| `Ldap:AdminPassword` | vacío | Su contraseña. Manténgala fuera de los archivos en producción: `Ldap__AdminPassword`. |
| `Ldap:UserSearchFilter` | `(&(objectClass=person)(\|(uid={0})(sAMAccountName={0})(userPrincipalName={0})(mail={0})))` | Cómo se busca primero un identificador de inicio de sesión introducido al autenticarse. `{0}` se sustituye por el identificador escapado. El valor predeterminado cubre OpenLDAP (`uid`), AD (`sAMAccountName`, `userPrincipalName`) y correo electrónico. Cuando no encuentra nada, la API también prueba `mail`, `userPrincipalName`, `sAMAccountName` y `uid` por separado (consulte [Directorios](directories.md#cuentas)), por lo que restringir este filtro no impide por sí solo que la gente inicie sesión con ellos. |
| `Ldap:ProviderType` | `StandardLdap` | `StandardLdap` (cualquier SO, cualquier directorio LDAP v3) o `ActiveDirectory` (solo Windows; rechazado al arrancar en otros sistemas; sin gestión de grupos). |
| `Ldap:UserSearchPageSize` | `500` | Tamaño de página para listados de todo el directorio (resultados paginados RFC 2696). Manténgalo igual o por debajo del límite propio del servidor (AD: `MaxPageSize`, 1000 por defecto). |
| `Ldap:ConnectTimeoutSeconds` | `10` | Cuánto tiempo esperar a que un directorio acepte una conexión, incluido el intercambio TLS. De 1 a 300; cualquier otro valor detiene el arranque. Se aplica a todos los directorios, incluidos los de la base de datos; una sección `Ldap:Providers:{id}` puede fijar el suyo propio. |
| `Ldap:OperationTimeoutSeconds` | `30` | Cuánto tiempo esperar a que un directorio responda a cualquier operación —un enlace, una página de una búsqueda, una escritura— y el límite de tiempo que cada búsqueda entrega al servidor. De 1 a 300. Mismo alcance que el anterior. Un directorio que no responde a tiempo se notifica como no disponible (`502`). |

### `Ldap:Providers:{id}`

Directorios adicionales declarados en la configuración en lugar de en la base de datos, seleccionados
mediante `X-LDAP-Provider-Id: {id}`. Cada uno acepta las mismas claves que `Ldap`, además de:

| Clave | Descripción |
| --- | --- |
| `Ldap:Providers:{id}:Servers` | Hosts separados por comas que se prueban en orden (conmutación por error / failover). Si falta, recurre a `Server`. |

Estos solo se comprueban cuando una petición nombra alguno; si uno está mal configurado, se notifica
en ese momento y no al arrancar. El selector de directorios de la consola solo enumera los
directorios almacenados en la base de datos.

## `RoleMappings`

| Clave | Predeterminado | Descripción |
| --- | --- | --- |
| `RoleMappings:GroupDns:{Role}` | ninguno; **`Admin` obligatorio** | DN completo del grupo del directorio cuyos miembros obtienen `{Role}`. Roles: `Admin`, `UserCreator`, `UserEditor`, `UserDeleter`. |
| `RoleMappings:AllowMappingsByName` | `false` | Si cuentan las asignaciones antiguas que nombran un grupo solo por su CN. **Déjelo desactivado**: una asignación así coincide con todos los grupos de ese nombre en cualquier lugar del directorio. |

En cada arranque:

- **Base de datos recién creada**: se crea una asignación global por cada entrada en `GroupDns`.
- **Base de datos existente**: cualquier asignación global aún escrita por nombre para un rol aquí
  listado se convierte al DN indicado, **una sola vez**, y se guarda. Cambiar `GroupDns` más adelante
  no mueve una asignación que ya sea un DN; edítela en *Asignaciones de roles* (*Role mappings*) o
  mediante la API.
- Se registra un error por cada asignación aún escrita por nombre, en cada arranque.
- **Se rechaza el arranque** si ninguna asignación concede Admin por DN (salvo que
  `AllowMappingsByName` esté activado).

Rechazado al arrancar: un nombre de rol desconocido o un valor que no sea un DN bien formado.

La API comprueba que cada valor sea un DN bien formado, no que el grupo exista. Un DN erróneo
arranca sin problemas y no concede el rol a nadie.

## `DirectoryProtection`

| Clave | Predeterminado | Descripción |
| --- | --- | --- |
| `DirectoryProtection:ProtectedGroups` | `[]` | DNs de grupos que, junto con sus miembros, solo puede modificar quien realiza la llamada si posee **todos** los permisos. |

Active Directory, tanto el de Windows como el de Samba, no necesita nada aquí: la aplicación reconoce
sus grupos protegidos por su SID —Domain Admins, Enterprise Admins, Administrators y el resto— y
los protege tanto a ellos como a sus miembros, por muy anidados que estén. OpenLDAP no marca nada,
así que enumere los grupos que convierten a alguien en administrador del directorio y el grupo
asignado a Admin.

## `Database` y `ConnectionStrings`

Dónde guarda la API lo que no está en el directorio: los directorios a los que se conecta,
asignaciones de roles, permisos de rol, límites de tasa y el registro de auditoría.

| Clave | Predeterminado | Descripción |
| --- | --- | --- |
| `Database:Provider` | ninguno, **obligatorio** | `PostgreSql` o `Sqlite`, sin distinguir mayúsculas/minúsculas. |
| `ConnectionStrings:DefaultConnection` | **obligatorio** con `PostgreSql`; `Data Source=nelsar-axia.db` con `Sqlite` | La cadena de conexión, en el formato que acepta el controlador del proveedor. |

**PostgreSQL** es la base de datos para un despliegue. Funciona cualquier versión de PostgreSQL con
soporte; el inicio rápido y CI usan la 17. La cuenta necesita poder crear tablas en su base de datos
en el primer arranque y siempre que una actualización traiga una migración:

```bash
Database__Provider=PostgreSql
ConnectionStrings__DefaultConnection="Host=db.internal;Database=nelsar_axia;Username=nelsar_axia;Password=…;SSL Mode=VerifyFull"
```

Use `SSL Mode=VerifyFull` siempre que el servidor esté en otro host. El cifrado GSS está desactivado
salvo que la cadena de conexión lo indique (`GSS Encryption Mode=Prefer`): la imagen de la API no
incluye ninguna biblioteca de Kerberos y, de lo contrario, el controlador buscaría una en cada
conexión nueva.

**SQLite** lo guarda todo en un único archivo y no necesita servidor. Las pruebas unitarias se
ejecutan sobre él, y sigue siendo una opción para una única instancia pequeña o para ejecutar la API
desde el código fuente sin un servidor de base de datos. Las rutas relativas lo son respecto al
directorio de trabajo:

```bash
Database__Provider=Sqlite
ConnectionStrings__DefaultConnection="Data Source=/data/nelsar-axia.db"
```

No hay proveedor predeterminado. Las versiones anteriores a la 0.3 usaban SQLite sin que se les
indicara, por lo que una configuración escrita para una de ellas indica un archivo SQLite y ningún
proveedor. En lugar de adivinar, la API se detiene y lo indica: establezca `Sqlite` para continuar
con ese archivo, o cópielo primero a PostgreSQL — consulte
[Migrar a otra base de datos](operations.md#migrar-a-otra-base-de-datos).

Las migraciones se aplican automáticamente al arrancar, cada base de datos desde su propio conjunto.

## `Auth`

| Clave | Predeterminado | Descripción |
| --- | --- | --- |
| `Auth:AllowSelfRegistration` | `false` | Si `POST /api/v1/auth/register` crea una cuenta en el directorio para quien llama sin autenticarse. Desactivado, y conviene dejarlo así: solo el limitador de tasa se interpone delante. Los administradores crean cuentas con `POST /api/v1/users`. |

## `Cors`

Qué sitios web pueden llamar a la API desde un navegador.

| Clave | Predeterminado | Descripción |
| --- | --- | --- |
| `Cors:AllowedOrigins` | `[]` | Orígenes puros: `https://host[:port]`, sin ruta, sin barra final, sin comodín. **Vacío significa solo loopback** (`localhost`, `127.0.0.1`, cualquier puerto). Indicar cualquier origen sustituye el valor predeterminado de loopback; enumere ambos si necesita los dos. |
| `Cors:AllowAnyOrigin` | `false` | Admitir cualquier sitio web. `*` en la lista se rechaza; este interruptor es la única vía, para que sea una decisión deliberada. |

Rechazado al arrancar: una entrada con ruta, barra final, comodín o vacía.

CORS decide qué páginas web pueden leer una respuesta en un navegador. No es un control de red y no
hace nada frente a clientes que no sean navegadores.

Cuando la consola se sirve desde el mismo origen que la API, como en el nginx del inicio rápido,
CORS no interviene en absoluto.

## `ReverseProxy`

| Clave | Predeterminado | Descripción |
| --- | --- | --- |
| `ReverseProxy:KnownProxies` | `[]` | Direcciones IP de proxy cuyos `X-Forwarded-For` y `X-Forwarded-Proto` son de confianza. |
| `ReverseProxy:KnownNetworks` | `[]` | Lo mismo, como rangos CIDR (`10.0.0.0/8`). |

Hasta que se indique el proxy, toda petición parece llegar desde la dirección del proxy: un único
cupo de límite de tasa compartido por todos y la dirección del proxy en el registro de auditoría.
Indicar una dirección que no sea realmente su proxy permite a quienes llaman elegir su propio cupo de
límite de tasa.

## `Https`

| Clave | Predeterminado | Descripción |
| --- | --- | --- |
| `Https:RedirectToHttps` | `false` | Redirigir HTTP sin cifrar a HTTPS. Déjelo desactivado detrás de un proxy que termine TLS, el cual habla HTTP con la API y sería redirigido hacia sí mismo. Actívelo cuando la API aloje el certificado. |

HSTS se envía fuera de Development en cualquier caso.

La API escucha donde se le indique a ASP.NET Core: `ASPNETCORE_URLS` o `ASPNETCORE_HTTP_PORTS` (la
imagen de contenedor usa el puerto `8080` por defecto), o el perfil de inicio en desarrollo
(`5063`).

## `Console`

| Clave | Predeterminado | Descripción |
| --- | --- | --- |
| `Console:Path` | sin establecer | La carpeta que contiene la consola compilada (`index.html` y `assets/`). Las rutas relativas lo son respecto a la carpeta donde están los binarios de la API. |

Si no se establece, la API sirve la consola cuando hay una carpeta `wwwroot` con un `index.html` junto
a sus binarios, y solo la API cuando no la hay —la imagen de contenedor y una copia de desarrollo no
la tienen, y nada cambia para ellas. Si se establece, la carpeta debe contener la consola, o el
arranque se detiene.

Servir la consola desde la API convierte a un proceso en un puerto en toda la aplicación, sin nginx
—para un paquete instalado o un servicio de Windows. Los archivos de la consola reciben las cabeceras
que envía el nginx de la imagen de la consola (su `Content-Security-Policy`,
`Cross-Origin-Opener-Policy`, `Permissions-Policy` y el resto); todo lo que está bajo `/api/`
conserva las propias de la API. Los archivos bajo `/assets/` llevan nombres derivados de su
contenido y pueden almacenarse en caché indefinidamente; `index.html` se revalida en cada carga, de
modo que una actualización llega a los navegadores de inmediato.

La consola debe compilarse para llamar a la API en su propio origen y luego publicarse junto con la
API:

```bash
cd frontend && VITE_API_SAME_ORIGIN=true npm run build && cd ..
dotnet publish Nelsar.Axia.Api -c Release -o publish -p:AxiaConsoleDist=../frontend/dist
```

`publish/wwwroot` contiene entonces la consola.

Iniciada como servicio de Windows o unidad de systemd, la API informa al gestor de servicios. Como
servicio de Windows, su directorio de trabajo es la carpeta de sus binarios, por lo que las rutas
relativas en la configuración —`Observability:File:Path`, una base de datos SQLite— se toman desde
ahí, no desde `System32`.

## `Observability`

| Clave | Predeterminado | Descripción |
| --- | --- | --- |
| `Observability:ApplicationName` | `Nelsar.Axia.Api` | Adjunto a cada evento de log. |
| `Observability:Console:Enabled` | `true` | Registrar en stdout. |
| `Observability:Console:Json` | `true` | JSON compacto (para recolectores). `false` produce líneas legibles, con los caracteres de control en los valores escritos como secuencias de escape (`\n`, `\u001b`) para que un valor no pueda iniciar una línea; el ejemplo de Development utiliza esto. |
| `Observability:File:Enabled` | `true` | Destino de archivo rotativo, JSON compacto, un archivo por día. |
| `Observability:File:Path` | `logs/axia-.json` | Patrón de nombre de archivo; la fecha va antes de la extensión. Móntelo en un contenedor. |
| `Observability:File:RetainedFileCountLimit` | `14` | Días de archivos conservados. |
| `Observability:File:FileSizeLimitBytes` | `134217728` (128 MB) | Límite por archivo; rota a un archivo nuevo al alcanzarse. |
| `Observability:Logstash:Enabled` | `false` | Enviar a la entrada HTTP de Logstash. |
| `Observability:Logstash:Uri` | ninguno | p. ej. `http://logstash:8080`. |
| `Observability:Logstash:QueueLimitBytes` | `33554432` (32 MB) | Búfer en memoria; se descartan los eventos más antiguos antes que bloquear la API. |
| `Observability:Logstash:BatchSizeLimitBytes` | `5242880` (5 MB) | Por petición. |
| `Observability:Logstash:BatchPostingLimit` | `1000` | Eventos por petición. |
| `Observability:Logstash:PeriodSeconds` | `2` | Intervalo de volcado. |
| `Observability:Loki:Enabled` | `false` | Enviar a Grafana Loki. |
| `Observability:Loki:Uri` | ninguno | URI base, p. ej. `http://loki:3100`; se añade `/loki/api/v1/push`. |
| `Observability:Loki:Labels` | `{}` | Etiquetas estáticas. Manténgalas pocas y de baja cardinalidad. |
| `Observability:Loki:Username` / `Password` / `Tenant` | ninguno | Para un Loki detrás de una pasarela. Proporcione la contraseña a través del entorno. |
| `Observability:Correlation:HeaderName` | `X-Correlation-ID` | Cabecera de petición leída para un identificador de correlación entrante y cabecera de respuesta en la que se devuelve. |

Puede haber más de un destino activado. Mantener el destino de archivo junto con un transportador
garantiza que el log sobreviva si el transportador está caído.

## `Serilog`

De aquí solo se leen los niveles de log; los destinos se eligen en `Observability`.

```jsonc
"Serilog": {
  "MinimumLevel": {
    "Default": "Information",
    "Override": {
      "Microsoft.AspNetCore": "Warning",
      "Microsoft.EntityFrameworkCore.Database.Command": "Warning",
      "System.Net.Http.HttpClient": "Warning"
    }
  }
}
```

Las tres anulaciones son también los valores predeterminados integrados. El SQL de EF Core se mantiene
en Warning porque los DN de enlace del directorio y la columna de secretos cifrados pasan por esas
sentencias.

## Claves sin usar

`LdapBootstrap:EncryptedBindPasswordExample` en el ejemplo de Development no lo lee nada.
`AllowedHosts` es el filtrado de hosts de ASP.NET Core (`*` por defecto).

## Ajustes almacenados en la base de datos

Parte de la configuración reside en la base de datos y se modifica a través de la API o la consola,
sin reiniciar:

| Qué | Dónde | Cuándo se aplica |
| --- | --- | --- |
| Directorios adicionales | `/api/v1/providers` | en un plazo de 30 s (caché de resolución) |
| Asignaciones de roles | `/api/v1/role-mappings` | en un plazo de 30 s (caché de permisos) |
| Qué puede hacer cada rol | `/api/v1/roles` | en un plazo de 30 s |
| Límites de tasa | `/api/v1/rate-limit-settings` | en un plazo de 30 s, al comenzar nuevas ventanas |

## Qué detiene el arranque

| Mensaje de log (abreviado) | Solución |
| --- | --- |
| `Jwt:Key is not set` / `…still the placeholder…` / `…shorter than 32 bytes…` | Genere una: `openssl rand -base64 48`. |
| `Encryption:Key is not set` / `…not valid base64` / `…decodes to N bytes…` | Genere una: `openssl rand -base64 32`. |
| `Database:Provider is not set` | `PostgreSql` con una cadena de conexión, o `Sqlite` para conservar una base de datos de la versión 0.2 o anterior. Consulte [Database](#database-y-connectionstrings). |
| `Database:Provider is PostgreSql, and ConnectionStrings:DefaultConnection is not set` | Indique el servidor. |
| `Ldap:Security is Ldaps … and Ldap:Port is 389…` | Use 636, o `Security: StartTls`, o (con conocimiento de causa) `None`. |
| `Ldap:ProviderType is ActiveDirectory, which cannot use StartTls` | Use `Ldaps`, o `StandardLdap`. |
| `ActiveDirectory … Windows` | Use `StandardLdap` en Linux/macOS. |
| `RoleMappings:GroupDns names the role 'X', which does not exist` | Los roles son `Admin`, `UserCreator`, `UserEditor`, `UserDeleter`. |
| `RoleMappings:GroupDns:X is '…', which is not a distinguished name` | Indique el DN completo. |
| `No role mapping grants the Admin role by distinguished name…` | Establezca `RoleMappings:GroupDns:Admin`. |
| una entrada de `Cors:AllowedOrigins` entrecomillada con su forma corregida | Use un origen puro. |
| un problema con `TrustedCaCertificatePath` | Apúntelo a un archivo PEM/DER legible. |
| `Console:Path is '…', and '…' has no index.html` | Apúntelo a la consola compilada (`frontend/dist`), o elimínelo para servir solo la API. |

[Solución de problemas](troubleshooting.md) incluye más casos, incluidos los fallos posteriores al
arranque.
