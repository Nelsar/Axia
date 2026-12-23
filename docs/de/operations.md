---
title: Betrieb
parent: Deutsch
nav_order: 11
lang: de
description: >-
  Betrieb von Nelsar.Axia: Protokollierung und Log-Shipping, Datenbank und Migrationen, Caches und
  Backups.
---

# Betrieb

Betrieb einer Instanz: Logs, Datenbank, Caches, Backups.

## Protokollierung

Strukturierte Logs über Serilog. Sinks werden unter `Observability` umgeschaltet
([Referenz](configuration.md#observability)).

| Sink | Standard | Format |
| --- | --- | --- |
| Konsole (stdout) | ein | kompaktes JSON; lesbare Zeilen mit `Console:Json=false` |
| Datei | ein | kompaktes JSON, `logs/axia-YYYYMMDD.json`, 14 Tage, 128 MB pro Datei |
| Logstash (HTTP-Input) | aus | JSON-Batches |
| Grafana Loki | aus | Push-API mit statischen Labels |

### Inhalt eines Ereignisses

Jedes Ereignis enthält `Application`, den Maschinennamen und während einer Anfrage die `CorrelationId`. Pro
HTTP-Anfrage wird ein zusammenfassendes Ereignis geschrieben (Methode, Pfad, Status, Dauer). Anwendungsfälle
protokollieren ihren Start, ihr Ergebnis und ihre Dauer sowie jede Autorisierungsentscheidung.

### Was herausgehalten wird

- **Geheimnisse**: Eigenschaften, deren Namen auf ein Geheimnis hindeuten (`password`, `secret`, `token`, `key`, …),
  werden geschwärzt, bevor sie einen Sink erreichen.
- **Konten**: Anmeldenamen und DNs werden im Diagnose-Log maskiert (`a***@example.org`). Das Audit-Log
  zeichnet Akteure vollständig auf; genau dafür ist es da.
- **SQL**: Die Anweisungen von EF Core sind auf die Stufe Warning begrenzt.

### Eine Anfrage nachverfolgen

Jede Antwort enthält den Header `X-Correlation-ID`. Suchen Sie danach in den Logs:

```bash
grep '"CorrelationId":"8de46f75c14170e54aef7a3b7da50aae"' logs/axia-*.json | jq .
```

In Kibana: `CorrelationId:"8de46f75…"`. In Loki: `{app="nelsar-axia"} |= "8de46f75…"`.

Ein Client kann in `X-Correlation-ID` eine eigene ID (kurz, alphanumerisch) senden, um die Logs der API
mit seinen eigenen zu verknüpfen.

### Log-Shipping

```bash
# ELK: entweder Filebeat, das logs/ ausliest, oder direkt an den HTTP-Input von Logstash
Observability__Logstash__Enabled=true
Observability__Logstash__Uri=http://logstash:8080
#   input { http { port => 8080 codec => json } }

# Grafana Loki
Observability__Loki__Enabled=true
Observability__Loki__Uri=http://loki:3100
Observability__Loki__Labels__app=nelsar-axia
Observability__Loki__Labels__env=prod
```

Die Shipper puffern im Arbeitsspeicher und verwerfen die ältesten Ereignisse, anstatt die API auszubremsen,
wenn das Ziel nicht erreichbar ist. Lassen Sie den Datei-Sink als Fallback aktiviert.

### Log-Level

`Serilog:MinimumLevel` (siehe [Konfiguration](configuration.md#serilog)). Für eine genauere Analyse des
LDAP-Verkehrs setzen Sie `Nelsar.Axia` auf `Debug`:

```bash
Serilog__MinimumLevel__Override__Nelsar.Axia=Debug
```

## Warnungen, für die ein Alert sinnvoll ist

| Meldung | Bedeutung |
| --- | --- |
| `Directory … is reached over plain LDAP because its security is set to None` | Passwörter werden im Klartext über das Netzwerk übertragen. |
| `Role mapping … names its group as '…' and grants … to nobody` | Veraltete Zuordnung nach Namen, wird ignoriert. |
| `Error enumerating LDAP users/computers/… after N entries` | Eine Auflistung wurde vorzeitig abgebrochen; sie wird als unvollständig gemeldet. Meist ein Größen- oder Zeitlimit auf dem Server. |
| `Request named provider …, which is neither an active row nor a configured section` | Ein Client fragt ein Verzeichnis an, das nicht existiert. |
| `No available LDAP endpoints found for …` | Alle Hosts eines Verzeichnisses sind nicht erreichbar. |
| `… refused after …` (Warning) mit einer Berechtigung | Jemand hat etwas versucht, wozu er nicht berechtigt ist; siehe Audit-Log. |
| `Nelsar.Axia.Api terminated unexpectedly` (Fatal) | Start fehlgeschlagen; die Exception nennt den Grund. |

## Die Datenbank

PostgreSQL oder SQLite, je nach Einstellung in `Database:Provider`, unter `ConnectionStrings:DefaultConnection`; siehe
[Konfiguration](configuration.md#database-und-connectionstrings). Die Tabellen sind bei beiden identisch.

| Tabelle | Inhalt |
| --- | --- |
| `Providers` | Über die API hinzugefügte Verzeichnisse, mit verschlüsselten Bind-Passwörtern |
| `RoleMappings` | Gruppe → Rolle |
| `RolePermissions` | Rolle → Berechtigung |
| `RateLimitSettings` | Limits pro Richtlinie |
| `AuditEvents` | Das Audit-Log (nach Zeit indiziert) |
| `UserLookups` | Zuordnung ID → Adresse, damit eine Benutzer-ID wieder auf ihren Eintrag aufgelöst werden kann |
| `__EFMigrationsHistory` | Angewendete Migrationen. Bei SQLite ist `__EFMigrationsLock` daneben die Sperre während der Ausführung; PostgreSQL sperrt die Verlaufstabelle selbst. |
| `LdapConfigurations`, `LdapAttributeMappings` | Altlast (Legacy). Beim ersten Start wird eine Zeile geschrieben; nichts liest sie. |

Bei jedem Start führt die API der Reihe nach folgende Schritte aus:

1. Validiert die Einstellungen für `Database`, `Jwt`, `Encryption`, `Ldap` und `RoleMappings`.
2. Wendet ausstehende Migrationen — den jeweiligen Satz der Datenbank — unter der Migrationssperre an, damit zwei
   gleichzeitig startende Instanzen sie nicht beide ausführen.
3. Initialisiert Fehlendes: Rollenzuordnungen aus `RoleMappings:GroupDns` (nur bei leerer Tabelle),
   fehlende Rate-Limit-Richtlinien, Standard-Rollenberechtigungen (nur bei leerer Tabelle) und die ungenutzte
   Legacy-Zeile `LdapConfigurations`.
4. Wandelt globale Zuordnungen, die noch nach Namen angegeben sind, in die konfigurierten DNs um.
5. Protokolliert jede verbleibende Zuordnung nach Namen.
6. Verweigert die Fortsetzung ohne eine Admin-Zuordnung per DN.

Die Initialisierung überschreibt niemals Änderungen eines Administrators.

### Backup und Wiederherstellung

Sichern Sie `Encryption:Key` bei jedem Backup mit: Ohne diesen Schlüssel sind die gespeicherten Bind-Passwörter
im Backup unlesbar. Die eigenen Daten des Verzeichnisses liegen nicht in dieser Datenbank; sichern Sie das Verzeichnis
mit dessen eigenen Mitteln.

**PostgreSQL**: `pg_dump` im laufenden Betrieb der API, `pg_restore` in eine leere Datenbank zur Wiederherstellung.

```bash
pg_dump --format=custom --file="/backups/nelsar-axia-$(date +%F).dump" "host=db.internal dbname=nelsar_axia user=nelsar_axia"
pg_restore --dbname="host=db.internal dbname=nelsar_axia user=nelsar_axia" --no-owner /backups/nelsar-axia-2026-10-20.dump
```

Im Schnellstart: `docker compose exec postgres pg_dump -U nelsar_axia --format=custom nelsar_axia > nelsar-axia.dump`.

**SQLite**: Die Datenbank ist eine einzelne Datei (zuzüglich `-wal`/`-shm` im laufenden Betrieb der API). Sichern Sie sie
konsistent mit dem eigenen Backup-Befehl von SQLite oder stoppen Sie die API und kopieren Sie die Datei:

```bash
sqlite3 /data/nelsar-axia.db ".backup '/backups/nelsar-axia-$(date +%F).db'"
```

Zur Wiederherstellung beider Datenbanken stoppen Sie die API, spielen die Datenbank zurück und starten sie wieder.
Migrationen aktualisieren ein älteres Backup auf den aktuellen Stand.

### Umzug auf eine andere Datenbank

`copy-database` kopiert jede Tabelle von einer Datenbank in eine andere, unabhängig davon, um welche beiden Engines es sich handelt.
Auf diesem Weg zieht eine Bereitstellung, die mit SQLite begonnen hat — wie jede vor Version 0.3 —, zu PostgreSQL um.

Der Befehl kopiert in die Datenbank, für die die API konfiguriert ist, und liest die Konfiguration genauso ein wie die API.
Die Schritte lauten daher: neue Datenbank konfigurieren, kopieren, starten.

1. Stoppen Sie die API. Sichern Sie die alte Datenbank.
2. Erstellen Sie eine leere PostgreSQL-Datenbank und ein Konto, das ihr Eigentümer ist.
3. Richten Sie die Konfiguration darauf aus — `Database__Provider=PostgreSql` und den zugehörigen
   `ConnectionStrings__DefaultConnection` —, starten Sie die API aber noch nicht: Beim ersten Start
   initialisiert sie die Datenbank, und der Kopiervorgang funktioniert nur in eine leere Datenbank.
4. Führen Sie das Image mit `copy-database` aus, geben Sie die alte Datenbank an und verwenden Sie dieselbe Konfiguration:

   ```bash
   docker run --rm --env-file axia.env -v /srv/nelsar-axia/data:/old:ro \
     ghcr.io/nelsar/axia-api:x.y.z copy-database --from-provider Sqlite --from "Data Source=/old/nelsar-axia.db"
   ```

   Aus dem Quellcode: `dotnet Nelsar.Axia.Api.dll copy-database --from-provider Sqlite --from "Data Source=…"`.

5. Starten Sie die API. Sie findet ihre Tabellen bereits migriert und befüllt vor und initialisiert nichts neu.

Was der Befehl tut und was er verweigert:

- Die alte Datenbank bleibt unverändert. Eine SQLite-Datei wird — zusammen mit ihrer `-wal`-Datei, falls beim Herunterfahren
  eine zurückgeblieben ist — in einen temporären Ordner kopiert, von dort gelesen und anschließend wird die Kopie entfernt;
  das Original wird somit nie geöffnet und kann schreibgeschützt eingebunden werden. Ein nicht existierender SQLite-Pfad
  führt zu einem Fehler statt zu einer neuen leeren Datei.
- Er verweigert eine alte Datenbank, deren Schema hinter dem dieser Version zurückliegt. Starten Sie diese Version einmalig darauf,
  mit ihrem eigenen `Database:Provider`, um sie zu aktualisieren, und kopieren Sie sie dann.
- Er verweigert ein Ziel, das in irgendeiner Tabelle bereits Zeilen enthält.
- Er kopiert alles in einer einzigen Transaktion und prüft vor dem Commit die Zeilenanzahl jeder Tabelle gegen die alte
  Datenbank, sodass das Ziel bei einem Fehler so leer bleibt wie zuvor.
- Bind-Passwörter werden so kopiert, wie sie gespeichert sind — verschlüsselt —, daher benötigt die neue Datenbank denselben
  `Encryption:Key`.

Derselbe Befehl verschiebt eine Datenbank auch zurück zu SQLite oder zwischen zwei PostgreSQL-Servern.

**Der Schnellstart**, ab Version 0.2 oder früher: Seine SQLite-Datenbank liegt im Volume `nelsar-axia_api-data`,
das der Schnellstart nicht mehr einbindet. Um das Audit-Log mitzunehmen, führen Sie vor dem ersten
`docker compose up` der neuen Version Folgendes aus:

```bash
docker compose up -d --wait postgres
docker compose run --rm -v nelsar-axia_api-data:/old:ro api copy-database --from-provider Sqlite --from "Data Source=/old/nelsar-axia.db"
docker compose up -d
```

### Aufbewahrung des Audit-Logs

Es gibt keine automatische Bereinigung. Die Tabelle wächst mit jeder Anmeldung und jeder Änderung um eine Zeile.
Zum Kürzen unter PostgreSQL:

```sql
DELETE FROM "AuditEvents" WHERE "Timestamp" < '2025-01-01';
```

Unter SQLite, wo der Zeitstempel als UTC-Text vorliegt:

```bash
sqlite3 /data/nelsar-axia.db "DELETE FROM AuditEvents WHERE Timestamp < '2025-01-01'; VACUUM;"
```

Exportieren Sie die Daten zuerst, falls Sie den Verlauf aufbewahren müssen.

## Caches

Alles, was die API zwischenspeichert, und für wie lange. Eine außerhalb der API vorgenommene Änderung (direkt in der
Datenbank oder im Verzeichnis) wird nach höchstens dieser Verzögerung sichtbar.

| Was | TTL |
| --- | --- |
| Berechtigungen eines Aufrufers (aus Gruppenmitgliedschaft und Zuordnungen) | 30 s |
| Verzeichnisauflösung (welcher Host welches Verzeichnisses verwendet wird) | 30 s; Fehler 5 s |
| Rate-Limit-Einstellungen | 30 s |
| Nachschlagen Benutzer-ID → Eintrag | 30 min gleitend |

Verzeichnisobjekte werden nicht zwischengespeichert: Listen und Abfragen richten sich immer direkt an das Verzeichnis.

## Kapazität

- Verzeichnisweite Auflistungen lesen das gesamte Verzeichnis (seitenweise mit `UserSearchPageSize`) und paginieren das
  Ergebnis für den Client. Bei Zehntausenden von Einträgen dauert eine Auflistung Sekunden; jede
  Seitenanfrage wiederholt den Lesevorgang.
- Massen-Jobs laufen nacheinander in einem Hintergrund-Worker, Zeile für Zeile.
- Eine einzelne Instanz; skalieren Sie vertikal.

## Neustart

Ein Neustart ist sicher: Tokens bleiben gültig (sie sind signiert, nicht gespeichert), Einstellungen liegen in der Datenbank.
**Eingereihte Massen-Jobs gehen verloren**: Ihre Status-Endpunkte antworten danach mit `404`. Lassen Sie laufende Jobs
zuerst abschließen.
