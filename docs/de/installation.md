---
title: Installation
parent: Deutsch
nav_order: 3
lang: de
description: >-
  Voraussetzungen und Abhängigkeiten von Nelsar.Axia sowie die drei Wege zu einer laufenden
  Instanz: Docker-Schnellstart, aus dem Quellcode gegen Ihr Verzeichnis oder gegen ein lokales
  Testverzeichnis.
---

# Installation

Drei Wege zu einer laufenden Instanz, vom schnellsten bis zum praxisnächsten Setup:

1. [Docker-Schnellstart](#weg-1-docker-schnellstart): API, Konsole und ein Demo-OpenLDAP, ein
   Befehl. Zum Ausprobieren.
2. [Aus dem Quellcode, gegen Ihr Verzeichnis](#weg-2-aus-dem-quellcode-gegen-ihr-verzeichnis): API und
   Konsole laufen aus dem Arbeitsverzeichnis gegen einen bereits vorhandenen AD- oder LDAP-Server.
3. [Aus dem Quellcode, gegen das lokale Testverzeichnis](#weg-3-aus-dem-quellcode-gegen-das-lokale-testverzeichnis):
   dasselbe, gegen ein temporäres OpenLDAP mit AD-Struktur in Docker. Für die Entwicklung.

Für den Produktivbetrieb gibt es eine eigene Seite: [Produktivbereitstellung](production.md). Unter Windows steht außerdem
ein MSI-Installationsprogramm zur Verfügung, das Nelsar.Axia ohne Docker als Dienst installiert: [Windows-Installationsprogramm](installation-windows.md).

## Voraussetzungen

### Benötigte Komponenten nach Weg

| | Schnellstart | Aus dem Quellcode | Lokales Testverzeichnis |
| --- | --- | --- | --- |
| Docker Engine mit Compose v2 | **ja** | — | **ja** |
| .NET SDK 10 | — | **ja** | **ja** |
| Node.js 22 (oder 20.19+) und npm | — | **ja** | **ja** |
| Ein erreichbarer LDAP-/AD-Server | — | **ja** | — (mitgeliefert) |
| PostgreSQL | — (mitgeliefert) | **ja**, oder SQLite, oder die Instanz in `deploy/dev` | — (mitgeliefert) |
| OpenLDAP-Client-Tools (`ldapsearch`, `ldapadd`) | — | optional | optional, zum Inspizieren des Verzeichnisses |
| Python 3 | — | — | nur zum Neugenerieren von Testdaten |
| `openssl` | — | zum Erzeugen von Schlüsseln | zum Erzeugen von Schlüsseln |

Versionen, mit denen das Projekt gebaut und getestet wird:

| Abhängigkeit | Version | Hinweise |
| --- | --- | --- |
| .NET SDK | 10.0 (10.0.112) | `global.json` ist nicht gepinnt; jedes 10.0-SDK sollte funktionieren. |
| ASP.NET Core Runtime | 10.0 | Zum Ausführen eines veröffentlichten Builds ohne SDK. |
| Node.js | 22 (20.19+ funktioniert) | Vite 8 benötigt 20.19 oder 22.12 und neuer. CI und das Docker-Image der Konsole bauen auf Node 22. |
| Docker / Compose | Compose v2 (`docker compose`, nicht `docker-compose`) | |
| OpenLDAP-Image (Schnellstart, Dev) | `osixia/openldap:1.5.0` | |
| PostgreSQL | 17 (`postgres:17-alpine` im Schnellstart, in Dev und in der CI) | Jede unterstützte Version sollte funktionieren. |
| nginx-Image (Konsolen-Container) | `nginxinc/nginx-unprivileged:1.27-alpine` | |

### Betriebssystem

- **Linux, macOS, Windows**: alle problemlos geeignet für die API mit `ProviderType=StandardLdap`.
- **Nur Windows**: `ProviderType=ActiveDirectory`. Auf jedem anderen Betriebssystem verweigert die API damit den
  Start. `StandardLdap` kommuniziert genauso gut mit Active Directory und ist die empfohlene Wahl.

### Bibliotheken, von denen die API abhängt

Werden automatisch durch `dotnet restore` wiederhergestellt; hier aufgeführt, damit Sie wissen, was Sie ausführen.

| Paket | Verwendet für |
| --- | --- |
| `Novell.Directory.Ldap.NETStandard` 3.6 | LDAP für den `StandardLdap`-Provider |
| `System.DirectoryServices` (+ `.AccountManagement`) 10.0 | den reinen Windows-Provider `ActiveDirectory` |
| `Npgsql.EntityFrameworkCore.PostgreSQL` 10.0 | die Datenbank unter PostgreSQL |
| `Microsoft.EntityFrameworkCore.Sqlite` 10.0 | die Datenbank unter SQLite |
| `Microsoft.AspNetCore.Authentication.JwtBearer` 10.0 | Bearer-Tokens |
| `MediatR` 12, `FluentValidation` 12 | Use-Case-Pipeline und Validierung |
| `Serilog.AspNetCore` 10, `Serilog.Sinks.Http`, `Serilog.Sinks.Grafana.Loki` | strukturiertes Logging und Log-Versand |
| `Swashbuckle.AspNetCore` 6.6 | Swagger-UI (nur im Entwicklungsmodus) |

Die Konsole: React 19, TypeScript 7, Vite 8. Zur Laufzeit nichts weiter.

### Netzwerk

| Von | Nach | Port | Zweck |
| --- | --- | --- | --- |
| Browser | Konsole | 5500 (Dev) / 8080 (Container) | die Benutzeroberfläche |
| Browser | API | 5063 (Dev) | die Konsole ruft die API in der Entwicklung direkt auf; im Container-Setup leitet nginx stattdessen `/api/` als Proxy weiter |
| API | Verzeichnis | 636 (LDAPS, Standard), 389 (StartTLS oder unverschlüsselt), 3268/3269 (Global Catalog, schreibgeschützt) | jeder Vorgang |
| API | PostgreSQL | 5432 | eigener Zustand; entfällt bei SQLite |
| API | Logstash / Loki | wie konfiguriert | nur wenn der Log-Versand aktiviert ist |

Weitere ausgehende Verbindungen stellt die API nicht her.

## Weg 1: Docker-Schnellstart

Benötigt Docker mit Compose v2 und sonst nichts.

```bash
git clone https://github.com/Nelsar/Axia.git
cd Axia
docker compose up
```

Beim ersten Start werden die veröffentlichten Images der API und der Konsole aus der GitHub Container
Registry für amd64 und arm64 heruntergeladen. `docker compose up --build` baut sie stattdessen aus dem ausgecheckten Quellcode,
was einige Minuten dauert; das geschieht auch, wenn die in `docker-compose.yml` genannte Version noch nicht
veröffentlicht wurde. Sobald die API `Now listening on` protokolliert, öffnen Sie <http://localhost:8080>.

Jedes Demo-Passwort lautet `Axia-Demo-1`:

| Anmeldung | Rolle |
| --- | --- |
| `admin.demo` | Admin |
| `creator.demo` | UserCreator |
| `editor.demo` | UserEditor |
| `user.demo` | User |

Was `docker compose up` startet (siehe
[`docker-compose.yml`](https://github.com/Nelsar/Axia/blob/main/docker-compose.yml)):

| Dienst | Aufgabe |
| --- | --- |
| `init` | Läuft vor den anderen Diensten. Erzeugt eine CA und ein Zertifikat für das Verzeichnis, `Jwt__Key` und `Encryption__Key` der API sowie das Datenbankpasswort in Docker-Volumes. Erstellt nur fehlende Elemente, sodass sie über Neustarts hinweg erhalten bleiben. |
| `openldap` | OpenLDAP mit den Demo-Daten aus [`deploy/quickstart/bootstrap.ldif`](https://github.com/Nelsar/Axia/blob/main/deploy/quickstart/bootstrap.ldif), nur LDAPS, nicht auf dem Host veröffentlicht. |
| `postgres` | PostgreSQL 17, die Datenbank der API im Volume `db-data`. Nicht auf dem Host veröffentlicht. |
| `api` | Die API: `ghcr.io/nelsar/axia-api` oder mit `--build` aus dem Arbeitsverzeichnis. Erreicht das Verzeichnis über LDAPS und prüft dessen Zertifikat. |
| `console` | `ghcr.io/nelsar/axia-console`: nginx, das die gebaute Konsole auf `127.0.0.1:8080` bereitstellt und `/api/` an die API weiterleitet. Der einzige veröffentlichte Dienst. |

Der Port lässt sich über `CONSOLE_PORT=9090 docker compose up` und die Version der Images über
`AXIA_VERSION=x.y.z docker compose up` ändern.

`docker compose down` stoppt die Umgebung; `docker compose down -v` löscht außerdem das Verzeichnis, seine
Zertifikate, die Schlüssel und die Datenbank.

Ein Schnellstart aus Version 0.2 oder früher speicherte seine Datenbank in SQLite im Volume `api-data`, das
nicht mehr verwendet wird; die neue Instanz startet leer. [Wechsel zu einer anderen Datenbank](operations.md#moving-to-another-database)
zeigt, wie Sie die alte Datenbank übernehmen können.

Das Verzeichnis des Schnellstarts ist nur innerhalb von Docker erreichbar. Um die API aus dem Quellcode gegen ein
Verzeichnis auf Ihrem Rechner auszuführen, verwenden Sie Weg 3.

## Weg 2: Aus dem Quellcode, gegen Ihr Verzeichnis

### 1. Quellcode abrufen und Abhängigkeiten wiederherstellen

```bash
git clone https://github.com/Nelsar/Axia.git
cd Axia
dotnet restore
npm --prefix frontend ci
```

### 2. Konfigurationsdateien erstellen

Die API liest `Nelsar.Axia.Api/appsettings.json` und im Entwicklungsmodus zusätzlich
`appsettings.Development.json` darüber. Keine der beiden Dateien liegt im Repository, da beide
Geheimnisse enthalten. Starten Sie mit den Beispielvorlagen:

```bash
cp Nelsar.Axia.Api/appsettings.json.example Nelsar.Axia.Api/appsettings.json
cp Nelsar.Axia.Api/appsettings.Development.json.example Nelsar.Axia.Api/appsettings.Development.json
```

### 3. Die beiden Schlüssel generieren

```bash
openssl rand -base64 48   # Jwt:Key: Schlüssel zum Signieren von Tokens, mindestens 32 Bytes
openssl rand -base64 32   # Encryption:Key: AES-Schlüssel für gespeicherte Bind-Passwörter
```

Tragen Sie den ersten Wert unter `Jwt:Key` und den zweiten unter `Encryption:Key` ein. Die API verweigert den Start,
wenn einer der beiden fehlt, zu kurz oder ungültig formatiert ist oder noch den Platzhalter aus der Beispieldatei enthält.

> Bewahren Sie `Encryption:Key` auf, sobald er verwendet wird. Bind-Passwörter von Verzeichnissen, die in der Datenbank
> gespeichert sind, werden damit verschlüsselt; ein anderer Schlüssel macht jedes einzelne davon unlesbar, bis es erneut
> eingegeben wird.

### 4. Datenbank bereitstellen

Das Development-Beispiel verweist auf PostgreSQL in `deploy/dev`, wofür lediglich Docker benötigt wird:

```bash
docker compose -f deploy/dev/docker-compose.ldap.yml up -d --wait postgres
```

Für einen eigenen Server setzen Sie `ConnectionStrings:DefaultConnection` in
`appsettings.Development.json` entsprechend. Um ganz ohne Datenbankserver zu arbeiten, verwenden Sie SQLite:

```jsonc
"Database": { "Provider": "Sqlite" },
"ConnectionStrings": { "DefaultConnection": "Data Source=nelsar-axia-dev.db" }
```

Die API erstellt ihre Tabellen beim ersten Start. Siehe
[Konfiguration](configuration.md#database-and-connectionstrings).

### 5. Auf Ihr Verzeichnis verweisen

Bearbeiten Sie den Abschnitt `Ldap`. Für Active Directory über LDAPS:

```jsonc
"Ldap": {
  "Server": "dc01.corp.example.com",        // muss mit einem Namen im Zertifikat des DC übereinstimmen
  "Security": "Ldaps",                       // Standardwert; Port 636
  "BaseDn": "DC=corp,DC=example,DC=com",
  "AdminUsername": "svc-axia@corp.example.com",
  "AdminPassword": "…",
  "ProviderType": "StandardLdap"
}
```

Für OpenLDAP mit StartTLS auf Port 389:

```jsonc
"Ldap": {
  "Server": "ldap.example.org",
  "Security": "StartTls",
  "BaseDn": "dc=example,dc=org",
  "AdminUsername": "cn=axia,ou=services,dc=example,dc=org",
  "AdminPassword": "…"
}
```

Wenn das Zertifikat des Verzeichnisses von einer internen CA ausgestellt wurde, der der Rechner nicht vertraut, fügen Sie
`"TrustedCaCertificatePath": "/path/to/ca.pem"` hinzu. Die Zertifikatsprüfung lässt sich nicht abschalten.

Jede Einstellung ist in der [Konfigurationsreferenz](configuration.md#ldap) beschrieben. Welche Rechte das Bind-Konto
benötigt, steht unter [Produktivbetrieb → Das Bind-Konto](production.md#the-bind-account).

### 6. Festlegen, wer die Administratoren sind

Die API startet erst, wenn mindestens eine Verzeichnisgruppe – angegeben über ihren vollständigen DN – der Rolle
`Admin` zugeordnet ist:

```jsonc
"RoleMappings": {
  "GroupDns": {
    "Admin":       "CN=Axia-Admins,OU=Groups,DC=corp,DC=example,DC=com",
    "UserCreator": "CN=Axia-Creators,OU=Groups,DC=corp,DC=example,DC=com",
    "UserEditor":  "CN=Axia-Editors,OU=Groups,DC=corp,DC=example,DC=com",
    "UserDeleter": "CN=Axia-Deleters,OU=Groups,DC=corp,DC=example,DC=com"
  }
}
```

Nur `Admin` ist erforderlich. Verwenden Sie den echten DN der Gruppe; die API prüft das Format, nicht ob die Gruppe
existiert. Mit einem falschen DN startet sie zwar problemlos, lässt aber niemanden als Administrator zu. Siehe
[Fehlerbehebung](troubleshooting.md#no-role-mapping-grants-the-admin-role).

Listen Sie bei OpenLDAP außerdem die Gruppen auf, deren Mitglieder das Verzeichnis selbst verwalten, sodass nur ein
Anwendungs-Admin sie ändern darf (AD markiert diese selbst):

```jsonc
"DirectoryProtection": { "ProtectedGroups": [ "cn=axia-admins,ou=groups,dc=example,dc=org" ] }
```

### 7. API starten

```bash
dotnet run --project Nelsar.Axia.Api --launch-profile http
```

Das Profil `http` setzt `ASPNETCORE_ENVIRONMENT=Development` und lauscht auf
<http://localhost:5063>. Beim ersten Start legt die API ihre Tabellen in der Datenbank an, wendet
Migrationen an und fügt Standardwerte ein. Die Swagger-UI ist im Entwicklungsmodus unter <http://localhost:5063/swagger> erreichbar.

Das Startprofil `https` läuft als **Production**: Es lädt `appsettings.Development.json` nicht
und stellt kein Swagger bereit.

### 8. Konsole starten

```bash
npm --prefix frontend run dev
```

Öffnen Sie <http://localhost:5500>. Die Konsole ruft die API standardmäßig unter `http://localhost:5063` auf; auf dem
Anmeldebildschirm gibt es ein Feld **API-Adresse**, um dies zu ändern. Die API akzeptiert Browser auf jedem Loopback-Port
ohne weitere Konfiguration. Das Feld existiert nur auf dem Entwicklungsserver: Die Konsole des
Docker-Images ruft die API immer über ihren eigenen Origin auf.

### 9. Anmelden

Melden Sie sich mit einem Konto aus Ihrem Verzeichnis an: einem Anmeldenamen (`uid`, `sAMAccountName`), einem
`userPrincipalName` oder einer E-Mail-Adresse, je nach `Ldap:UserSearchFilter`. Mitglieder der
Gruppe, die `Admin` zugeordnet ist, erhalten die Rolle `Admin`. Alle anderen erhalten `User`, bis weitere Zuordnungen
hinzugefügt werden.

## Weg 3: Aus dem Quellcode, gegen das lokale Testverzeichnis

[`deploy/dev`](https://github.com/Nelsar/Axia/tree/main/deploy/dev) enthält ein OpenLDAP für die
Entwicklung: veröffentlicht auf `127.0.0.1:389` über unverschlüsseltes LDAP, mit den Demo-Konten des Schnellstarts sowie
einer an Active Directory angelehnten Domäne mit rund 1.500 Konten, 2.000 Computern und 110 Gruppen – und einem
PostgreSQL auf `127.0.0.1:5432` für den eigenen Zustand der API. [Lokales Testverzeichnis](local-directory.md)
beschreibt, was darin enthalten ist.

1. Schritte 1–3 von Weg 2 (Quellcode, Konfigurationsdateien, Schlüssel).
2. Starten Sie das Verzeichnis und daneben die Datenbank:

   ```bash
   docker compose -f deploy/dev/docker-compose.ldap.yml up -d --wait
   ```

   Unter Linux stellen Sie `sudo` voran, falls Ihr Benutzer nicht in der Gruppe `docker` ist. Der erste Start
   lädt alle Daten und dauert etwa 40 Sekunden; `--wait` kehrt zurück, sobald dies abgeschlossen ist.

3. Verweisen Sie in `appsettings.Development.json` die API darauf:

   ```jsonc
   "Ldap": {
     "Server": "localhost",
     "Port": 389,
     "Security": "None",
     "BaseDn": "dc=example,dc=org",
     "AdminUsername": "cn=admin,dc=example,dc=org",
     "AdminPassword": "adminpassword",
     "UserSearchFilter": "(&(objectClass=person)(|(uid={0})(sAMAccountName={0})(userPrincipalName={0})(mail={0})))",
     "ProviderType": "StandardLdap"
   },
   "RoleMappings": {
     "GroupDns": {
       "Admin":       "cn=axia-admins,ou=groups,dc=example,dc=org",
       "UserCreator": "cn=axia-creators,ou=groups,dc=example,dc=org",
       "UserEditor":  "cn=axia-editors,ou=groups,dc=example,dc=org",
       "UserDeleter": "cn=axia-deleters,ou=groups,dc=example,dc=org"
     }
   },
   "DirectoryProtection": {
     "ProtectedGroups": [ "cn=axia-admins,ou=groups,dc=example,dc=org" ]
   }
   ```

   `Security: None` bedeutet unverschlüsseltes LDAP. Das ist hier nur akzeptabel, weil das Verzeichnis auf
   demselben Rechner läuft; die API protokolliert bei jeder Verbindung eine Warnung dazu.

4. Schritte 7–8 von Weg 2. Melden Sie sich als `admin.demo` / `Axia-Demo-1` an.

## Prüfen, ob es funktioniert

- `http://localhost:5063/swagger` lädt (nur im Entwicklungsmodus).
- `POST /api/v1/auth/login` mit einem Verzeichniskonto antwortet mit `200` und einem Token:

  ```bash
  curl -s -X POST http://localhost:5063/api/v1/auth/login \
       -H 'Content-Type: application/json' \
       -d '{"email":"admin.demo","password":"Axia-Demo-1"}'
  ```

  Das Feld heißt `email`, akzeptiert aber jeden Anmeldenamen, auf den der Suchfilter zutrifft.
- Das Dashboard der Konsole zeigt den angemeldeten Namen und die Rolle an.

Wenn die API beim Start abbricht, nennt die letzte Protokollzeile die fehlerhafte Einstellung. Siehe
[Fehlerbehebung](troubleshooting.md).
