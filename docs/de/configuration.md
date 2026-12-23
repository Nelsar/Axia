---
title: Konfigurationsreferenz
parent: Deutsch
nav_order: 6
lang: de
description: >-
  Jede Einstellung von Nelsar.Axia, ihr Standardwert und womit die API den Start verweigert.
---

# Konfigurationsreferenz

Jede Einstellung, die die API liest, ihr Standardwert und was sie ablehnt.

## Wie die Konfiguration gelesen wird

Standardkonfiguration von ASP.NET Core in dieser Reihenfolge, wobei spätere Quellen Vorrang haben:

1. `Nelsar.Axia.Api/appsettings.json`
2. `Nelsar.Axia.Api/appsettings.{Environment}.json`, z. B. `appsettings.Development.json`
3. Die durch `--SettingsFile <path>` benannte Datei, wenn die API damit gestartet wird
4. Umgebungsvariablen
5. Befehlszeilenargumente

Keine der beiden JSON-Dateien ist im Repository enthalten; kopieren Sie sie aus den daneben
liegenden `.example`-Dateien. Die Dateien akzeptieren `//`-Kommentare.

**`--SettingsFile`** hält die Einstellungen außerhalb des Ordners mit den Binärdateien, was eine
installierte Kopie benötigt: Der [Windows-Installer](installation-windows.md) startet seinen Dienst
mit `--SettingsFile "%ProgramData%\Nelsar.Axia\appsettings.json"`. Eine angegebene, aber fehlende
Datei stoppt den Start. `Nelsar.Axia.Api init-settings <path> [Section:Key=value]…` erstellt eine
Datei – neue `Jwt:Key` und `Encryption:Key`, SQLite, die Datenbank und Logs neben der Datei, Port
8080 – oder aktualisiert eine bestehende: Es ergänzt Fehlendes, schreibt die angegebenen
Einstellungen und lässt alles andere, vor allem die Schlüssel, unverändert. Beim Neuschreiben einer
Datei bleiben `//`-Kommentare nicht erhalten. `copy-database` akzeptiert ebenfalls `--SettingsFile`.

**Umgebungsvariablen** verwenden einen doppelten Unterstrich für jede Verschachtelungsebene und
einen Index für Array-Elemente:

```bash
Ldap__Server=dc01.corp.example.com
RoleMappings__GroupDns__Admin="CN=Axia-Admins,OU=Groups,DC=corp,DC=example,DC=com"
Cors__AllowedOrigins__0=https://axia.example.com
DirectoryProtection__ProtectedGroups__0="cn=axia-admins,ou=groups,dc=example,dc=org"
```

**Der Umgebungsname** stammt aus `ASPNETCORE_ENVIRONMENT` (Standard `Production`). Er entscheidet,
ob `appsettings.Development.json` gelesen wird, ob Swagger ausgeliefert wird (nur Development) und
ob HSTS gesendet wird (überall außer Development).

**Ein Container-Image enthält niemals `appsettings.json`.** `.dockerignore` hält sie sowie die
Datenbank und die Logs aus dem Image heraus, sodass die darin enthaltenen Geheimnisse nicht
mitwandern können. Konfigurieren Sie einen Container über die Umgebung oder eine eingehängte Datei.

**Einstellungen werden beim Start geprüft.** Die meisten Fehler stoppen die API, bevor sie eine
Anfrage annimmt, mit einer Log-Zeile, die die Einstellung und die Lösung nennt. Siehe
[Was den Start verhindert](#was-den-start-verhindert).

## Schnellübersicht

| Abschnitt | Erforderlich | Zweck |
| --- | --- | --- |
| [`Jwt`](#jwt) | **ja** (`Key`) | Signieren von Tokens |
| [`Encryption`](#encryption) | **ja** (`Key`) | Verschlüsselung gespeicherter Bind-Passwörter |
| [`Ldap`](#ldap) | **ja** in der Praxis | Das Standardverzeichnis |
| [`RoleMappings`](#rolemappings) | **ja** (`GroupDns:Admin`) | Welche Gruppen welche Rolle erhalten |
| [`DirectoryProtection`](#directoryprotection) | bei OpenLDAP | Gruppen, die nur ein Admin ändern darf |
| [`Database`](#database-und-connectionstrings) | **ja** (`Provider`) | Welche Datenbank |
| [`ConnectionStrings`](#database-und-connectionstrings) | **ja** bei PostgreSQL | Wo sie sich befindet |
| [`Auth`](#auth) | nein | Selbstregistrierung |
| [`Cors`](#cors) | wenn die Konsole nicht auf localhost läuft | Welche Websites die API aufrufen dürfen |
| [`ReverseProxy`](#reverseproxy) | hinter einem Proxy | Wessen `X-Forwarded-*`-Headern vertraut wird |
| [`Https`](#https) | wenn die API das Zertifikat hält | Weiterleitung HTTP → HTTPS |
| [`Console`](#console) | nein | Ausliefern der Konsole direkt über die API |
| [`Observability`](#observability) | nein | Log-Sinks und Korrelations-IDs |
| [`Serilog`](#serilog) | nein | Log-Level |

## `Jwt`

| Schlüssel | Standard | Beschreibung |
| --- | --- | --- |
| `Jwt:Key` | keiner, **erforderlich** | HMAC-SHA256-Signaturschlüssel für Bearer-Tokens. Mindestens 32 Bytes (UTF-8). Generieren mit `openssl rand -base64 48`. |
| `Jwt:Issuer` | `Nelsar.Axia.Api` | Wird in jedes Token geschrieben und bei der Rückkehr vorausgesetzt. |
| `Jwt:Audience` | `Nelsar.Axia.Api` | Dasselbe für den Audience-Claim. |
| `Jwt:ExpiresInMinutes` | `60` | Lebensdauer des Tokens. Tokens können nicht widerrufen werden; dies ist also die Zeitspanne, wie lange ein gestohlenes Token nutzbar bleibt. Das Deaktivieren des Kontos im Verzeichnis beendet dessen Sitzung früher, innerhalb von 30 Sekunden (siehe [Zugriffskontrolle](access-control.md#sitzungen-und-tokens)). |

Beim Start abgelehnt: fehlender Schlüssel, ein Schlüssel, der `CHANGE_ME` (den veröffentlichten
Platzhalter) enthält, ein Schlüssel unter 32 Bytes, ein leerer `Issuer` oder eine leere `Audience`,
eine Lebensdauer unter einer Minute.

Eine Änderung des Schlüssels meldet alle ab: Bestehende Tokens sind nicht mehr gültig.

## `Encryption`

| Schlüssel | Standard | Beschreibung |
| --- | --- | --- |
| `Encryption:Key` | keiner, **erforderlich** | Base64 eines 16-, 24- oder 32-Byte-AES-Schlüssels. Wird mit AES-GCM zur Verschlüsselung der Bind-Passwörter von in der Datenbank gespeicherten Verzeichnissen verwendet. Generieren mit `openssl rand -base64 32`. |

Beim Start abgelehnt: fehlend, `CHANGE_ME`-Platzhalter, kein gültiges Base64 oder falsche Länge.

Es gibt kein Rotationsverfahren. Mit einem anderen Schlüssel wird jedes gespeicherte Bind-Passwort
unlesbar; die betroffenen Verzeichnisse melden dies (statt abzustürzen), bis jedes Passwort erneut
eingegeben wird.

## `Ldap`

Das Standardverzeichnis, das von jeder Anfrage verwendet wird, die kein anderes benennt.

| Schlüssel | Standard | Beschreibung |
| --- | --- | --- |
| `Ldap:Server` | leer | Hostname oder Adresse. Für LDAPS und StartTLS muss er mit einem Namen im Zertifikat des Servers übereinstimmen. Leer bedeutet, dass es kein Standardverzeichnis gibt (alle Verzeichnisse stammen aus der Datenbank); eine Anmeldung ohne Verzeichnis antwortet dann mit `502` „no server configured“. |
| `Ldap:Security` | `Ldaps` | `Ldaps` (TLS ab dem ersten Byte), `StartTls` (unverschlüsselte Verbindung wird hochgestuft; schlägt fehl, statt unverschlüsselt fortzufahren) oder `None` (unverschlüsseltes LDAP; jedes Passwort wird lesbar über das Netzwerk übertragen; wird bei jeder Verbindung als Warnung protokolliert). |
| `Ldap:Port` | `636` für `Ldaps`; `389` für `StartTls`/`None` | Für den Standardport leer lassen. Ein Port, der dem Modus widerspricht, stoppt den Start (LDAPS auf 389, StartTLS/None auf 636). `3268`/`3269` (Global Catalog) werden akzeptiert, sind aber **schreibgeschützt**: Jeder Schreibvorgang wird abgelehnt. |
| `Ldap:TrustedCaCertificatePath` | leer | PEM- oder DER-Datei mit einer CA (oder dem eigenen Zertifikat eines selbstsignierten Servers), der zusätzlich zum Betriebssystemspeicher vertraut wird. Gilt für jedes `StandardLdap`-Verzeichnis, einschließlich derer in der Datenbank. Der Hostname wird weiterhin geprüft; die Überprüfung lässt sich nicht abschalten. Eine nicht lesbare Datei stoppt den Start. |
| `Ldap:BaseDn` | leer | Wo Suchen beginnen. Außerdem der Ort, an dem **neue Konten angelegt werden** (siehe [Verzeichnisse](directories.md#was-die-anwendung-schreibt)). |
| `Ldap:AdminUsername` | leer | Das Bind-Konto: ein DN (`cn=admin,dc=example,dc=org`) oder für AD ein UPN (`svc-axia@corp.example.com`). Jeder Vorgang wird damit ausgeführt. Es kann niemals über die Anwendung geändert werden; dieser Schutz erkennt es am DN oder an seinen Anmeldeattributen. Vermeiden Sie daher die Form `DOMAIN\name`, die AD zwar akzeptiert, der Schutz aber nicht abgleichen kann. |
| `Ldap:AdminPassword` | leer | Dessen Passwort. Halten Sie es in der Produktion aus Dateien heraus: `Ldap__AdminPassword`. |
| `Ldap:UserSearchFilter` | `(&(objectClass=person)(\|(uid={0})(sAMAccountName={0})(userPrincipalName={0})(mail={0})))` | Wie ein bei der Anmeldung eingegebener Anmeldename zuerst gesucht wird. `{0}` wird durch den maskierten Anmeldenamen ersetzt. Der Standard deckt OpenLDAP (`uid`), AD (`sAMAccountName`, `userPrincipalName`) und E-Mail ab. Findet er nichts, versucht die API außerdem `mail`, `userPrincipalName`, `sAMAccountName` und `uid` einzeln (siehe [Verzeichnisse](directories.md#konten)), sodass eine Einschränkung dieses Filters allein nicht verhindert, dass sich Personen damit anmelden. |
| `Ldap:ProviderType` | `StandardLdap` | `StandardLdap` (jedes Betriebssystem, jedes LDAP-v3-Verzeichnis) oder `ActiveDirectory` (nur Windows; Start wird anderswo verweigert; keine Gruppenverwaltung). |
| `Ldap:UserSearchPageSize` | `500` | Seitengröße für verzeichnisweite Auflistungen (RFC 2696 Paged Results). Halten Sie sie auf oder unter dem eigenen Limit des Servers (AD: `MaxPageSize`, standardmäßig 1000). |
| `Ldap:ConnectTimeoutSeconds` | `10` | Wie lange gewartet wird, bis ein Verzeichnis eine Verbindung annimmt, einschließlich des TLS-Handshakes. 1 bis 300; alles andere stoppt den Start. Gilt für jedes Verzeichnis, einschließlich derer in der Datenbank; ein Abschnitt `Ldap:Providers:{id}` kann einen eigenen Wert setzen. |
| `Ldap:OperationTimeoutSeconds` | `30` | Wie lange auf die Antwort eines Verzeichnisses auf einen einzelnen Vorgang gewartet wird – ein Bind, eine Seite einer Suche, ein Schreibvorgang – sowie das Zeitlimit, das jede Suche an den Server übergibt. 1 bis 300. Gleicher Geltungsbereich wie oben. Ein Verzeichnis, das nicht rechtzeitig antwortet, wird als nicht verfügbar (`502`) gemeldet. |

### `Ldap:Providers:{id}`

Zusätzliche Verzeichnisse, die in der Konfiguration statt in der Datenbank deklariert werden und über
`X-LDAP-Provider-Id: {id}` ausgewählt werden. Jedes verwendet dieselben Schlüssel wie `Ldap`, plus:

| Schlüssel | Beschreibung |
| --- | --- |
| `Ldap:Providers:{id}:Servers` | Kommagetrennte Hosts, die der Reihe nach getestet werden (Failover). Fällt auf `Server` zurück. |

Diese werden erst geprüft, wenn eine Anfrage eines benennt; ein fehlerhaftes wird dann gemeldet,
nicht beim Start. Die Verzeichnisauswahl der Konsole listet nur Verzeichnisse auf, die in der
Datenbank gespeichert sind.

## `RoleMappings`

| Schlüssel | Standard | Beschreibung |
| --- | --- | --- |
| `RoleMappings:GroupDns:{Role}` | keiner; **`Admin` erforderlich** | Vollständiger DN der Verzeichnisgruppe, deren Mitglieder `{Role}` erhalten. Rollen: `Admin`, `UserCreator`, `UserEditor`, `UserDeleter`. |
| `RoleMappings:AllowMappingsByName` | `false` | Ob alte Zuordnungen, die eine Gruppe nur nach ihrem CN benennen, zählen. **Aus lassen**: Eine solche Zuordnung trifft auf jede Gruppe dieses Namens überall im Verzeichnis zu. |

Bei jedem Start:

- **Frische Datenbank**: Pro Eintrag in `GroupDns` wird eine globale Zuordnung erstellt.
- **Bestehende Datenbank**: Jede globale Zuordnung, die für eine hier aufgeführte Rolle noch nach
  Namen geschrieben ist, wird **einmalig** in den angegebenen DN umgewandelt und gespeichert. Ein
  späteres Ändern von `GroupDns` verschiebt eine Zuordnung, die bereits ein DN ist, nicht;
  bearbeiten Sie sie unter *Rollenzuordnungen* oder über die API.
- Für jede noch nach Namen geschriebene Zuordnung wird bei jedem Start ein Fehler protokolliert.
- **Der Start wird verweigert**, wenn keine Zuordnung Admin per DN gewährt (außer
  `AllowMappingsByName` ist aktiviert).

Beim Start abgelehnt: ein unbekannter Rollenname oder ein Wert, der kein wohlgeformter DN ist.

Die API prüft, ob jeder Wert ein wohlgeformter DN ist, nicht ob die Gruppe existiert. Ein falscher DN
startet problemlos und gewährt die Rolle niemandem.

## `DirectoryProtection`

| Schlüssel | Standard | Beschreibung |
| --- | --- | --- |
| `DirectoryProtection:ProtectedGroups` | `[]` | DNs von Gruppen, die zusammen mit ihren Mitgliedern nur ein Aufrufer ändern darf, der **jede** Berechtigung besitzt. |

Active Directory, ob von Windows oder Samba, benötigt hier nichts: Die Anwendung erkennt dessen
geschützte Gruppen anhand der SID – Domain Admins, Enterprise Admins, Administrators und die übrigen
– und schützt sie sowie ihre Mitglieder, unabhängig von der Verschachtelungstiefe. OpenLDAP
kennzeichnet nichts; listen Sie daher die Gruppen auf, die jemanden zum Administrator des
Verzeichnisses machen, sowie die Gruppe, die Admin zugeordnet ist.

## `Database` und `ConnectionStrings`

Wo die API aufbewahrt, was nicht im Verzeichnis liegt: die Verzeichnisse, zu denen sie sich
verbindet, Rollenzuordnungen, Rollenberechtigungen, Rate-Limits und das Audit-Log.

| Schlüssel | Standard | Beschreibung |
| --- | --- | --- |
| `Database:Provider` | keiner, **erforderlich** | `PostgreSql` oder `Sqlite`, in beliebiger Groß-/Kleinschreibung. |
| `ConnectionStrings:DefaultConnection` | **erforderlich** bei `PostgreSql`; `Data Source=nelsar-axia.db` bei `Sqlite` | Der Connection-String in der Form, die der Treiber des Providers erwartet. |

**PostgreSQL** ist die Datenbank für eine Produktivbereitstellung. Jede unterstützte
PostgreSQL-Version funktioniert; der Schnellstart und die CI verwenden Version 17. Das Konto muss
beim ersten Start sowie immer dann, wenn ein Upgrade eine Migration mitbringt, Tabellen in seiner
Datenbank anlegen dürfen:

```bash
Database__Provider=PostgreSql
ConnectionStrings__DefaultConnection="Host=db.internal;Database=nelsar_axia;Username=nelsar_axia;Password=…;SSL Mode=VerifyFull"
```

Verwenden Sie `SSL Mode=VerifyFull`, wann immer der Server auf einem anderen Host läuft.
GSS-Verschlüsselung ist ausgeschaltet, sofern der Connection-String sie nicht benennt
(`GSS Encryption Mode=Prefer`): Das Image der API enthält keine Kerberos-Bibliothek, und der Treiber
würde sonst bei jeder neuen Verbindung danach suchen.

**SQLite** hält alles in einer Datei und benötigt keinen Server. Die Unit-Tests laufen damit, und
es bleibt eine Option für eine einzelne kleine Instanz oder zum Ausführen der API aus dem Quellcode
ohne Datenbankserver. Relative Pfade beziehen sich auf das Arbeitsverzeichnis:

```bash
Database__Provider=Sqlite
ConnectionStrings__DefaultConnection="Data Source=/data/nelsar-axia.db"
```

Es gibt keinen Standard-Provider. Versionen vor 0.3 verwendeten SQLite ohne ausdrückliche Angabe,
sodass eine für eine solche Version geschriebene Konfiguration eine SQLite-Datei und keinen Provider
benennt. Statt zu raten, stoppt die API und teilt dies mit: Setzen Sie `Sqlite`, um mit dieser
Datei fortzufahren, oder kopieren Sie sie zuerst nach PostgreSQL – siehe
[Umzug auf eine andere Datenbank](operations.md#umzug-auf-eine-andere-datenbank).

Migrationen werden beim Start automatisch angewendet, für jede Datenbank aus ihrem eigenen Satz.

## `Auth`

| Schlüssel | Standard | Beschreibung |
| --- | --- | --- |
| `Auth:AllowSelfRegistration` | `false` | Ob `POST /api/v1/auth/register` ein Verzeichniskonto für einen nicht authentifizierten Aufrufer anlegt. Aus, und es lohnt sich, es aus zu lassen: Davor steht nur der Rate-Limiter. Administratoren legen Konten mit `POST /api/v1/users` an. |

## `Cors`

Welche Websites die API aus einem Browser aufrufen dürfen.

| Schlüssel | Standard | Beschreibung |
| --- | --- | --- |
| `Cors:AllowedOrigins` | `[]` | Reine Origins: `https://host[:port]`, kein Pfad, kein abschließender Schrägstrich, kein Platzhalter. **Leer bedeutet nur Loopback** (`localhost`, `127.0.0.1`, beliebiger Port). Die Angabe einer beliebigen Origin ersetzt den Loopback-Standard; listen Sie beides auf, wenn Sie beides benötigen. |
| `Cors:AllowAnyOrigin` | `false` | Jede Website zulassen. `*` in der Liste wird abgelehnt; dieser Schalter ist der einzige Weg, damit es eine bewusste Entscheidung bleibt. |

Beim Start abgelehnt: ein Eintrag mit einem Pfad, einem abschließenden Schrägstrich, einem
Platzhalter oder ein leerer Eintrag.

CORS entscheidet, welche Webseiten eine Antwort im Browser lesen dürfen. Es ist keine
Netzwerkkontrolle und bewirkt gegen Nicht-Browser-Clients nichts.

Wenn die Konsole unter derselben Origin wie die API ausgeliefert wird, wie im nginx des
Schnellstarts, ist CORS überhaupt nicht beteiligt.

## `ReverseProxy`

| Schlüssel | Standard | Beschreibung |
| --- | --- | --- |
| `ReverseProxy:KnownProxies` | `[]` | Proxy-IP-Adressen, deren `X-Forwarded-For` und `X-Forwarded-Proto` vertraut wird. |
| `ReverseProxy:KnownNetworks` | `[]` | Dasselbe als CIDR-Bereiche (`10.0.0.0/8`). |

Solange der Proxy nicht benannt ist, scheint jede Anfrage von der Adresse des Proxys zu kommen: ein
einziger Rate-Limit-Bucket, den sich alle teilen, und die Adresse des Proxys im Audit-Log. Die
Angabe einer Adresse, die nicht wirklich Ihr Proxy ist, ermöglicht es Aufrufern, ihren eigenen
Rate-Limit-Bucket zu wählen.

## `Https`

| Schlüssel | Standard | Beschreibung |
| --- | --- | --- |
| `Https:RedirectToHttps` | `false` | Unverschlüsseltes HTTP auf HTTPS umleiten. Hinter einem TLS-terminierenden Proxy ausgeschaltet lassen, da dieser HTTP mit der API spricht und auf sich selbst umgeleitet würde. Einschalten, wenn die API das Zertifikat hält. |

HSTS wird außerhalb von Development in jedem Fall gesendet.

Die API lauscht dort, wo es ASP.NET Core vorgegeben wird: `ASPNETCORE_URLS` oder
`ASPNETCORE_HTTP_PORTS` (das Container-Image verwendet standardmäßig Port `8080`) oder das
Launch-Profil in der Entwicklung (`5063`).

## `Console`

| Schlüssel | Standard | Beschreibung |
| --- | --- | --- |
| `Console:Path` | nicht gesetzt | Der Ordner mit der gebauten Konsole (`index.html` und `assets/`). Relative Pfade beziehen sich auf den Ordner, in dem sich die Binärdateien der API befinden. |

Ist der Wert nicht gesetzt, liefert die API die Konsole aus, wenn ein Ordner `wwwroot` mit einer
`index.html` neben ihren Binärdateien liegt, und nur die API, wenn keiner vorhanden ist – das
Container-Image und ein Entwicklungs-Checkout haben keinen, und für sie ändert sich nichts. Ist er
gesetzt, muss der Ordner die Konsole enthalten, sonst stoppt der Start.

Das Ausliefern der Konsole über die API macht einen Prozess auf einem Port zur gesamten Anwendung,
ohne nginx – für ein installiertes Paket oder einen Windows-Dienst. Die Dateien der Konsole erhalten
die Header, die das nginx des Konsolen-Images sendet (seine `Content-Security-Policy`,
`Cross-Origin-Opener-Policy`, `Permissions-Policy` und die übrigen); alles unter `/api/` behält
die eigenen Header der API. Dateien unter `/assets/` sind nach ihrem Inhalt benannt und dürfen
dauerhaft gecacht werden; `index.html` wird bei jedem Laden erneut validiert, sodass ein Upgrade
Browser sofort erreicht.

Die Konsole muss so gebaut werden, dass sie die API unter ihrer eigenen Origin aufruft, und dann
zusammen mit der API veröffentlicht werden:

```bash
cd frontend && VITE_API_SAME_ORIGIN=true npm run build && cd ..
dotnet publish Nelsar.Axia.Api -c Release -o publish -p:AxiaConsoleDist=../frontend/dist
```

`publish/wwwroot` enthält dann die Konsole.

Beim Start als Windows-Dienst oder systemd-Unit meldet die API an den Dienst-Manager. Als
Windows-Dienst ist ihr Arbeitsverzeichnis der Ordner ihrer Binärdateien, sodass relative Pfade in
der Konfiguration – `Observability:File:Path`, eine SQLite-Datenbank – von dort ausgehen und nicht
von `System32`.

## `Observability`

| Schlüssel | Standard | Beschreibung |
| --- | --- | --- |
| `Observability:ApplicationName` | `Nelsar.Axia.Api` | Wird jedem Log-Ereignis angefügt. |
| `Observability:Console:Enabled` | `true` | Nach stdout protokollieren. |
| `Observability:Console:Json` | `true` | Kompaktes JSON (für Collectors). `false` liefert lesbare Zeilen, wobei Steuerzeichen in Werten als Escape-Sequenzen (`\n`, `\u001b`) geschrieben werden, damit ein Wert keine neue Zeile beginnen kann; das Development-Beispiel nutzt dies. |
| `Observability:File:Enabled` | `true` | Rollierender Datei-Sink, kompaktes JSON, eine Datei pro Tag. |
| `Observability:File:Path` | `logs/axia-.json` | Dateinamensmuster; das Datum steht vor der Erweiterung. In einem Container einhängen. |
| `Observability:File:RetainedFileCountLimit` | `14` | Anzahl der Tage, für die Dateien aufbewahrt werden. |
| `Observability:File:FileSizeLimitBytes` | `134217728` (128 MB) | Limit pro Datei; wechselt bei Erreichen auf eine neue Datei. |
| `Observability:Logstash:Enabled` | `false` | An den HTTP-Input von Logstash senden. |
| `Observability:Logstash:Uri` | keiner | z. B. `http://logstash:8080`. |
| `Observability:Logstash:QueueLimitBytes` | `33554432` (32 MB) | Puffer im Arbeitsspeicher; älteste Ereignisse werden verworfen, statt die API zu blockieren. |
| `Observability:Logstash:BatchSizeLimitBytes` | `5242880` (5 MB) | Pro Anfrage. |
| `Observability:Logstash:BatchPostingLimit` | `1000` | Ereignisse pro Anfrage. |
| `Observability:Logstash:PeriodSeconds` | `2` | Flush-Intervall. |
| `Observability:Loki:Enabled` | `false` | An Grafana Loki senden. |
| `Observability:Loki:Uri` | keiner | Basis-URI, z. B. `http://loki:3100`; `/loki/api/v1/push` wird angehängt. |
| `Observability:Loki:Labels` | `{}` | Statische Labels. Wenige verwenden und Kardinalität niedrig halten. |
| `Observability:Loki:Username` / `Password` / `Tenant` | keiner | Für ein Loki hinter einem Gateway. Das Passwort über die Umgebung bereitstellen. |
| `Observability:Correlation:HeaderName` | `X-Correlation-ID` | Anfrage-Header, aus dem eine eingehende Korrelations-ID gelesen wird, und Antwort-Header, in dem sie zurückgegeben wird. |

Es können mehrere Sinks gleichzeitig aktiv sein. Den Datei-Sink unter einem Shipper aktiv zu
lassen stellt sicher, dass das Log einen Ausfall des Shippers übersteht.

## `Serilog`

Hier werden nur Log-Level gelesen; Sinks werden unter `Observability` gewählt.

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

Die drei Overrides sind zugleich die eingebauten Standardwerte. Das SQL von EF Core wird auf
Warning gehalten, weil Verzeichnis-Bind-DNs und die Spalte für verschlüsselte Geheimnisse durch
diese Anweisungen laufen.

## Ungenutzte Schlüssel

`LdapBootstrap:EncryptedBindPasswordExample` im Development-Beispiel wird von nichts gelesen.
`AllowedHosts` ist die Host-Filterung von ASP.NET Core (standardmäßig `*`).

## In der Datenbank gespeicherte Einstellungen

Einige Konfigurationen liegen in der Datenbank und werden über die API oder die Konsole ohne
Neustart geändert:

| Was | Wo | Übernommen |
| --- | --- | --- |
| Zusätzliche Verzeichnisse | `/api/v1/providers` | innerhalb von 30 s (Auflösungs-Cache) |
| Rollenzuordnungen | `/api/v1/role-mappings` | innerhalb von 30 s (Berechtigungs-Cache) |
| Was jede Rolle tun darf | `/api/v1/roles` | innerhalb von 30 s |
| Rate-Limits | `/api/v1/rate-limit-settings` | innerhalb von 30 s, sobald neue Zeitfenster beginnen |

## Was den Start verhindert

| Log-Meldung (gekürzt) | Lösung |
| --- | --- |
| `Jwt:Key is not set` / `…still the placeholder…` / `…shorter than 32 bytes…` | Einen generieren: `openssl rand -base64 48`. |
| `Encryption:Key is not set` / `…not valid base64` / `…decodes to N bytes…` | Einen generieren: `openssl rand -base64 32`. |
| `Database:Provider is not set` | `PostgreSql` mit einem Connection-String, oder `Sqlite`, um eine Datenbank aus 0.2 oder früher weiterzuführen. Siehe [Database](#database-und-connectionstrings). |
| `Database:Provider is PostgreSql, and ConnectionStrings:DefaultConnection is not set` | Den Server angeben. |
| `Ldap:Security is Ldaps … and Ldap:Port is 389…` | 636 verwenden, oder `Security: StartTls`, oder (bewusst) `None`. |
| `Ldap:ProviderType is ActiveDirectory, which cannot use StartTls` | `Ldaps` oder `StandardLdap` verwenden. |
| `ActiveDirectory … Windows` | Unter Linux/macOS `StandardLdap` verwenden. |
| `RoleMappings:GroupDns names the role 'X', which does not exist` | Rollen sind `Admin`, `UserCreator`, `UserEditor`, `UserDeleter`. |
| `RoleMappings:GroupDns:X is '…', which is not a distinguished name` | Den vollständigen DN angeben. |
| `No role mapping grants the Admin role by distinguished name…` | `RoleMappings:GroupDns:Admin` setzen. |
| ein beanstandeter Eintrag aus `Cors:AllowedOrigins` mit seiner korrigierten Form | Eine reine Origin verwenden. |
| ein Problem mit `TrustedCaCertificatePath` | Auf eine lesbare PEM-/DER-Datei verweisen. |
| `Console:Path is '…', and '…' has no index.html` | Auf die gebaute Konsole (`frontend/dist`) verweisen oder entfernen, um nur die API auszuliefern. |

[Fehlerbehebung](troubleshooting.md) enthält weiteres, einschließlich Fehlern nach dem Start.
