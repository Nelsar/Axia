---
title: Funktionen
parent: Deutsch
nav_order: 9
lang: de
description: >-
  Benutzer, Massenoperationen, der Login-Generator, Gruppen, Organisationseinheiten, Computer,
  das Audit-Log, Rate-Limits und die Nelsar.Axia-Konsole.
---

# Funktionen

Alles, was die Anwendung kann, nach Bereichen geordnet. Jeder Abschnitt nennt die erforderliche
Berechtigung, die zugrunde liegenden API-Endpunkte und die jeweilige Konsolenansicht. Details zu
den Endpunkten finden Sie in der Referenz zur [REST-API](api.md).

- [Anmeldung](#anmeldung)
- [Benutzer](#benutzer)
- [Massenoperationen](#massenoperationen)
- [Login-Generator](#login-generator)
- [Gruppen](#gruppen)
- [Organisationseinheiten](#organisationseinheiten)
- [Computer](#computer)
- [Verzeichnisse (Provider)](#verzeichnisse-provider)
- [Rollenzuordnungen und Rollenberechtigungen](#rollenzuordnungen-und-rollenberechtigungen)
- [Rate-Limits](#rate-limits)
- [Audit-Log](#audit-log)
- [Konsole](#konsole)
- [Sprachen](#sprachen)

## Anmeldung

`POST /api/v1/auth/login` · keine Berechtigung · Rate-Limiting (`auth-login`, 5 pro Minute pro Adresse; `auth-login-account`, 5 Fehlversuche pro 15 Minuten pro Konto)

- Das Feld `email` akzeptiert jeden Anmeldenamen: `uid`, `sAMAccountName`, `userPrincipalName` oder
  E-Mail. Wie danach gesucht wird: [Verzeichnisse → Konten](directories.md#konten).
- Das Passwort wird geprüft, indem sich die Anwendung als dieses Konto am Verzeichnis anmeldet
  (Bind). Die Anwendung speichert oder vergleicht niemals Passwörter.
- Bei mehreren Verzeichnissen bietet die Konsole eine Auswahl; die API akzeptiert
  `X-LDAP-Provider-Id`.
- Die Antwort enthält das Token, den Benutzer (Name, E-Mail, DN, Gruppen, Rolle) und die aktuellen
  Berechtigungen.
- Jeder Versuch, ob erfolgreich oder nicht, wird auditiert.

**Selbstregistrierung**: `POST /api/v1/auth/register` legt ein Verzeichniskonto für einen nicht
authentifizierten Aufrufer an. Deaktiviert, sofern nicht `Auth:AllowSelfRegistration=true` gesetzt
ist. Lassen Sie es deaktiviert.

## Benutzer

| Aktion | Berechtigung | Endpunkt |
| --- | --- | --- |
| Suchen | `users.read` | `GET /api/v1/users/search?filter=&pageSize=&pageToken=` |
| Einzelnen lesen | `users.read` | `GET /api/v1/users/{id}` |
| Alle Rohattribute lesen | `users.read` | `GET /api/v1/users/{id}/attributes` |
| Alle auflisten | `users.list` | `GET /api/v1/users` |
| Anlegen | `users.create` | `POST /api/v1/users` |
| Name, E-Mail, Passwort bearbeiten | `users.update` | `PUT /api/v1/users/{id}` |
| Löschen | `users.delete` | `DELETE /api/v1/users/{id}` |

**Suchen** teilt den Text an Leerzeichen, Kommas und Semikolons und gleicht jeden Begriff als
Teilstring gegen `mail`, `displayName`, `cn`, `uid`, `sAMAccountName`, `userPrincipalName`,
`givenName` oder `sn` ab. Die Suche läuft im Verzeichnis, danach wird das Ergebnis paginiert.

**Alle auflisten** liest das gesamte Verzeichnis in einer Antwort (ohne Paginierung) und liefert
`isComplete: false`, wenn das Verzeichnis die Abfrage vorzeitig beendet hat.

**Rohattribute** zeigt jedes Attribut des Eintrags unter den eigenen Namen des Verzeichnisses.
Binärwerte werden gekennzeichnet; Werte von Zugangsdaten-Attributen (Passwörter, LAPS) werden
zurückgehalten und als `isRedacted` markiert.

**Anlegen** erwartet Name, E-Mail und Passwort und schreibt ein `inetOrgPerson`-Objekt unter
`uid=<local part>,<BaseDn>`; siehe [was geschrieben wird](directories.md#neue-konten),
einschließlich des Hinweises zu Active Directory. Eine bereits verwendete E-Mail-Adresse ergibt
`409`, ebenso ein Anmeldename, den bereits ein anderer Eintrag hat oder den eine `posixGroup` noch
als Mitglied führt (siehe [Gruppenmitgliedschaft](directories.md#gruppenmitgliedschaft)).

**Bearbeiten** ändert `displayName`, `mail` und/oder das Passwort. Der Anmeldename (RDN, `uid`)
ändert sich nicht mit der E-Mail-Adresse. Eine neue E-Mail-Adresse darf keinem anderen Konto
gehören.

**Geschützte Ziele**: Bearbeiten, Zurücksetzen des Passworts und Löschen eines Kontos werden
verweigert, wenn es mehr Rechte besitzt als Sie, im Verzeichnis privilegiert ist oder das Bind-Konto
ist. Siehe [Zugriffskontrolle](access-control.md#geschützte-ziele).

Computer und Kontakte erscheinen hier niemals, obwohl sie in AD `person`-Einträge sind.

## Massenoperationen

`users.bulk`, plus `users.create` für `create`-Zeilen und `users.update` für `update`-Zeilen.

| Modus | Endpunkt | Antwort |
| --- | --- | --- |
| Synchron | `POST /api/v1/users/bulk/sync` | `207 Multi-Status` mit einem Ergebnis pro Zeile |
| Eingereiht (Queued) | `POST /api/v1/users/bulk` | `202 Accepted` mit `{ "jobId": "…" }` |
| Status eingereihter Jobs | `GET /api/v1/users/bulk/status/{jobId}` | Status, Zähler, Ergebnisse pro Zeile |

Ein Batch ist ein JSON-Array aus Zeilen:

```json
[
  { "operation": "create", "email": "ivan.petrov@example.org", "name": "Ivan Petrov", "password": "S3cure-Pass!" },
  { "operation": "update", "email": "olga.sidorova@example.org", "name": "Olga Sidorova", "newEmail": "o.sidorova@example.org" },
  { "operation": "update", "email": "john.smith@example.org", "name": "John Smith", "password": "N3w-Pass!" }
]
```

| Feld | create | update |
| --- | --- | --- |
| `operation` | `"create"` (Standard) | `"update"` |
| `email` | die Adresse des neuen Kontos | findet das zu ändernde Konto |
| `name` | erforderlich | erforderlich; der neue Anzeigename |
| `password` | erforderlich | optional; setzt ein neues Passwort |
| `newEmail` | — | optional; ändert die Adresse |

Verhalten:

- **Zeilen sind unabhängig.** Eine fehlerhafte Zeile schlägt für sich mit einer Meldung fehl; die
  übrigen laufen weiter. Ergebnisse sind `completed` oder `failed` pro Zeile.
- **Die Berechtigung wird pro Batch geprüft** bei der Einreichung (und erneut bei der Ausführung
  eines eingereihten Jobs als die Person, die ihn eingereiht hat): Ein Batch mit `create`-Zeilen
  benötigt `users.create`, mit `update`-Zeilen `users.update`. Prüfungen auf geschützte Ziele
  gelten pro Zeile.
- **Jede Zeile wird auditiert**, unter dem Namen des Einreichenden, einschließlich Passwort-Resets.
- **Eingereihte Jobs liegen im Arbeitsspeicher.** Sie gehen verloren, wenn die API neu startet, und
  werden nicht zwischen Instanzen geteilt. Job-Zustände: `pending`, `inprogress`, `completed`,
  `failed`.
- **Größen.** Ein synchroner Batch fasst höchstens 100 Zeilen, da der Aufrufer darauf wartet; ein
  eingereihter höchstens 10.000, so viele Anmeldenamen wie eine Generator-Vorschau. Größere oder
  leere Batches liefern `400`.
- **Die Warteschlange fasst 10 Jobs** zusätzlich zum laufenden Job. Eine volle Warteschlange antwortet
  mit `503` und `Retry-After`; es wird nichts eingereiht, sodass derselbe Batch einfach erneut
  gesendet werden kann.
- **Der Status eines Jobs gehört seinem Besitzer.** Nur das Konto, das ihn eingereiht hat und am
  selben Verzeichnis angemeldet ist, kann ihn lesen; alle anderen erhalten `404`, genau wie bei
  einem nicht existierenden Job.

In der Konsole: *Benutzer → Massenvorgänge*, nimmt eingefügte Zeilen entgegen, zeigt Ergebnisse pro
Zeile und fragt eingereihte Jobs zyklisch ab.

## Login-Generator

`users.generate` · `POST /api/v1/users/generate`

Erzeugt Kandidaten für Anmeldenamen für eine Massenanlage und prüft optional, welche bereits
existieren. Schreibt nichts.

### Aus einer Maske

`{a..b}`-Bereiche werden expandiert und kombiniert:

| Muster | Erzeugt |
| --- | --- |
| `node-{01..03}` | `node-01`, `node-02`, `node-03` (führende Nullen richten sich nach der breiteren Grenze) |
| `srv-{a..c}` | `srv-a`, `srv-b`, `srv-c` |
| `lab{1..2}-pc{01..02}` | `lab1-pc01`, `lab1-pc02`, `lab2-pc01`, `lab2-pc02` |

Ein fehlerhafter Bereich (`{01-03}`, ein absteigendes `{03..01}`) wird wörtlich übernommen.
Verschachtelte geschweifte Klammern erzeugen nichts.

### Aus eingefügtem Text

Fügen Sie einen Datensatz pro Zeile in `rawText` ein, geben Sie einen regulären Ausdruck mit
benannten Gruppen in `regexPattern` an und bauen Sie jeden Anmeldenamen mit `usernameTemplate`:

```json
{
  "rawText": "Иванов Игорь\nҚанат Әсел",
  "regexPattern": "^(?<lastname>\\S+)\\s+(?<firstname>\\S+)$",
  "usernameTemplate": "{firstname}.{lastname}",
  "transliterate": true,
  "checkConflicts": true,
  "maxItems": 100
}
```

→ `igor.ivanov`, `asel.qanat`, jeweils mit `exists: true/false` in `details`.

- Ohne Vorlage wird der gesamte Treffer verwendet.
- `transliterate` bildet Kyrillisch, einschließlich kasachischer Buchstaben, auf Lateinisch ab
  (`Щербак` → `Shcherbak`, `Қанат` → `Qanat`).
- Ergebnisse werden getrimmt, in Kleinbuchstaben umgewandelt und dedupliziert.
- Der reguläre Ausdruck hat ein Timeout von 500 ms pro Zeile; Zeilen, die das Zeitlimit
  überschreiten oder nicht passen, werden übersprungen. Über den gesamten Text gilt ein Limit von
  2 Sekunden, danach wird die Anfrage mit `400` abgelehnt.
- `maxItems`: 1 bis 10.000 (Standard 50).
- Längen: `pattern` und `usernameTemplate` bis zu 256 Zeichen, `regexPattern` bis zu 512,
  `rawText` bis zu 1.000.000.
- `checkConflicts` schlägt jeden Anmeldenamen im Verzeichnis nach. Ist das Verzeichnis nicht
  erreichbar, schlägt die Anfrage fehl, statt „keine Konflikte“ zu antworten.

## Gruppen

| Aktion | Berechtigung | Endpunkt |
| --- | --- | --- |
| Auflisten / Suchen | `groups.read` | `GET /api/v1/groups?filter=&pageSize=&pageToken=` |
| Einzelne lesen | `groups.read` | `GET /api/v1/groups/{id}` |
| Anlegen | `groups.manage` | `POST /api/v1/groups` |
| Umbenennen, verschieben, beschreiben, Mitglieder setzen | `groups.manage` | `PUT /api/v1/groups/{id}` |
| Löschen | `groups.manage` | `DELETE /api/v1/groups/{id}` |

- Listet `group` (AD), `groupOfNames` und `groupOfUniqueNames` unter dem Basis-DN auf.
  `posixGroup`-Einträge werden für die Rollenmitgliedschaft verwendet, hier aber
  **nicht aufgelistet**.
- Die Suche gleicht jeden Begriff mit Name, DN oder Beschreibung ab (alle Begriffe müssen passen).
  Mitglieder-DNs werden nicht durchsucht.
- Mitglieder sind DNs. **Beim Speichern wird die gesamte Mitgliedschaft** durch die gesendete Liste
  **ersetzt**. Eine `groupOfNames` darf nicht leer bleiben (Schema-Regel), daher lehnt die API eine
  leere Liste dafür ab.
- Anlegen schreibt eine `groupOfNames` mit mindestens einem Mitglied. In AD ist das **keine
  Sicherheitsgruppe**; siehe [Verzeichnisse](directories.md#gruppen).
- Das Ändern oder Löschen einer Gruppe, die einer Rolle zugeordnet ist, die Sie nicht vollständig
  innehaben, oder einer geschützten Gruppe wird verweigert. Ebenso das Umbenennen einer Gruppe in
  einen Namen, den eine mächtigere Zuordnung verwendet.
- Gegenüber dem Windows-Provider `ActiveDirectory` antwortet jeder Gruppen-Endpunkt mit `501`.

## Organisationseinheiten

| Aktion | Berechtigung | Endpunkt |
| --- | --- | --- |
| Auflisten / Suchen | `orgunits.read` | `GET /api/v1/organizational-units?filter=&pageSize=&pageToken=` |
| Einzelne lesen | `orgunits.read` | `GET /api/v1/organizational-units/{id}` |
| Anlegen | `orgunits.manage` | `POST /api/v1/organizational-units` |
| Umbenennen, verschieben, beschreiben | `orgunits.manage` | `PUT /api/v1/organizational-units/{id}` |
| Löschen | `orgunits.manage` | `DELETE /api/v1/organizational-units/{id}` |

- Eine flache Liste (Name, DN, übergeordneter DN, Beschreibung), kein Baum.
- Das übergeordnete Element kann jeder Container innerhalb des Basis-DNs sein, auch solche, die
  nicht in der Liste stehen (der Basis-DN selbst oder `CN=Users` in AD, wenn der Basis-DN die
  Domäne ist). Ein übergeordnetes Element außerhalb liefert `400`; dasselbe gilt für Gruppen und
  Computer beim Anlegen oder Verschieben.
- Das Löschen einer Einheit, die noch Einträge enthält, wird vom Verzeichnis abgelehnt: `409`. Es
  wird nichts rekursiv gelöscht.
- Das Umbenennen oder Verschieben einer Einheit wird anhand ihres Inhalts beurteilt, da alles
  darunter mitwandert: eine Gruppe, die einer Rolle zugeordnet ist, die Sie nicht innehaben, oder
  etwas Privilegiertes im Verzeichnis führt zu `403`, sofern Sie nicht alle Berechtigungen besitzen;
  die Einheit, die das Bind-Konto enthält, wird überhaupt nicht umbenannt oder verschoben. Siehe
  [geschützte Ziele](access-control.md#geschützte-ziele).
- Die `id` wird aus dem DN abgeleitet, ändert sich also beim Umbenennen oder Verschieben.

## Computer

| Aktion | Berechtigung | Endpunkt |
| --- | --- | --- |
| Auflisten / Suchen | `computers.read` | `GET /api/v1/computers?filter=&pageSize=&pageToken=` |
| Einzelnen lesen | `computers.read` | `GET /api/v1/computers/{id}` |
| Konto vorab anlegen (Pre-Staging) | `computers.manage` | `POST /api/v1/computers` |
| Umbenennen, verschieben, beschreiben, DNS-Namen setzen, aktivieren/deaktivieren | `computers.manage` | `PUT /api/v1/computers/{id}` |
| Löschen | `computers.manage` | `DELETE /api/v1/computers/{id}` |

- Listet `computer` (AD) und `device` (RFC 4519) auf. Zeigt Name, DN, DNS-Name, Betriebssystem und
  Version, Beschreibung und Aktivierungsstatus (`null` bei `device`-Einträgen, die keinen haben).
- Die Suche gleicht Name, DN, Beschreibung, DNS-Name und Betriebssystem ab.
- Diese Endpunkte verwalten **Verzeichniseinträge, keine Maschinen.** Das Anlegen bereitet ein Konto
  vor (Pre-Staging), das ein Rechner beim Domänenbeitritt beanspruchen kann; Umbenennen benennt nicht
  den Rechner um; **Löschen entzieht einem beigetretenen Rechner die Vertrauensstellung**, sodass er
  neu beitreten muss.
- Aktivieren/Deaktivieren schaltet ausschließlich das `ACCOUNTDISABLE`-Bit von `userAccountControl`
  um.
- Domänencontroller (beschreibbar oder schreibgeschützt), kritische Systemobjekte sowie Computer in
  einer geschützten Gruppe oder mit `adminCount` dürfen nur von jemandem geändert und gelöscht
  werden, der alle Berechtigungen besitzt: sonst `403`.
- Das Anlegen schlägt bei OpenLDAP fehl; siehe [Verzeichnisse](directories.md#computer-1).

## Verzeichnisse (Provider)

`providers.manage` · `/api/v1/providers` · Konsole: *LDAP-Provider*

Hinzufügen, Bearbeiten, Deaktivieren und Löschen von Verzeichnissen, die in der Datenbank
gespeichert sind. Felder: Name, Host, Port, Sicherheit (`Ldaps`/`StartTls`/`None`), Provider-Typ,
Failover-Hosts, Basis-DN, Bind-Konto, Bind-Passwort (schreibgeschützt, wird niemals zurückgegeben),
Benutzersuchfilter, Seitengröße, aktiv.

- Das Bind-Passwort wird vor dem Speichern mit `Encryption:Key` verschlüsselt.
- Änderungen an Host, Port oder Failover-Hosts erfordern die erneute Eingabe des Passworts, ebenso
  das Umstellen der Sicherheit auf `None`.
- `GET /api/v1/providers/selectable` ist **anonym** (für die Verzeichnisauswahl bei der Anmeldung),
  gibt nur IDs und Namen aktiver Verzeichnisse zurück und unterliegt einem Rate-Limit
  (`providers-selectable`, 30 pro Minute).
- Die Konsole kennzeichnet Verzeichnisse mit `None` als *nicht verschlüsselt*.

Details: [Verzeichnisse → Mehrere Verzeichnisse](directories.md#mehrere-verzeichnisse).

## Rollenzuordnungen und Rollenberechtigungen

`roles.manage` · `/api/v1/role-mappings`, `/api/v1/roles` · Konsole: *Rollenzuordnungen*, *Rollen*

Ordnen Sie Verzeichnisgruppen (per DN) global oder pro Verzeichnis Rollen zu und legen Sie fest, was
jede Rolle tun darf. Admin ist fest vorgegeben. Siehe [Zugriffskontrolle](access-control.md).

## Rate-Limits

`ratelimits.manage` · `/api/v1/rate-limit-settings` · Konsole: *Rate Limiting*

Feste Zeitfenster-Limits, ohne Neustart anpassbar (werden innerhalb von 30 Sekunden übernommen): pro
Client-Adresse und für die Anmeldung zusätzlich pro Konto.

| Richtlinie | Gilt für | Standard |
| --- | --- | --- |
| `auth-login` | `/api/v1/auth/login`, `/api/v1/auth/register` | 5 Anfragen / 60 s |
| `providers-selectable` | `/api/v1/providers/selectable` | 30 Anfragen / 60 s |
| `auth-login-account` | `/api/v1/auth/login`, pro Anmeldename und Verzeichnis, von jeder Adresse | 5 **fehlgeschlagene** Anmeldungen / 900 s, danach `429` mit `Retry-After` bis zum Ende des Zeitfensters; eine erfolgreiche Anmeldung setzt den Zähler zurück |

Jede Richtlinie hat `permitLimit`, `windowSeconds`, `queueLimit` (Anfragen, die zurückgehalten statt
abgelehnt werden, Standard 0) und `enabled`. Bei Überschreitung: `429` mit einer Meldung und
`Retry-After`.

Die Client-Adresse ist der TCP-Peer oder der `X-Forwarded-For`-Wert eines in `ReverseProxy`
eingetragenen Proxys. Hinter einem nicht eingetragenen Proxy teilen sich alle denselben Bucket.

## Audit-Log

`audit.read` · `GET /api/v1/audit-events?pageSize=&pageToken=` · Konsole: *Audit-Log* und das
Dashboard

Wird für jede Anmeldung und für jeden Befehl geschrieben, der das Verzeichnis oder die Einstellungen
der Anwendung ändert, **unabhängig davon, ob er erlaubt, verweigert oder fehlgeschlagen ist**.
Neueste zuerst.

| Feld | |
| --- | --- |
| `eventType` | Der Vorgang, z. B. `CreateUser`, `UpdateGroup`, `DeleteComputer`, `UpsertRateLimitSettings` |
| `actor` | Wer: das angemeldete Konto oder bei einem eingereihten Massen-Job die Person, die ihn eingereiht hat. Wird niemals aus dem Request-Body übernommen. |
| `objectId`, `objectDn` | Worauf er angewendet wurde, sofern bekannt |
| `action`, `details` | Beschreibung, einschließlich Fehlertyp und Fehlermeldung bei Fehlschlägen |
| `success` | Ob er erfolgreich war |
| `timestamp` | UTC |

Massen-Batches erhalten einen Eintrag für den Batch und einen pro Zeile. Das Audit-Log liegt in
derselben Datenbank wie alles andere und wird von demselben Prozess geschrieben; es protokolliert,
was passiert ist, ist aber nicht manipulationssicher.

## Konsole

Die React-Konsole unter `frontend/`. Im Entwicklungsmodus läuft sie auf <http://localhost:5500>;
im Container wird sie von nginx auf Port 8080 ausgeliefert.

| Ansicht | Zeigt | Benötigt |
| --- | --- | --- |
| Anmeldung | Anmeldename, Passwort, Verzeichnisauswahl, Sprache; ein Feld für die API-Adresse nur auf dem Entwicklungsserver | — |
| Dashboard | Zähler (Benutzer, Verzeichnisse, Rollenzuordnungen, Gruppen, Einheiten), letzte Audit-Ereignisse; Kacheln, die die Rolle nicht sehen darf, weisen darauf hin | beliebig |
| Benutzer | Suche, Anlegen, Bearbeiten, Löschen, Rohattribute; Tab *Massenvorgänge* mit dem Generator | `users.read` und höher |
| Gruppen | Liste, Suche, Anlegen, Bearbeiten, Mitglieder, Löschen | `groups.read` |
| Organisationseinheiten | Liste, Suche, Anlegen, Umbenennen/Verschieben, Löschen | `orgunits.read` |
| Computer | Liste, Suche, Pre-Staging, Bearbeiten, Aktivieren/Deaktivieren, Löschen | `computers.read` |
| LDAP-Provider | Verzeichnisse in der Datenbank | `providers.manage` |
| Rollenzuordnungen, Rollen | Zuordnung Gruppe → Rolle; Rolle → Berechtigungen | `roles.manage` |
| Rate Limiting | die beiden Richtlinien | `ratelimits.manage` |
| Audit-Log | paginierte Ereignisse | `audit.read` |

Die Fußzeile der Seitenleiste enthält den Design-Umschalter (hell/dunkel), die Sprachauswahl und
das Abmelden (was das Token im Browser verwirft; das Token selbst bleibt gültig, bis es abläuft).

Menüs und Schaltflächen werden nur aus Komfortgründen nach Rolle ausgeblendet. Die API setzt alles
durch.

## Sprachen

Englisch (Standard), Russisch, Kasachisch, Deutsch, Spanisch, Französisch, Chinesisch, Arabisch und
Hebräisch. Arabisch und Hebräisch spiegeln das Layout.

Die Konsole sendet die gewählte Sprache als `Accept-Language`, sodass die eigenen Meldungen der API
(Fehler, Validierung) ebenfalls in dieser Sprache zurückkommen. Jeder API-Client kann dasselbe tun.

Andere Übersetzungen als Englisch und Russisch haben Maschinenqualität. Das Hinzufügen einer Sprache
besteht aus einem Wörterbuch in `frontend/src/lib/i18n/` und drei `.resx`-Dateien auf Seiten der API;
auf beiden Seiten schlagen Build oder Tests fehl, wenn eine Meldung fehlt.
