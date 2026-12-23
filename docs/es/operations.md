---
title: Operaciones
parent: Español
nav_order: 11
lang: es
description: >-
  Ejecución de Nelsar.Axia: registros y envío de logs, la base de datos y migraciones, cachés y
  copias de seguridad.
---

# Operaciones

Ejecución de una instancia: logs, la base de datos, cachés y copias de seguridad.

## Registro (logging)

Logs estructurados mediante Serilog. Los destinos (sinks) se configuran en `Observability`
([referencia](configuration.md#observability)).

| Destino (sink) | Predeterminado | Formato |
| --- | --- | --- |
| Consola (stdout) | activado | JSON compacto; líneas legibles con `Console:Json=false` |
| Archivo | activado | JSON compacto, `logs/axia-YYYYMMDD.json`, 14 días, 128 MB por archivo |
| Logstash (entrada HTTP) | desactivado | lotes JSON |
| Grafana Loki | desactivado | API push con etiquetas estáticas |

### Qué contiene un evento

Cada evento incluye `Application`, el nombre de la máquina y, durante una petición, el `CorrelationId`.
Se escribe un evento de resumen por cada petición HTTP (método, ruta, estado, duración). Los casos
de uso registran su inicio, resultado y duración, así como cada decisión de autorización.

### Qué se excluye

- **Secretos**: las propiedades cuyos nombres parecen un secreto (`password`, `secret`, `token`,
  `key`, …) se censuran antes de llegar a cualquier destino.
- **Cuentas**: los inicios de sesión y los DN se enmascaran en el log de diagnóstico
  (`a***@example.org`). El registro de auditoría guarda a los actores completos; ese es su propósito.
- **SQL**: las sentencias de EF Core se mantienen en nivel Warning.

### Seguimiento de una petición

Cada respuesta incluye una cabecera `X-Correlation-ID`. Busque este identificador en los logs:

```bash
grep '"CorrelationId":"8de46f75c14170e54aef7a3b7da50aae"' logs/axia-*.json | jq .
```

En Kibana: `CorrelationId:"8de46f75…"`. En Loki: `{app="nelsar-axia"} |= "8de46f75…"`.

Un cliente puede enviar su propio identificador en `X-Correlation-ID` (corto, alfanumérico) para
vincular los logs de la API con los suyos.

### Envío de logs

```bash
# ELK: Filebeat leyendo logs/, o directamente a la entrada HTTP de Logstash
Observability__Logstash__Enabled=true
Observability__Logstash__Uri=http://logstash:8080
#   input { http { port => 8080 codec => json } }

# Grafana Loki
Observability__Loki__Enabled=true
Observability__Loki__Uri=http://loki:3100
Observability__Loki__Labels__app=nelsar-axia
Observability__Loki__Labels__env=prod
```

Los transportes almacenan en búfer en memoria y descartan los eventos más antiguos antes que
ralentizar la API cuando el destino no está disponible. Mantenga el destino de archivo activado
como respaldo.

### Niveles de log

`Serilog:MinimumLevel` (consulte [Configuración](configuration.md#serilog)). Para observar más de
cerca el tráfico LDAP, suba `Nelsar.Axia` a `Debug`:

```bash
Serilog__MinimumLevel__Override__Nelsar.Axia=Debug
```

## Advertencias sobre las que conviene alertar

| Mensaje | Significado |
| --- | --- |
| `Directory … is reached over plain LDAP because its security is set to None` | Contraseñas viajando por la red sin cifrar. |
| `Role mapping … names its group as '…' and grants … to nobody` | Asignación heredada por nombre, ignorada. |
| `Error enumerating LDAP users/computers/… after N entries` | Un listado se interrumpió antes de tiempo; se notifica como incompleto. Normalmente se debe a un límite de tamaño o tiempo del servidor. |
| `Request named provider …, which is neither an active row nor a configured section` | Un cliente está solicitando un directorio que no existe. |
| `No available LDAP endpoints found for …` | Todos los hosts de un directorio están inaccesibles. |
| `… refused after …` (Warning) con un permiso | Alguien intentó hacer algo para lo que no tiene permiso; consulte el registro de auditoría. |
| `Nelsar.Axia.Api terminated unexpectedly` (Fatal) | Error al iniciar; la excepción indica el motivo. |

## La base de datos

PostgreSQL o SQLite, según indique `Database:Provider`, en `ConnectionStrings:DefaultConnection`;
consulte [Configuración](configuration.md#database-and-connectionstrings). Las tablas son las mismas en ambos.

| Tabla | Contenido |
| --- | --- |
| `Providers` | Directorios añadidos mediante la API, con contraseñas de enlace cifradas |
| `RoleMappings` | Grupo → rol |
| `RolePermissions` | Rol → permiso |
| `RateLimitSettings` | Límites por política |
| `AuditEvents` | El registro de auditoría (indexado por fecha y hora) |
| `UserLookups` | Mapa id → dirección, para poder resolver un id de usuario de vuelta a su entrada |
| `__EFMigrationsHistory` | Migraciones aplicadas. En SQLite, `__EFMigrationsLock` junto a ella es el bloqueo usado al aplicarlas; PostgreSQL bloquea la propia tabla de historial. |
| `LdapConfigurations`, `LdapAttributeMappings` | Heredado. Se escribe una fila en el primer arranque; nada la lee. |

En cada arranque, la API ejecuta en orden:

1. Valida los ajustes de `Database`, `Jwt`, `Encryption`, `Ldap` y `RoleMappings`.
2. Aplica las migraciones pendientes —el conjunto propio de la base de datos— bajo el bloqueo de
   migraciones, de modo que dos instancias que arranquen a la vez no las apliquen ambas.
3. Carga los valores iniciales que falten: asignaciones de roles desde `RoleMappings:GroupDns`
   (solo si la tabla está vacía), políticas de límite de tasa faltantes, permisos de rol
   predeterminados (solo si la tabla está vacía) y la fila heredada sin uso de `LdapConfigurations`.
4. Convierte las asignaciones globales aún escritas por nombre a los DN configurados.
5. Registra en el log cada asignación restante escrita por nombre.
6. Rechaza continuar si no hay una asignación de Admin por DN.

La carga inicial nunca sobrescribe lo que un administrador haya modificado.

### Copia de seguridad y restauración

Haga copia de seguridad de `Encryption:Key` junto con cada respaldo: sin ella, las contraseñas de
enlace guardadas en la copia serán ilegibles. Los datos propios del directorio no están en esta base
de datos; haga la copia de seguridad del directorio por sus propios medios.

**PostgreSQL**: `pg_dump` mientras la API está en ejecución, `pg_restore` sobre una base de datos
vacía para restaurar.

```bash
pg_dump --format=custom --file="/backups/nelsar-axia-$(date +%F).dump" "host=db.internal dbname=nelsar_axia user=nelsar_axia"
pg_restore --dbname="host=db.internal dbname=nelsar_axia user=nelsar_axia" --no-owner /backups/nelsar-axia-2026-10-20.dump
```

En el inicio rápido: `docker compose exec postgres pg_dump -U nelsar_axia --format=custom nelsar_axia > nelsar-axia.dump`.

**SQLite**: la base de datos es un único archivo (más `-wal`/`-shm` mientras la API se ejecuta).
Haga una copia coherente con el comando de respaldo propio de SQLite o detenga la API y copie el
archivo:

```bash
sqlite3 /data/nelsar-axia.db ".backup '/backups/nelsar-axia-$(date +%F).db'"
```

Para restaurar cualquiera de las dos, detenga la API, restituya la base de datos e iníciela. Las
migraciones actualizarán una copia antigua a la versión actual.

### Migrar a otra base de datos

`copy-database` copia todas las tablas de una base de datos a otra, sean cuales sean los dos motores.
Así es como un despliegue que comenzó en SQLite —todos los anteriores a la 0.3 lo hacían— migra a
PostgreSQL.

Copia hacia la base de datos configurada en la API, leyéndola tal como la lee la API, así que los
pasos son: configurar la nueva base de datos, copiar e iniciar.

1. Detenga la API. Haga una copia de seguridad de la base de datos antigua.
2. Cree una base de datos PostgreSQL vacía y una cuenta que sea su propietaria.
3. Apunte la configuración hacia ella —`Database__Provider=PostgreSql` y su
   `ConnectionStrings__DefaultConnection`—, pero no inicie la API todavía: en su primer arranque
   inicializa la base de datos con datos semilla, y la copia solo funciona sobre una vacía.
4. Ejecute la imagen con `copy-database`, indicando la base de datos antigua, con la misma configuración:

   ```bash
   docker run --rm --env-file axia.env -v /srv/nelsar-axia/data:/old:ro \
     ghcr.io/nelsar/axia-api:x.y.z copy-database --from-provider Sqlite --from "Data Source=/old/nelsar-axia.db"
   ```

   Desde el código fuente: `dotnet Nelsar.Axia.Api.dll copy-database --from-provider Sqlite --from "Data Source=…"`.

5. Inicie la API. Encontrará sus tablas ya migradas y pobladas, y no cargará datos iniciales.

Qué hace y qué rechaza:

- La base de datos antigua se deja intacta. Un archivo SQLite se copia, junto con su `-wal` si un
  cierre dejó uno, a una carpeta temporal, se lee desde allí y la copia se elimina, de modo que el
  original nunca se abre y puede montarse en solo lectura. Una ruta de SQLite que no existe produce
  un error en lugar de crear un archivo vacío nuevo.
- Rechaza una base de datos antigua cuyo esquema esté por detrás de esta versión. Inicie esta
  versión sobre ella una vez, con su propio `Database:Provider`, para actualizarla, y luego copie.
- Rechaza un destino que ya contenga filas en alguna tabla.
- Copia todo en una sola transacción y comprueba el recuento de filas de cada tabla frente a la base
  de datos antigua antes de confirmar, de modo que un fallo deja el destino tan vacío como estaba.
- Las contraseñas de enlace se copian tal como están almacenadas, cifradas, por lo que la nueva base
  de datos necesita la misma `Encryption:Key`.

El mismo comando sirve para mover una base de datos de vuelta a SQLite o entre dos servidores
PostgreSQL.

**El inicio rápido**, desde la versión 0.2 o anterior: su base de datos SQLite está en el volumen
`nelsar-axia_api-data`, que el inicio rápido ya no monta. Para conservar su historial de auditoría,
antes del primer `docker compose up` de la nueva versión:

```bash
docker compose up -d --wait postgres
docker compose run --rm -v nelsar-axia_api-data:/old:ro api copy-database --from-provider Sqlite --from "Data Source=/old/nelsar-axia.db"
docker compose up -d
```

### Retención del registro de auditoría

No hay depuración automática. La tabla crece en una fila por cada inicio de sesión y cada cambio. Para
recortarla en PostgreSQL:

```sql
DELETE FROM "AuditEvents" WHERE "Timestamp" < '2025-01-01';
```

En SQLite, donde la marca de tiempo es texto en UTC:

```bash
sqlite3 /data/nelsar-axia.db "DELETE FROM AuditEvents WHERE Timestamp < '2025-01-01'; VACUUM;"
```

Exporte primero los datos si necesita conservar el historial.

## Cachés

Todo lo que la API guarda en caché y durante cuánto tiempo. Un cambio realizado fuera de la API
(directamente en la base de datos o en el directorio) resulta visible como máximo tras este retardo.

| Qué | TTL |
| --- | --- |
| Los permisos de quien llama (según pertenencia a grupos y asignaciones) | 30 s |
| Resolución de directorio (qué host de qué directorio usar) | 30 s; fallos 5 s |
| Ajustes de límite de tasa | 30 s |
| Búsquedas de id de usuario → entrada | 30 min deslizante |

No hay caché de objetos del directorio: los listados y las búsquedas siempre consultan al directorio.

## Capacidad

- Los listados de todo el directorio leen el directorio completo (paginado con `UserSearchPageSize`)
  y paginan el resultado para el cliente. Con decenas de miles de entradas un listado tarda segundos;
  cada petición de página repite la lectura.
- Las tareas masivas se ejecutan de una en una en un proceso en segundo plano, fila por fila.
- Una única instancia; escale verticalmente.

## Reinicio

Reiniciar es seguro: los tokens siguen siendo válidos (están firmados, no almacenados) y los ajustes
están en la base de datos. **Las tareas masivas en cola se pierden**: sus endpoints de estado
responden `404` después. Deje que terminen primero las tareas en ejecución.
