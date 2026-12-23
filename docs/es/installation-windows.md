---
title: Instalador de Windows
parent: Español
nav_order: 3.5
lang: es
description: >-
  Instalación de Nelsar.Axia en Windows desde un MSI, como servicio sin Docker: instalaciones
  desatendidas, actualizaciones y despliegue mediante Intune, Configuration Manager o Directiva de grupo.
---

# Instalador de Windows

Nelsar.Axia como servicio de Windows, desde un único MSI: la API y la consola que sirve, en un
mismo puerto, sin necesidad de instalar previamente Docker, nginx ni el runtime de .NET. Para
Windows Server 2016 y posteriores, y Windows 10 y 11.

Se instala tal como esperan los catálogos de software —de forma silenciosa, con sus ajustes en la
línea de comandos y actualizable en el sitio—, por lo que puede desplegarse manualmente o mediante
Directiva de grupo, Configuration Manager, Intune o cualquier herramienta que ejecute `msiexec`.

## Descarga

Cada [versión](https://github.com/Nelsar/Axia/releases) incluye dos paquetes, compilados a partir
de su etiqueta:

| Archivo | Para |
| --- | --- |
| `Nelsar.Axia-x.y.z-x64.msi` | Intel y AMD de 64 bits |
| `Nelsar.Axia-x.y.z-arm64.msi` | ARM de 64 bits |

Los paquetes aún no están firmados, por lo que SmartScreen muestra una advertencia al abrir uno
desde el navegador, y cualquier directiva que admita únicamente instaladores firmados los
rechazará. Lo que sí incluye cada uno es su procedencia de compilación: una declaración, guardada por
GitHub, de que este archivo fue compilado por el flujo de trabajo de este repositorio a partir de la
etiqueta de la versión. Con la [GitHub CLI](https://cli.github.com/):

```powershell
gh attestation verify Nelsar.Axia-x.y.z-x64.msi --repo Nelsar/Axia
```

### Mediante Chocolatey

[`deploy/chocolatey`](https://github.com/Nelsar/Axia/tree/main/deploy/chocolatey) contiene un paquete
de [Chocolatey](https://chocolatey.org/), `nelsar-axia`, para Intel y AMD de 64 bits. Descarga el MSI
x64 de su versión desde la publicación correspondiente, lo rechaza si su SHA-256 no coincide y lo
instala de forma [desatendida](#desatendida). Los parámetros del paquete corresponden a las
propiedades del MSI:

| Parámetro | Propiedad |
| --- | --- |
| `/Port:` | `PORT` |
| `/LdapServer:` | `LDAP_SERVER` |
| `/LdapBaseDn:` | `LDAP_BASEDN` |
| `/LdapUsername:` | `LDAP_USERNAME` |
| `/AdminGroup:` | `ADMIN_GROUP` |
| `/DatabaseProvider:` | `DATABASE_PROVIDER` |
| `/StartService` | `START_SERVICE=1` |

Hasta que se publique en el repositorio comunitario de Chocolatey, compílelo desde una copia local
del repositorio, en una sesión de PowerShell con privilegios elevados:

```powershell
cd deploy\chocolatey
choco pack
choco install nelsar-axia --source . -y --params "'/LdapServer:dc01.corp.example.com /LdapBaseDn:DC=corp,DC=example,DC=com /StartService'"
```

Al igual que con el MSI, la contraseña de enlace no es un parámetro: [complete la
configuración](#completar-la-configuración) después. `choco upgrade` instala el MSI más reciente
sobre el anterior, y `choco uninstall nelsar-axia` lo elimina igual que una
[desinstalación](#desinstalación).

## Qué va dónde

| Dónde | Qué | Al actualizar | Al desinstalar |
| --- | --- | --- | --- |
| `%ProgramFiles%\Nelsar.Axia\` | La API, el runtime de .NET que incluye y la consola en `wwwroot\` | se reemplaza | se elimina |
| `%ProgramData%\Nelsar.Axia\appsettings.json` | Todos los ajustes, incluidas las claves de firma y cifrado | se conserva | **se conserva** |
| `%ProgramData%\Nelsar.Axia\nelsar-axia.db` | La base de datos SQLite, cuando se utiliza SQLite | se conserva | **se conserva** |
| `%ProgramData%\Nelsar.Axia\logs\` | Registros JSON rotativos | se conserva | **se conserva** |
| Servicio `NelsarAxia` ("Nelsar.Axia") | Se inicia automáticamente, se reinicia en caso de fallo | se reemplaza | se elimina |

El servicio se ejecuta con su propia cuenta virtual, `NT SERVICE\NelsarAxia`, no como `LocalSystem`.
Solo puede escribir en `%ProgramData%\Nelsar.Axia\` y en ningún otro lugar. Esa carpeta está cerrada
para todo el mundo excepto SYSTEM, Administradores y el servicio: `appsettings.json` contiene las
claves que firman cada sesión y descifran cada contraseña de enlace almacenada.

El servicio se inicia con `--SettingsFile "%ProgramData%\Nelsar.Axia\appsettings.json"`. Las
variables de entorno siguen sobrescribiendo el archivo, como se describe en
[Configuración](configuration.md#how-configuration-is-read).

## Instalación

### Interactiva

Ejecute el MSI y confirme la solicitud de elevación de privilegios. No hay asistente: se instala,
crea `appsettings.json` con claves nuevas y deja el servicio **detenido**, porque aún no hay ningún
directorio configurado. Después, [complete la configuración](#completar-la-configuración).

### Desatendida

```powershell
msiexec /i Nelsar.Axia-x.y.z-x64.msi /qn /l*v axia-install.log `
  LDAP_SERVER=dc01.corp.example.com `
  LDAP_BASEDN="DC=corp,DC=example,DC=com" `
  LDAP_USERNAME=svc-axia@corp.example.com `
  ADMIN_GROUP="CN=Axia-Admins,OU=Groups,DC=corp,DC=example,DC=com"
```

| Propiedad | Escribe | Valor predeterminado |
| --- | --- | --- |
| `PORT` | `Urls` = `http://+:PORT` | `8080` |
| `LDAP_SERVER` | `Ldap:Server` | — |
| `LDAP_BASEDN` | `Ldap:BaseDn` | — |
| `LDAP_USERNAME` | `Ldap:AdminUsername` | — |
| `ADMIN_GROUP` | `RoleMappings:GroupDns:Admin` | — |
| `DATABASE_PROVIDER` | `Database:Provider` (`Sqlite` o `PostgreSql`) | `Sqlite` |
| `START_SERVICE` | `1` inicia el servicio al terminar la instalación | sin iniciar |

Una propiedad que no se proporciona no cambia nada, por lo que volver a ejecutar el mismo paquete —o
uno más reciente— sin propiedades mantiene los ajustes tal como están. Una que sí se proporciona
reemplaza el ajuste.

**Ningún secreto va en la línea de comandos.** `msiexec` escribe su línea de comandos en su archivo
de registro, y ese registro puede ser leído por más personas que el archivo de ajustes. La contraseña
de enlace y una cadena de conexión de PostgreSQL se introducen después en `appsettings.json`
—consulte la sección siguiente.

Los códigos de salida son los habituales: `0` correcto, `3010` correcto con reinicio necesario (no
esperado), `1603` error —el registro de `/l*v` indica el motivo.

### Completar la configuración

Abra `%ProgramData%\Nelsar.Axia\appsettings.json` en un editor iniciado como administrador y añada
lo que las propiedades no cubrieron —como mínimo, la contraseña de enlace:

```json
{
  "Ldap": {
    "Server": "dc01.corp.example.com",
    "BaseDn": "DC=corp,DC=example,DC=com",
    "AdminUsername": "svc-axia@corp.example.com",
    "AdminPassword": "…"
  }
}
```

Todos los ajustes de la [Referencia de configuración](configuration.md) pueden incluirse en este
archivo. Es mejor no tocar las claves que escribió el instalador —`Jwt:Key`, `Encryption:Key`, las
rutas de la base de datos y de los logs, `Urls`—; consulte [Qué no cambiar](#qué-no-cambiar). A
continuación, inicie el servicio:

```powershell
Start-Service NelsarAxia
```

y abra `http://<server>:8080/`. Si no responde, el archivo más reciente en
`%ProgramData%\Nelsar.Axia\logs\` indica el motivo; la mayoría de los rechazos al arranque se
detallan en [Configuración → Qué impide el arranque](configuration.md#what-stops-startup).

El instalador no abre el Firewall de Windows. Para acceder a la consola desde otros equipos:

```powershell
New-NetFirewallRule -DisplayName "Nelsar.Axia" -Direction Inbound -Protocol TCP -LocalPort 8080 -Action Allow
```

### HTTPS

El servicio utiliza HTTP sin cifrar. Colóquelo detrás de un proxy inverso que termine TLS —IIS con
Application Request Routing, nginx o un balanceador de carga— e indique el proxy en
`ReverseProxy:KnownProxies`, tal como describe [Despliegue en producción](production.md). O bien
asigne a Kestrel un certificado propio mediante una sección `Kestrel:Endpoints` en el archivo de
ajustes y establezca `Https:RedirectToHttps`.

## Actualización

Instale el MSI más reciente sobre el anterior, de la misma forma. El servicio se detiene, los
binarios se reemplazan, `appsettings.json` se pone al día —se añade lo que falte, sin modificar lo
que ya existe— y el servicio se vuelve a iniciar. Las migraciones de base de datos se ejecutan al
arrancar.

Lea primero el [registro de cambios](https://github.com/Nelsar/Axia/blob/main/CHANGELOG.md): antes
de la versión 1.0, una versión menor puede requerir cambiar algún ajuste, y su entrada indica cuál.
No se permite instalar una versión anterior sobre una más reciente.

## Desinstalación

Desde *Aplicaciones* / *Programas y características*, o mediante:

```powershell
msiexec /x Nelsar.Axia-x.y.z-x64.msi /qn
```

Se eliminan el servicio y `%ProgramFiles%\Nelsar.Axia\`. **`%ProgramData%\Nelsar.Axia\`
permanece**: las claves, la base de datos y su registro de auditoría no son algo que una
desinstalación deba destruir. Si vuelve a instalar el producto, los reutilizará. Para eliminarlos
también, borre la carpeta manualmente una vez que esté seguro.

## Despliegue mediante un catálogo

| | |
| --- | --- |
| Comando de instalación | `msiexec /i Nelsar.Axia-x.y.z-x64.msi /qn` y las [propiedades](#desatendida) |
| Comando de desinstalación | `msiexec /x {ProductCode} /qn` |
| Detección | El código de producto del MSI, o el `UpgradeCode` `{79655DA3-9C1A-4CDE-B8EC-50CA96C5DEF3}` junto con una versión: el código de producto cambia con cada versión, el código de actualización nunca |
| Contexto de instalación | Sistema (por equipo); requiere derechos de administrador |
| Reinicio | Ninguno |

**Directiva de grupo** asigna un MSI sin propiedades. El servicio se instala detenido y con una
configuración vacía; coloque `appsettings.json` en su sitio mediante un elemento de archivo de
Preferencias de directiva de grupo o un script de inicio e inicie el servicio, o bien despliegue
mediante una herramienta que pase propiedades.

**Intune**: añada el MSI como *Aplicación de línea de negocio*, con las propiedades en los argumentos
de la línea de comandos. Intune lo detecta mediante el código de producto.

**Configuration Manager**: un tipo de implementación *Windows Installer (archivo \*.msi)*, con el
comando de instalación anterior.

## Qué no cambiar

- **`Encryption:Key`.** Descifra las contraseñas de enlace de todos los directorios añadidos desde
  la consola. Si se cambia o se pierde, habrá que volver a introducir cada una. Haga una copia de
  seguridad junto con la base de datos.
- **`Jwt:Key`.** Cambiarla es inocuo —se cierra la sesión de todos los usuarios—, pero no hay motivo
  para hacerlo.
- **La cuenta del servicio.** La carpeta de ajustes está abierta para `NT SERVICE\NelsarAxia` por su
  SID; un servicio que se ejecute con cualquier otra cuenta no podrá leer sus propios ajustes.

## Compilación del MSI

Consulte [Desarrollo → El instalador de Windows](development.md#el-instalador-de-windows).
