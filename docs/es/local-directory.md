---
title: Directorio de pruebas local
parent: Español
nav_order: 4
lang: es
description: >-
  Un OpenLDAP de desarrollo con la estructura de un dominio de Active Directory, con ~1500 cuentas,
  ~2000 equipos y ~110 grupos, para probar Nelsar.Axia en su máquina.
---

# Directorio de pruebas local

[`deploy/dev`](https://github.com/Nelsar/Axia/tree/main/deploy/dev) es un OpenLDAP para desarrollo
y pruebas manuales. Contiene datos suficientes para que los listados, la paginación y la búsqueda se
comporten como lo hacen frente a un dominio real, y tiene la forma de Active Directory en lo que
importa a la aplicación.

**No** es el directorio del inicio rápido. El inicio rápido ejecuta todo en Docker y se conecta a
su directorio mediante LDAPS dentro de la red de Docker. Este se publica en su máquina para que una
API ejecutada desde el IDE o con `dotnet run` pueda conectarse a él.

## Inicio, detención y restablecimiento

```bash
docker compose -f deploy/dev/docker-compose.ldap.yml up -d --wait     # iniciar (el primer arranque carga los datos, ~40 s)
docker compose -f deploy/dev/docker-compose.ldap.yml down             # detener, conservar los datos
docker compose -f deploy/dev/docker-compose.ldap.yml down -v          # detener y eliminar todo
```

En Linux, si no pertenece al grupo `docker`, anteponga `sudo` a cada comando.

Los datos se cargan solo en el **primer arranque de un directorio vacío**. Para aplicar un cambio en
cualquiera de los archivos LDIF, ejecute `down -v` y vuelva a iniciarlo.

| | |
| --- | --- |
| Dirección | `ldap://127.0.0.1:389`, LDAP sin cifrar, sin TLS |
| Base DN | `dc=example,dc=org` |
| Administrador del directorio | `cn=admin,dc=example,dc=org` / `adminpassword` |
| Administrador de configuración (`cn=config`) | `cn=admin,cn=config` / `config` (el predeterminado de la imagen) |
| Contraseña de todas las cuentas | `Axia-Demo-1` |

TLS está desactivado a propósito. El certificado del inicio rápido nombra al host `openldap`, nombre con el
que un proceso fuera de Docker no lo alcanza, y la verificación de certificados en la API no puede relajarse.
Configure la API con `Ldap:Security=None` para este directorio; consulte
[Instalación, opción 3](installation.md#opción-3-desde-el-código-fuente-contra-el-directorio-de-pruebas-local).

El mismo archivo inicia un PostgreSQL para el estado propio de la API, al cual la configuración de
ejemplo de Development ya apunta:

| | |
| --- | --- |
| Dirección | `127.0.0.1:5432` |
| Base de datos, usuario | `nelsar_axia` / `nelsar_axia` |
| Contraseña | `nelsar-axia-dev` |

`up -d --wait postgres` lo inicia por separado, para una API apuntada a un directorio propio. `down -v`
elimina sus datos junto con los del directorio.

## Qué contiene

Los archivos se cargan por orden alfabético:

| Archivo | Cargado como | Contenido |
| --- | --- | --- |
| [`ad-schema.ldif`](https://github.com/Nelsar/Axia/blob/main/deploy/dev/ad-schema.ldif) | `40-ad-schema` | Las clases `user`, `computer` y `group` de AD y los atributos que utiliza la API (`sAMAccountName`, `userPrincipalName`, `userAccountControl`, `dNSHostName`, `operatingSystem`, `operatingSystemVersion`, `groupType`, `managedBy`, `adminCount`, `lastLogonTimestamp`, …), con los propios OID de AD. |
| [`ad-memberof.ldif`](https://github.com/Nelsar/Axia/blob/main/deploy/dev/ad-memberof.ldif) | `45-ad-memberof` | Apunta el overlay `memberOf` a `group`/`member`, tal como lo mantiene AD. |
| [`../quickstart/bootstrap.ldif`](https://github.com/Nelsar/Axia/blob/main/deploy/quickstart/bootstrap.ldif) | `50-demo` | Las cuentas de demostración y los grupos de roles del inicio rápido. |
| [`test-data.ldif`](https://github.com/Nelsar/Axia/blob/main/deploy/dev/test-data.ldif) | `60-test` | Una cuenta y un grupo de UserDeleter, más unidades y los tipos de grupo que lee la API: `groupOfNames`, `groupOfUniqueNames`, `posixGroup` y un grupo anidado. |
| [`bulk-users.ldif`](https://github.com/Nelsar/Axia/blob/main/deploy/dev/bulk-users.ldif) | `70-bulk` | 300 cuentas al estilo OpenLDAP (`inetOrgPerson`) en `ou=staff`, con un grupo por departamento. |
| [`ad-data.ldif`](https://github.com/Nelsar/Axia/blob/main/deploy/dev/ad-data.ldif) | `80-ad-data` | Un dominio con estructura de AD bajo `ou=Corp`. Véase más abajo. |

Totales tras un arranque limpio: unas 1525 cuentas, 2056 cuentas de equipo, 20 impresoras, 110
grupos y 74 unidades organizativas.

### Cuentas que inician sesión con un rol

| Usuario | Rol | Grupo |
| --- | --- | --- |
| `admin.demo` | Admin | `cn=axia-admins,ou=groups,dc=example,dc=org` (protegido) |
| `creator.demo` | UserCreator | `cn=axia-creators,ou=groups,…` (`groupOfUniqueNames`) |
| `editor.demo` | UserEditor | `cn=axia-editors,ou=groups,…` |
| `deleter.demo` | UserDeleter | `cn=axia-deleters,ou=groups,…` |
| `user.demo` | User | ninguno |

Todas las demás cuentas inician sesión como `User`.

### El dominio con estructura de AD (`ou=Corp`)

```
ou=Corp,dc=example,dc=org
├── ou=Users
│   └── ou=Almaty | Astana | Shymkent | Karaganda
│       └── ou=IT | Finance | Sales | HR | Marketing | Support | Logistics | Legal | Management
├── ou=Disabled Users          bajas, userAccountControl 514
├── ou=Service Accounts        cuentas adm.* (adminCount=1) y svc.*
├── ou=Computers
│   ├── ou=Workstations
│   │   └── ou=Almaty | Astana | Shymkent | Karaganda     ALA-WS-00001, ALA-NB-00002, …
│   ├── ou=Servers
│   │   └── ou=Domain Controllers | File | Database | Web | Application | Remote Desktop
│   └── ou=Printers            entradas de dispositivo (RFC 4519), no equipos de AD
└── ou=Groups
    ├── ou=Security            DL-VPN-Users, DL-Share-*-RW/RO, GG-Workstations-*, GG-Servers, …
    ├── ou=Distribution        All Staff, Managers, Sales Team, … (con mail)
    ├── ou=Departments         GG-<dept>-<office>, GG-<dept> (anidado), GG-Office-*
    ├── cn=Domain Admins       adminCount=1
    ├── cn=Enterprise Admins   adminCount=1
    ├── cn=Server Operators    adminCount=1
    ├── cn=Domain Users        todas las cuentas habilitadas
    └── cn=Domain Computers    todas las cuentas de equipo
```

**Las cuentas** llevan `cn` como nombre visible (como en AD), `sAMAccountName` (`first.last`, como
máximo 20 caracteres), `userPrincipalName` y `mail` (`first.last@example.org`), `title`,
`department`, `company`, `employeeID`, `l`, `telephoneNumber`, `mobile`, `manager` y
`lastLogonTimestamp`. Alrededor del 4 % están deshabilitadas (`userAccountControl` 514) y se
encuentran en `ou=Disabled Users`.

**Los equipos** llevan `sAMAccountName` con un `$` al final, `dNSHostName`, `operatingSystem` y
`operatingSystemVersion` (Windows 10/11, Windows Server 2019/2022, Ubuntu, RHEL, macOS),
`userAccountControl` (4096 estación de trabajo, 8192 controlador de dominio, +2 cuando está
deshabilitado, alrededor del 6 % lo están), `managedBy` (el propietario), `location` y
`lastLogonTimestamp`.

**Los grupos** son objetos `group` de AD con `sAMAccountName` y `groupType` (global, local de
dominio o universal; de seguridad o de distribución), algunos con `managedBy` o `mail`. Incluyen
grupos anidados (`GG-<dept>` contiene los grupos de oficina; `All Staff` contiene los grupos de
departamento) y un grupo vacío, `DL-Empty-Legacy`.

Cualquiera de estas cuentas puede iniciar sesión con `sAMAccountName`, `userPrincipalName` o `mail`,
siempre que `Ldap:UserSearchFilter` incluya esos atributos (el filtro predeterminado lo hace).

### En qué se diferencia de un Active Directory real

El objetivo es ejercitar la aplicación, no emular AD. Aspectos que se comportan de forma distinta:

- **El directorio no aplica `userAccountControl`.** OpenLDAP almacena el indicador pero no actúa
  sobre él, por lo que una cuenta deshabilitada sigue pudiendo hacer bind. La aplicación lee el
  indicador por sí misma, de modo que la cuenta sigue siendo rechazada (`401`) y pierde cualquier
  sesión que tenga; Active Directory rechaza el bind antes de eso.
- **Los equipos llevan `sn`.** La clase `person` de OpenLDAP lo exige, pero la de AD no. Por esto,
  **crear un equipo a través de la API falla contra este directorio** (`502`, "The directory
  rejected the creation of the entry"): la API escribe el conjunto de atributos de AD, que no tiene
  `sn`. Listar, editar, habilitar, deshabilitar, mover y eliminar equipos funciona correctamente.
- **`memberOf` solo sigue `group`/`member`.** El overlay puede seguir una única clase. Por ello,
  `memberOf` falta para los grupos `groupOfUniqueNames` (`axia-creators`, `it-staff`). La API
  también lee la pertenencia desde los propios grupos, así que los roles no se ven afectados.
- **Las contraseñas son `userPassword`**, establecidas mediante la operación LDAP Password Modify. AD
  utiliza `unicodePwd`.
- **Sin `objectGUID` / `objectSid`**, sin `whenCreated` y sin Global Catalog.
- **Los límites de tamaño no se aplican**: la API realiza bind como el root DN de la base de datos,
  al que OpenLDAP exime de los límites.

## Regeneración de los datos

Ambos generadores usan semilla fija, por lo que producen el mismo archivo cada vez salvo que se
indique lo contrario.

```bash
python3 deploy/dev/generate-ad-data.py                                  # 1200 usuarios, 2000 equipos
python3 deploy/dev/generate-ad-data.py --users 5000 --computers 10000   # más grande
python3 deploy/dev/generate-bulk-users.py --count 500                   # las cuentas de ou=staff
```

Luego ejecute `down -v` y `up` para cargarlo. Para añadir en su lugar un archivo generado a un
directorio en ejecución:

```bash
ldapadd -x -H ldap://127.0.0.1 -D cn=admin,dc=example,dc=org -w adminpassword -c -f deploy/dev/ad-data.ldif
```

La comprobación de estado de compose espera a `cn=Domain Computers,ou=Groups,ou=Corp,dc=example,dc=org`,
la última entrada que escribe el generador, de modo que `--wait` solo regresa cuando todo está cargado.

## Consultas útiles

```bash
# todo lo deshabilitado, usuarios y equipos (la regla AND bit a bit de AD también funciona en OpenLDAP)
ldapsearch -x -LLL -H ldap://127.0.0.1 -D cn=admin,dc=example,dc=org -w adminpassword \
  -b ou=Corp,dc=example,dc=org -E pr=500/noprompt '(userAccountControl:1.2.840.113556.1.4.803:=2)' dn

# grupos de una cuenta
ldapsearch -x -LLL -H ldap://127.0.0.1 -D cn=admin,dc=example,dc=org -w adminpassword \
  -b dc=example,dc=org '(sAMAccountName=alexei.rakhimov)' memberOf

# contar equipos (paginado, para no quedar cortado por el límite de tamaño del servidor)
ldapsearch -x -LLL -H ldap://127.0.0.1 -D cn=admin,dc=example,dc=org -w adminpassword \
  -b dc=example,dc=org -E pr=500/noprompt '(objectClass=computer)' dn | grep -c '^dn:'
```

## Samba AD

Para lo que solo un Active Directory real muestra —cuentas creadas como `user` de AD, grupos de
seguridad, `unicodePwd`, la directiva de contraseñas, grupos protegidos buscados por SID—, el mismo
archivo incluye un controlador de dominio Samba, detrás de un perfil para que solo arranque cuando se
solicite:

```bash
docker compose -f deploy/dev/docker-compose.ldap.yml --profile samba up -d samba
docker compose -f deploy/dev/docker-compose.ldap.yml cp samba:/export/ca.crt samba-ca.crt
```

El primer arranque aprovisiona el dominio y tarda alrededor de un minuto
(`docker compose … logs -f samba` muestra `Provisioned AXIA.TEST.`).

| | |
| --- | --- |
| Dirección | `ldaps://127.0.0.1:1636`, con un certificado para `127.0.0.1` y `localhost` de la CA copiada arriba |
| Dominio, base DN | `AXIA.TEST`, `DC=axia,DC=test` |
| Administrador | `Administrator@axia.test` / `Axia-Admin-1` |
| Cuentas | `admin.demo`, `creator.demo`, `editor.demo`, `user.demo` en `axia-admins`, `axia-creators`, `axia-editors`; `it.admin` en Domain Admins sin `adminCount`, ya que Samba deja así a todo administrador creado tras el aprovisionamiento; `disabled.demo`, deshabilitada. Todas las contraseñas `Axia-Demo-1`. |

Para apuntar la API hacia él, en `appsettings.Development.json`:

```jsonc
"Ldap": {
  "Server": "127.0.0.1",
  "Port": 1636,
  "Security": "Ldaps",
  "TrustedCaCertificatePath": "samba-ca.crt",
  "BaseDn": "DC=axia,DC=test",
  "AdminUsername": "Administrator@axia.test",
  "AdminPassword": "Axia-Admin-1",
  "ProviderType": "StandardLdap"
},
"RoleMappings": {
  "GroupDns": { "Admin": "CN=axia-admins,CN=Users,DC=axia,DC=test" }
}
```

La cuenta de enlace ahí es el Administrador del dominio, algo que un despliegue real nunca debería
usar; consulte [Producción → La cuenta de enlace](production.md#la-cuenta-de-enlace).
