---
title: Fehlerbehebung
parent: Deutsch
nav_order: 12
lang: de
description: >-
  Startverweigerungen von Nelsar.Axia, fehlgeschlagene Anmeldungen und fehlerhafte Auflistungen mit
  ihren Ursachen.
---

# Fehlerbehebung

Finden Sie zuerst das Symptom, dann die Ursache. Bei jeder fehlgeschlagenen Anfrage findet die
`X-Correlation-ID` der Antwort jede einzelne Log-Zeile, die sie erzeugt hat: siehe
[Betrieb → Eine Anfrage nachverfolgen](operations.md#eine-anfrage-nachverfolgen).

## Die API startet nicht

Die letzten Zeilen des Logs nennen die betroffene Einstellung. Die häufigsten Fälle:

### Keine Rollenzuordnung gewährt die Rolle Admin

```
[ERR] Role mapping … names its group as 'Administrators' and grants Admin to nobody: mappings by name are ignored. …
[FTL] … No role mapping grants the Admin role by distinguished name, so nobody could administer this application. …
```

**Ursache.** Keine Zuordnung benennt die Admin-Gruppe per DN. Entweder ist
`RoleMappings:GroupDns:Admin` nicht gesetzt, oder die Datenbank enthält Zuordnungen aus einem
älteren Build, die Gruppen per CN (`Administrators`) benennen – diese werden ignoriert.

**Lösung.** Setzen Sie den tatsächlichen DN der Admin-Gruppe und starten Sie neu:

```bash
RoleMappings__GroupDns__Admin="CN=Axia-Admins,OU=Groups,DC=corp,DC=example,DC=com"
```

Beim nächsten Start werden globale Zuordnungen nach Namen für die von Ihnen aufgeführten Rollen
einmalig in diese DNs umgewandelt.

**Auf korrekten DN achten.** Die API prüft das Format, nicht ob die Gruppe existiert. Ein falscher DN
wird in der Datenbank gespeichert, die API startet, und niemand kann sie administrieren. So
ermitteln Sie den DN einer Gruppe:

```bash
# Active Directory (PowerShell)
Get-ADGroup Axia-Admins | Select-Object DistinguishedName
# beliebiges LDAP
ldapsearch -H ldaps://dc01.corp.example.com -D 'svc-axia@corp.example.com' -W \
  -b 'DC=corp,DC=example,DC=com' '(cn=Axia-Admins)' dn
```

**Einen falschen DN gespeichert?** Korrigieren Sie ihn über jemanden mit `roles.manage` oder in der
Datenbank:

```bash
sqlite3 nelsar-axia.db "SELECT Id, GroupName, RoleName FROM RoleMappings;"
sqlite3 nelsar-axia.db "UPDATE RoleMappings SET GroupName='cn=axia-admins,ou=groups,dc=example,dc=org' WHERE RoleName='Admin';"
```

Bei einer Entwicklungsdatenbank können Sie die Datei auch einfach löschen und von der API neu
anlegen lassen.

**Hinweis zu Platzhaltern.** Ein Platzhalter wie `"<DN of the admins group>"` ist sicher: Da es
kein DN ist, wird der Start verweigert, bevor etwas geschrieben wird. Ein frei erfundener, aber
wohlgeformter DN ist hingegen nicht sicher.

### `RoleMappings:GroupDns:X is '…', which is not a distinguished name`

Der Wert muss ein vollständiger DN (`CN=…,OU=…,DC=…`) sein, kein Gruppenname.

### `Jwt:Key …` / `Encryption:Key …`

Fehlt, ist ein Platzhalter (`CHANGE_ME…`), zu kurz oder (bei `Encryption:Key`) kein Base64-Wert mit
16, 24 oder 32 Bytes. Erzeugen:

```bash
openssl rand -base64 48   # Jwt:Key
openssl rand -base64 32   # Encryption:Key
```

### `Ldap:Security is Ldaps … and Ldap:Port is 389`

Eine Konfiguration aus der Zeit, bevor LDAPS der Standard war. Wählen Sie: Port 636 (LDAPS),
`Security: StartTls` auf 389 oder `Security: None` (unverschlüsseltes LDAP, Passwörter im Netzwerk
lesbar).

### `ActiveDirectory`-Provider unter Linux/macOS

`ProviderType=ActiveDirectory` erfordert Windows. Verwenden Sie `StandardLdap`, das auch gegen AD
funktioniert.

### `appsettings.Development.json` wird scheinbar ignoriert

Sie wird nur eingelesen, wenn `ASPNETCORE_ENVIRONMENT=Development` gesetzt ist. Das Startprofil
`http` setzt diese Variable; das Profil `https` läuft als **Production**. `dotnet run` ohne Profil
verwendet das erste (`http`).

### Port wird bereits verwendet

Es läuft bereits eine andere API-Instanz (`ss -ltnp | grep 5063`), oder Port 8080/5500 der Konsole
ist belegt.

## Anmeldung schlägt fehl

| Antwort | Wahrscheinliche Ursache |
| --- | --- |
| `401` | Falsches Passwort oder kein Konto passt zum Anmeldenamen. Beides sieht absichtlich gleich aus. Prüfen Sie den Anmeldenamen mit `ldapsearch` unter Verwendung des Suchfilters. |
| `401` oder `502` bei jedem Konto | Prüfen Sie das Bind-Konto (`Ldap:AdminUsername`/`AdminPassword`): Der Anmeldename wird damit nachgeschlagen, bevor der eigentliche Bind des Benutzers erfolgt. Das Log enthält den Fehler des Verzeichnisses. |
| `429` „Too many requests“ | Limit für `auth-login`: 5 pro Minute und Adresse. Oder `auth-login-account`: 5 fehlgeschlagene Anmeldungen an diesem Konto in 15 Minuten, von überall her. Warten Sie `Retry-After` ab oder erhöhen Sie das Limit unter *Rate-Limiting*. Hinter einem Proxy, der nicht in `ReverseProxy` aufgeführt ist, teilen sich alle denselben Adress-Bucket. |
| `502` „…no server configured“ | `Ldap:Server` ist leer und die Anfrage hat kein Verzeichnis benannt. |
| `502` nicht erreichbar | Netzwerk, Firewall, falscher Host/Port oder der TLS-Handshake ist fehlgeschlagen. |
| `400` bezüglich des Verzeichnisses | `X-LDAP-Provider-Id` benennt ein unbekanntes oder inaktives Verzeichnis. |
| Anmeldung klappt, aber nur als `User` | Keine Rollenzuordnung passt zu den Gruppen des Kontos. Prüfen Sie, ob der DN der Zuordnung die Gruppe ist, in der das Konto **direkt** Mitglied ist (Verschachtelung wird nicht verfolgt), und ob die Gruppenmitgliedschaft sichtbar ist: `GET /api/v1/users/{id}` zeigt `groups`. |

### TLS-Fehler

- **Zertifikat nicht vertrauenswürdig**: Die CA des Verzeichnisses ist nicht im
  Zertifikatsspeicher des Hosts hinterlegt. Setzen Sie `Ldap:TrustedCaCertificatePath` auf die
  PEM-Datei der CA.
- **Namensabweichung**: `Ldap:Server` muss ein Name im Zertifikat sein. Eine Verbindung per IP zu
  einem Zertifikat, das für `dc01.corp.example.com` ausgestellt wurde, schlägt fehl; verwenden Sie
  den Namen.
- **StartTLS schlägt fehl**: Der Server bietet es auf 389 nicht an, oder sein Zertifikat scheitert
  an denselben Prüfungen.
- Die Zertifikatsprüfung kann nicht deaktiviert werden. Verwenden Sie für eine Laborumgebung ohne
  TLS `Security: None` ausschließlich für ein Verzeichnis auf demselben Host.

## Auflistungen wirken fehlerhaft

### Genau 1.000 Einträge, `isComplete: false`

Das Log zeigt `Error enumerating LDAP … after 1000 entries. Size Limit Exceeded`. Zwei mögliche
Ursachen:

- **Das eigene Limit der Anwendung.** Die LDAP-Bibliothek sendet bei jeder Suche ein
  Standard-Größenlimit von 1000, und der Server wendet es auf eine paginierte Auflistung als Ganzes
  an. Builds, die `PagedSearchConstraints` in `StandardLdapProvider` enthalten, heben dieses Limit
  auf; ältere Builds brechen jede Auflistung nach 1000 Einträgen ab. Aktualisieren Sie.
- **Das Server-Limit für das Bind-Konto.** Erhöhen Sie es (OpenLDAP `olcLimits … size.prtotal`, AD
  `MaxPageSize` / `MaxResultSetSize`) oder verringern Sie `UserSearchPageSize`.

### Weniger Einträge als erwartet, `isComplete: false`

Das Verzeichnis hat die Suche abgebrochen: ein Zeitlimit, ein Größenlimit oder eine abgebrochene
Verbindung. Das Log enthält den LDAP-Fehler.

### Eine Gruppe fehlt

`posixGroup`-Einträge werden nicht aufgelistet (sie werden weiterhin für Rollen verwendet). Nur
`group`, `groupOfNames` und `groupOfUniqueNames` unterhalb des Basis-DN werden aufgelistet.

### Dashboard-Kacheln melden „API unavailable“ für Gruppen oder Organisationseinheiten

Ein bekanntes Problem: Das Dashboard fragt zum Zählen 1.000 Einträge pro Seite an, und das
Maximum der API liegt bei 200, sodass sie mit `400` antwortet (`Page size must be between 1 and 200`
im Log). Die Seiten „Gruppen“ und „Organisationseinheiten“ selbst funktionieren.

## Änderungen werden abgelehnt

| Antwort | Ursache |
| --- | --- |
| `403` | Ihnen fehlt die Berechtigung, oder das Ziel ist geschützt: Es hat höhere Rechte als Sie, liegt in einer der geschützten Gruppen von Active Directory oder trägt `adminCount`, ist in `DirectoryProtection:ProtectedGroups` aufgeführt oder ist das Bind-Konto. Die Log-Zeile zur Ablehnung nennt den Grund. |
| `409` | Existiert bereits; oder Löschen einer Organisationseinheit, die noch Einträge enthält; oder eine E-Mail-Adresse, die von einem anderen Konto verwendet wird. |
| `502` „The directory rejected …“ | Das Verzeichnis hat den Schreibvorgang abgelehnt. Häufig: Dem Bind-Konto fehlt das Recht (Delegierung/ACL); eine Schemaverletzung (z. B. das Anlegen eines Computers unter OpenLDAP, wo `person` `sn` verlangt); ein Passwort, das von der Richtlinie des Verzeichnisses abgelehnt wird; ein Global-Catalog-Port, der nur lesend ist. |
| `502` bei Passwortänderung gegen AD | AD akzeptiert `unicodePwd` nur über eine verschlüsselte Verbindung: Verwenden Sie `Ldaps`. |
| `404` nach einer Umbenennung | IDs werden aus dem DN abgeleitet; rufen Sie die Auflistung erneut ab, um die neue ID zu erhalten. |
| `501` | Gruppen mit dem Windows-`ActiveDirectory`-Provider; verwenden Sie `StandardLdap`. |

## Massenaufträge

- **Status `404`**: Die API wurde neu gestartet; eingereihte Aufträge liegen im Arbeitsspeicher und
  gehen verloren.
- **Zeilen schlagen mit „not found for update“ fehl**: Die `email` einer Aktualisierungszeile muss
  das Konto finden.
- **Jede Zeile schlägt mit einer Berechtigungsmeldung fehl**: Der Batch enthält Zeilen zum Anlegen
  und Ihnen fehlt `users.create`, oder Aktualisierungszeilen und Ihnen fehlt `users.update`.

## Lokales Testverzeichnis (`deploy/dev`)

- **`permission denied … docker.sock`**: Ihr Benutzer ist nicht in der Gruppe `docker`. Verwenden
  Sie `sudo`, oder fügen Sie den Benutzer zur Gruppe hinzu (`sudo usermod -aG docker $USER`,
  anschließend neu anmelden).
- **Datenänderungen erscheinen nicht**: LDIF-Dateien werden nur beim ersten Start eines leeren
  Verzeichnisses geladen: `down -v`, dann `up`.
- **Ein deaktiviertes Konto kann sich mit `ldapsearch` verbinden, sich aber nicht anmelden**:
  Erwartet. OpenLDAP wertet `userAccountControl` nicht aus; die API liest es und lehnt das Konto
  ab.
- Mehr dazu unter [Lokales Testverzeichnis](local-directory.md#unterschiede-zu-echtem-active-directory).

## Tests

`SigningIn_ToADirectoryWithNoServer_IsAGatewayFailure_NotAnUnexpectedError` schlägt fehl, wenn Ihre
lokale `Nelsar.Axia.Api/appsettings.json` den Wert `Ldap:Server` setzt: Der Test erwartet keinen
Standardserver, und der Testhost liest diese Datei ein. In der CI gibt es keine solche Datei.
Führen Sie die Tests aus, nachdem Sie die Datei beiseite verschoben haben, oder ignorieren Sie
diesen einen Test lokal.
