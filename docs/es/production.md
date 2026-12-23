---
title: Despliegue en producción
parent: Español
nav_order: 5
lang: es
description: >-
  Despliegue de Nelsar.Axia para usuarios reales: imagen de contenedor, secretos, proxy inverso y
  TLS, la cuenta de enlace, persistencia, actualizaciones y una lista de comprobación.
---

# Despliegue en producción

Cómo ejecutar Nelsar.Axia para usuarios reales. Lea primero
[SECURITY.md](https://github.com/Nelsar/Axia/blob/main/SECURITY.md), especialmente las limitaciones
conocidas: esta instancia guarda una credencial que puede modificar su directorio.

## Estructura de un despliegue

```
            HTTPS                         HTTP (privado)                LDAPS
 navegador ───────► proxy inverso ──┬──► consola (nginx, estático)
                    (TLS, :443)     └──► API (:8080) ──────────────────────────► directorio
                                              │
                                              ├──► PostgreSQL (TLS)
                                              └──  /app/logs
```

- **Una única instancia de la API.** Las tareas masivas, los contadores de límite de tasa y los
  recuentos de inicios de sesión fallidos se mantienen en el proceso, por lo que una segunda
  instancia mantendría los suyos propios. Ejecute una sola, con una política de reinicio en lugar
  de réplicas. La base de datos ya no es lo que impide tener más.
- **PostgreSQL** para el estado propio de la API. SQLite sigue funcionando para una única instancia
  pequeña; consulte [Configuración](configuration.md#database-and-connectionstrings).
- **Consola y API en un mismo origen** (`https://axia.example.com/` y `…/api/`), de modo que el
  navegador no necesita CORS. Así es como está configurada la imagen de nginx del inicio rápido, y
  es lo más sencillo de configurar correctamente.
- **TLS en el proxy**, HTTP sin cifrar en el interior, y el proxy incluido en
  `ReverseProxy:KnownProxies`.
- **LDAPS hacia el directorio**, con su certificado verificado.

## Imágenes

Cada versión publica ambas imágenes en GitHub Container Registry, para `linux/amd64` y
`linux/arm64`, compiladas a partir de la etiqueta de la versión. La versión más reciente se
encuentra en la [página de versiones](https://github.com/Nelsar/Axia/releases).

```bash
docker pull ghcr.io/nelsar/axia-api:x.y.z
docker pull ghcr.io/nelsar/axia-console:x.y.z
```

Las mismas imágenes están en Docker Hub como `nelsar/axia-api` y `nelsar/axia-console`, con las
mismas etiquetas; cualquiera de los dos registros sirve.

| Etiqueta | Apunta a |
| --- | --- |
| `x.y.z` | esa versión, siempre. Fije esta etiqueta —o el digest— en producción. |
| `x.y` | la versión de parche más reciente de `x.y`. |
| `latest` | la versión más reciente. |

Con la versión fijada, la actualización ocurre cuando usted lo decide, tras leer el
[registro de cambios](https://github.com/Nelsar/Axia/blob/main/CHANGELOG.md): antes de la versión
1.0, una versión menor puede requerir alguna acción al actualizar, y su entrada indica cuál. Cada
imagen incluye su procedencia de compilación y un SBOM;
`docker buildx imagetools inspect ghcr.io/nelsar/axia-api:x.y.z` los muestra.

Para compilarlas usted mismo a partir de un commit que haya revisado —ambos Dockerfiles están en el
repositorio—:

```bash
docker build -t nelsar-axia-api:$(git rev-parse --short HEAD) .
docker build -t nelsar-axia-console:$(git rev-parse --short HEAD) frontend
```

| Imagen | Base | Escucha en | Notas |
| --- | --- | --- | --- |
| API | `mcr.microsoft.com/dotnet/aspnet:10.0` | `8080` | `ASPNETCORE_ENVIRONMENT` toma Production por defecto. No incluye `appsettings.json` dentro; configúrela mediante variables de entorno o un archivo montado. |
| Consola | `nginxinc/nginx-unprivileged:1.27-alpine` | `8080` | Compilada con `VITE_API_SAME_ORIGIN=true`: llama a la API en su propio origen. Su [`nginx.conf`](https://github.com/Nelsar/Axia/blob/main/frontend/nginx.conf) redirige `/api/` a `http://api:8080` —por lo que en la red de la consola la API debe responder al nombre `api`, o bien debe montarse un `nginx.conf` propio sobre `/etc/nginx/conf.d/default.conf`— y envía una cabecera `Content-Security-Policy` que no admite nada fuera de su propio origen (sin scripts en línea, ni scripts, estilos, fuentes o APIs de otro origen), `X-Frame-Options: DENY`, `X-Content-Type-Options`, `Referrer-Policy`, `Cross-Origin-Opener-Policy`, `Permissions-Policy` y `Strict-Transport-Security` (efectiva una vez que TLS se termina por delante). |

Si la consola se sirve desde un origen distinto al de la API, compílela sin `VITE_API_SAME_ORIGIN`
(entonces toma `http://localhost:5063` por defecto, modificable en la pantalla de inicio de sesión)
e incluya su origen en `Cors:AllowedOrigins`.

## Configuración

Un entorno mínimo de producción para la API:

```bash
ASPNETCORE_ENVIRONMENT=Production

# secretos: desde su almacén de secretos, nunca desde un archivo en la imagen
Jwt__Key=…                      # openssl rand -base64 48
Encryption__Key=…               # openssl rand -base64 32; consérvela, véase más abajo
Ldap__AdminPassword=…
ConnectionStrings__DefaultConnection="Host=db.internal;Database=nelsar_axia;Username=nelsar_axia;Password=…;SSL Mode=VerifyFull"

Database__Provider=PostgreSql

Ldap__Server=dc01.corp.example.com
Ldap__BaseDn=DC=corp,DC=example,DC=com
Ldap__AdminUsername=svc-axia@corp.example.com
# Ldap__Security=Ldaps          (predeterminado)
Ldap__TrustedCaCertificatePath=/run/secrets/corp-ca.pem   # si la CA no está en el almacén de confianza de la imagen

RoleMappings__GroupDns__Admin=CN=Axia-Admins,OU=Groups,DC=corp,DC=example,DC=com
RoleMappings__GroupDns__UserEditor=CN=Axia-Helpdesk,OU=Groups,DC=corp,DC=example,DC=com

Observability__File__Path=/app/logs/axia-.json

ReverseProxy__KnownProxies__0=10.0.0.7
Jwt__Issuer=axia.example.com
Jwt__Audience=axia.example.com
```

Todo está detallado en la [Referencia de configuración](configuration.md).

### Secretos

| Secreto | Notas |
| --- | --- |
| `Jwt:Key` | Cualquiera que la posea puede emitir un token para cualquier cuenta. Rotarla cierra la sesión de todos los usuarios, lo cual es inofensivo. |
| `Encryption:Key` | Cifra las contraseñas de enlace de los directorios almacenados en la base de datos. **Perderla o cambiarla vuelve ilegible cada contraseña de enlace almacenada**; habrá que volver a introducir la contraseña de cada directorio. Haga copia de seguridad junto con la base de datos. |
| `Ldap:AdminPassword` | La cuenta de enlace. Véase más abajo. |
| La contraseña de la base de datos, en `ConnectionStrings:DefaultConnection` | Quien la posea puede reescribir las asignaciones de roles y permisos, así como el registro de auditoría. |
| Contraseñas de enlace de otros directorios | Se introducen mediante la API o la consola; se almacenan cifradas. |

Utilice el mecanismo de secretos de su plataforma (secretos de Docker/Kubernetes, o un agente de
vault que escriba variables de entorno). El inicio rápido muestra una forma de hacerlo: un
contenedor `init` escribe las claves en un volumen y el punto de entrada las carga justo antes de
arrancar, de modo que nunca aparecen en `docker inspect`.

La API rechaza iniciarse si falta una clave, es demasiado corta o conserva el valor de ejemplo.

### Persistencia

| Dónde | Contiene | Si se pierde |
| --- | --- | --- |
| La base de datos | directorios, asignaciones de roles, permisos de rol, límites de tasa, registro de auditoría | los ajustes vuelven a los valores predeterminados de la configuración; **el registro de auditoría se pierde** |
| `/app/logs` en el contenedor (mediante `Observability:File:Path`) | logs JSON rotativos | los logs se pierden (salvo que se envíen fuera) |

Haga copia de seguridad de la base de datos como se describe en
[Operaciones](operations.md#copia-de-seguridad-y-restauración). Monte el directorio de logs como
un volumen; la imagen no lo declara. Con SQLite, el archivo de la base de datos también necesita un
volumen —`/data` está pensado para ello.

La API se ejecuta como el usuario sin privilegios de las imágenes de .NET, con uid **1654**, no
como root. Un volumen con nombre en cualquiera de las rutas comienza perteneciendo a ese usuario. Un
directorio del anfitrión, o un volumen creado por una versión anterior que se ejecutaba como root,
debe transferirse primero:

```bash
sudo chown -R 1654 /srv/nelsar-axia/data /srv/nelsar-axia/logs
```

El contenedor `init` del inicio rápido hace esto para sus propios volúmenes en cada arranque.

## Proxy inverso y TLS

Cualquier proxy sirve. Las reglas:

1. Termine TLS en el proxy; deje `Https:RedirectToHttps` desactivado.
2. Envíe `X-Forwarded-For` y `X-Forwarded-Proto`, e incluya la dirección del proxy en
   `ReverseProxy:KnownProxies` (o su red en `KnownNetworks`). De lo contrario, todos los usuarios
   compartirán el mismo cupo de límite de tasa y el registro de auditoría anotará la dirección del
   proxy.
3. Redirija `/api/` a la API y todo lo demás a la consola (o sirva directamente los archivos
   estáticos de la consola).

nginx delante de ambos contenedores:

```nginx
server {
    listen 443 ssl http2;
    server_name axia.example.com;
    ssl_certificate     /etc/ssl/axia.crt;
    ssl_certificate_key /etc/ssl/axia.key;

    location /api/ {
        proxy_pass http://axia-api:8080;
        proxy_set_header Host $host;
        proxy_set_header X-Forwarded-For $proxy_add_x_forwarded_for;
        proxy_set_header X-Forwarded-Proto $scheme;
    }
    location / {
        proxy_pass http://axia-console:8080;
    }
}
```

La API envía HSTS fuera de Development. Swagger está desactivado fuera de Development.

Si la propia API debe alojar el certificado (sin proxy), configure Kestrel
(`ASPNETCORE_URLS=https://+:8443` y un certificado) y establezca `Https:RedirectToHttps=true`.

## La cuenta de enlace

Cada operación se realiza con `Ldap:AdminUsername`. Sus permisos en el directorio son el techo de lo
que la aplicación puede hacer para cualquiera que la use, así que concédale **solo lo que la
instancia necesite**. Nunca Domain Admin, nunca el root DN de OpenLDAP.

### Active Directory

Una cuenta de servicio dedicada (p. ej. `svc-axia`), no interactiva, con una contraseña larga y
aleatoria. Delegue en las OU que la aplicación gestione (*Delegar control* en ADUC, o `dsacls`),
eligiendo solo lo que utilice:

| Funcionalidad | Delegación en las OU gestionadas |
| --- | --- |
| Leer cualquier dato | basta con el permiso de lectura predeterminado de *Authenticated Users* |
| Editar usuarios | Escribir `displayName`, `mail` en objetos de usuario |
| Restablecer contraseñas | *Restablecer contraseña* (*Reset Password*) en objetos de usuario |
| Crear / eliminar usuarios | Crear y eliminar objetos *User* (e *inetOrgPerson*) |
| Grupos | Escribir `member`, `description`; crear y eliminar objetos *Group* |
| Unidades | Crear y eliminar objetos *organizationalUnit* |
| Equipos | Crear y eliminar objetos *Computer*; escribir `userAccountControl`, `description`, `dNSHostName` |
| Mover entradas | Eliminar en la OU de origen y crear en la OU de destino |

Las cuentas protegidas (`adminCount=1`) están bajo AdminSDHolder, que anula la delegación; la
aplicación rechaza tocarlas a menos que quien llama posea todos los permisos aquí indicados, e
incluso entonces la cuenta de enlace necesita permisos explícitos sobre ellas.

La cuenta debe poder leer el root DSE (puede hacerlo por defecto): la aplicación lo lee para elegir
cómo establecer las contraseñas.

### OpenLDAP

Una entrada dedicada, p. ej. `cn=axia,ou=services,dc=example,dc=org`, y ACLs que le den acceso de
escritura solo donde haga falta, por ejemplo:

```
olcAccess: to dn.subtree="ou=people,dc=example,dc=org"
  by dn.exact="cn=axia,ou=services,dc=example,dc=org" write
  by self read
  by users read
  by * none
olcAccess: to dn.subtree="ou=groups,dc=example,dc=org"
  by dn.exact="cn=axia,ou=services,dc=example,dc=org" write
  by users read
  by * none
```

Además de acceso `auth` a `userPassword` para enlaces anónimos (inicio de sesión) y la operación
extendida Password Modify (activada por defecto). Tenga en cuenta el límite de tamaño del servidor
para esta cuenta (`olcLimits: dn.exact="cn=axia,…" size.prtotal=unlimited`) si su directorio tiene
más entradas que el límite.

Añada los grupos que convierten a alguien en administrador a `DirectoryProtection:ProtectedGroups`.

## Uso de más de un directorio

Añada directorios desde la consola (*LDAP providers*) o mediante `POST /api/v1/providers`. Cada uno
tiene su propia cuenta y contraseña de enlace (almacenada cifrada) y su propio ajuste de seguridad.
Use LDAPS para todos ellos. Las asignaciones de roles pueden limitarse a un único directorio.
Consulte [Directorios](directories.md#several-directories).

## Actualización

1. Lea las notas de actualización en el [README](https://github.com/Nelsar/Axia#readme) para todo lo
   publicado entre su versión y la nueva. Algunas actualizaciones requieren un ajuste antes de que la
   nueva compilación arranque (por ejemplo `RoleMappings:GroupDns:Admin`).
2. **Haga copia de seguridad de la base de datos** (consulte
   [Operaciones](operations.md#copia-de-seguridad-y-restauración)).
3. Despliegue la nueva imagen. Las migraciones se aplican automáticamente al arrancar, bajo un
   bloqueo, antes de que la API acepte peticiones.
4. Observe el log de arranque. Un rechazo indica qué ajuste debe cambiar.

No existe ruta de degradación (downgrade) para la base de datos aparte de restaurar la copia de
seguridad.

## Lista de comprobación

Antes de dar acceso a los usuarios:

- [ ] Compilado a partir de un commit revisado; `dotnet test` pasa.
- [ ] `ASPNETCORE_ENVIRONMENT=Production` (sin Swagger, HSTS activado).
- [ ] `Jwt:Key` y `Encryption:Key` generadas, almacenadas como secretos, y `Encryption:Key`
      respaldada.
- [ ] `Jwt:Issuer`/`Audience` identifican este despliegue; `Jwt:ExpiresInMinutes` tan corto como sea
      tolerable.
- [ ] Cada directorio usa `Ldaps` o `StartTls`, con certificados que se verifican.
- [ ] La cuenta de enlace es una cuenta dedicada con mínimos privilegios, no un Domain Admin ni el
      root DN.
- [ ] `RoleMappings:GroupDns:Admin` nombra un grupo pequeño y real, por DN.
- [ ] En OpenLDAP, `DirectoryProtection:ProtectedGroups` enumera los grupos de administradores.
- [ ] `Auth:AllowSelfRegistration` está en `false`.
- [ ] `Cors` está vacío (mismo origen) o enumera exactamente el origen de la consola;
      `AllowAnyOrigin` está en `false`.
- [ ] TLS en el proxy; `ReverseProxy:KnownProxies` lo incluye.
- [ ] `Database:Provider` es `PostgreSql`, sobre TLS (`SSL Mode=VerifyFull`) cuando el servidor está
      en otro host; copias de seguridad de la base de datos programadas, con `Encryption:Key`
      guardada junto a ellas.
- [ ] El directorio de logs es un volumen.
- [ ] Los logs llegan a algún sitio donde alguien los revise (archivo + envío).
- [ ] Límites de tasa revisados (`/api/v1/rate-limit-settings`).
- [ ] La lista *not in scope* del README y las limitaciones conocidas de SECURITY.md leídas y
      aceptadas: sin revocación de tokens, sin comprobación de revocación en certificados de
      directorio, instancia única.
