---
title: Entwicklung
parent: Deutsch
nav_order: 13
lang: de
description: >-
  Architektur von Nelsar.Axia, Bauen, Testen und die Konventionen, die die Tests erzwingen.
---

# Entwicklung

Wie der Code aufgebaut ist, wie er gebaut und getestet wird und welche Konventionen für Änderungen gelten.
[CONTRIBUTING.md](https://github.com/Nelsar/Axia/blob/main/CONTRIBUTING.md) ist die Kurzfassung für
Pull Requests.

## Einrichtung

```bash
dotnet restore
npm --prefix frontend ci
cp Nelsar.Axia.Api/appsettings.json.example Nelsar.Axia.Api/appsettings.json
cp Nelsar.Axia.Api/appsettings.Development.json.example Nelsar.Axia.Api/appsettings.Development.json
docker compose -f deploy/dev/docker-compose.ldap.yml up -d --wait
```

Konfigurieren Sie anschließend die API für das lokale Verzeichnis wie unter [Installation, Weg 3](installation.md#weg-3-aus-dem-quellcode-gegen-das-lokale-testverzeichnis)
beschrieben und starten Sie:

```bash
dotnet run --project Nelsar.Axia.Api --launch-profile http     # API auf :5063, Swagger unter /swagger
npm --prefix frontend run dev                                   # Konsole auf :5500
```

`.claude/launch.json` beschreibt den Dev-Server der Konsole für Werkzeuge, die diese Datei auslesen.

## Architektur

```
Api ──► Application ──► Domain
 │           ▲
 └──► Infrastructure ──┘        (alle nutzen Contracts)
```

| Projekt | Enthält | Darf abhängen von |
| --- | --- | --- |
| `Nelsar.Axia.Domain` | Entitäten (`RoleMapping`, `Provider`, …), Wertobjekte (`DistinguishedName`, `Email`, `EncryptedSecret`), der Berechtigungskatalog, reine Services (`UserPatternGenerator`) | nichts |
| `Nelsar.Axia.Contracts` | DTOs, Request-/Response-Typen, Modulschnittstellen (`IUsersModule`, …), schichtübergreifende Exceptions | nichts |
| `Nelsar.Axia.Application` | Anwendungsfälle als MediatR-Commands und -Queries, Validatoren, Pipeline-Behaviours, Berechtigungs- und Rollenauflösung, `PrivilegeGuard` | Domain, Contracts |
| `Nelsar.Axia.Infrastructure` | LDAP-Provider, `DefaultLdapProviderFactory`, EF Core `AppDbContext` und `AxiaDatabase`, AES-GCM-Verschlüsselung, JWT-Ausstellung, der Worker für Massenaufträge | Application, Domain, Contracts |
| `Nelsar.Axia.Migrations.PostgreSql`, `.Sqlite` | Die Migrationen der jeweiligen Datenbank; siehe [Datenbankmigrationen](#datenbankmigrationen) | Infrastructure |
| `Nelsar.Axia.Api` | Controller, Middleware (Correlation-ID, Provider-Header, Exception-Handler), CORS, Rate-Limiting, Serilog-Einrichtung, Startup | allen |

`LayerBoundaryTests` erzwingt diese Regeln.

### Der Weg einer Anfrage

```
HTTP ─► CorrelationIdMiddleware ─► CORS ─► Rate-Limiter ─► JWT-Auth ─► ProviderHeaderMiddleware
     ─► Controller ([Authorize(Policy = permission)]) ─► Modul (IUsersModule …) ─► MediatR
     ─► LoggingBehaviour ─► AuditBehaviour ─► AuthorizationBehaviour ─► ValidationBehaviour
     ─► Handler ─► PrivilegeGuard (bei Schreibvorgängen auf Konten/Gruppen) ─► ILdapService ─► Provider ─► Verzeichnis
```

- **Autorisierung** wird bewusst zweimal geprüft: durch die Controller-Policy und durch
  `AuthorizationBehaviour` anhand von `IRequirePermission.RequiredPermission` der Anfrage. Die zweite
  Prüfung ist die maßgebliche; sie deckt auch Anfragen ab, die nicht über HTTP eingehen (eingereihte
  Massenaufträge, ausgeführt unter der Identität der Person, die sie eingereiht hat).
- **Audit** liegt außerhalb der Autorisierung, sodass abgelehnte Versuche protokolliert werden.
  Commands aktivieren dies über `IAuditedCommand`; ein Test verlangt dies von jedem Command.
- **Fehler** sind Domain-Exceptions (`DomainValidationException` → 400, `DomainNotFoundException` →
  404, `DomainConflictException` → 409, `PermissionDeniedException` → 403,
  `DirectoryUnavailableException` → 502, `FeatureNotImplementedException` → 501), die zentral durch
  `GlobalExceptionHandler` abgebildet werden. Controller fangen sie nicht ab.

### Verzeichniszugriff

`ILdapService` (Application) → `ILdapProviderFactory` wählt den Provider für die Anfrage aus (Header,
Sitzung, Cache) → `StandardLdapProvider` (Novell) oder `ActiveDirectoryProvider`
(System.DirectoryServices). Alles Verzeichnisspezifische liegt in den Providern: Filter, Escaping,
Attributnamen, Passwort-Schreibmodus, Paging.

### Frontend

React 19 + TypeScript (strict) + Vite. Logik in Hooks, Markup in Präsentationskomponenten,
Verdrahtung in Containern. DTOs in `src/api/dto.ts` spiegeln `Nelsar.Axia.Contracts` von Hand wider.
Details: [frontend/README.md](https://github.com/Nelsar/Axia/blob/main/frontend/README.md).

## Bauen und Testen

Was die CI ausführt:

```bash
dotnet build Nelsar.Axia.sln -warnaserror
dotnet test
npm --prefix frontend run build      # Typprüfung + Produktions-Build
```

Der Build muss warnungsfrei sein. Die CI führt außerdem den Docker-Schnellstart End-to-End aus,
lässt CodeQL laufen und schlägt bei Abhängigkeiten mit bekannten schwerwiegenden Sicherheitslücken fehl.

Tests (xUnit, ~780) decken über reine Unit-Tests hinaus ab:

| Bereich | Beispiele |
| --- | --- |
| Architektur | `LayerBoundaryTests` |
| Autorisierung jedes Anwendungsfalls | `PermissionAuthorizationTests`, `UseCaseAuthorizationTests`, `BulkPermissionTests`, `PrivilegeGuardTests` |
| Verzeichnisisolierung | `MultiDomainIntegrationTests`, `SelectableProvidersTests`, `DefaultLdapProviderFactoryTests` |
| Sicherheitseinstellungen | `DeploymentHardeningTests`, `CorsPolicyTests`, `ReverseProxyOptionsTests`, `DirectoryTlsTests`, `JwtSettingsTests` |
| Was in die Logs gelangt | `LogMaskingTests`, `ObservabilityTests`, `SecretAndFilterTests` |
| HTTP-Verhalten | `*ControllerIntegrationTests` (über `ApiTestFactory`, Umgebung `Testing`) |
| Übersetzungen | `ResourceMessageTests` |
| Datenbanken: die Provider-Einstellung, die Migrationen jeder Datenbank, der Wechsel zwischen ihnen | `DatabaseTests` (SQLite), `PostgreSqlTests` (ein echter Server; wird übersprungen, sofern `AXIA_TEST_POSTGRES` keinen benennt, was die CI tut) |
| Active Directory gegen eine laufende Instanz: Konten und Gruppen als AD-eigene Objekte angelegt, Anmeldung, Passwortrichtlinie, Schutz ohne `adminCount` | `SambaAdTests` (der Samba-DC in `deploy/dev/samba`; wird übersprungen, sofern `AXIA_TEST_SAMBA` keinen benennt, was die CI tut), `ProtectedSecurityIdentifiersTests` |

Um die PostgreSQL-Tests lokal gegen den Server in `deploy/dev` oder jeden anderen Server auszuführen,
auf dem das Konto Datenbanken anlegen darf:

```bash
AXIA_TEST_POSTGRES="Host=localhost;Username=nelsar_axia;Password=nelsar-axia-dev;Database=nelsar_axia" dotnet test --filter PostgreSqlTests
```

Und die Samba-Tests gegen den Domänencontroller in `deploy/dev` (siehe
[Lokales Testverzeichnis](local-directory.md#samba-ad)), über `127.0.0.1` statt `localhost`, da
letzteres zuerst auf `::1` aufgelöst werden kann:

```bash
AXIA_TEST_SAMBA=127.0.0.1:1636 AXIA_TEST_SAMBA_CA=samba-ca.crt dotnet test --filter SambaAdTests
```

Die Integrationstests lesen `Nelsar.Axia.Api/appsettings.json`, sofern vorhanden. Ein Test erwartet,
dass `Ldap:Server` nicht gesetzt ist; siehe [Fehlerbehebung → Tests](troubleshooting.md#tests).

Es gibt keine Tests gegen ein Live-Verzeichnis; LDAP wird an der Provider-Grenze gemockt. Das
[lokale Testverzeichnis](local-directory.md) dient zum manuellen und explorativen Testen.

### Das Windows-Installationsprogramm

`deploy/windows` baut das unter [Windows-Installationsprogramm](installation-windows.md) beschriebene MSI mit
[WiX 5](https://docs.firegiant.com/wix/), das `dotnet build` herunterlädt. Nur unter Windows und nicht
Teil von `Nelsar.Axia.sln`. Vom Wurzelverzeichnis des Repositories aus, für `x64` oder `arm64`:

```powershell
cd frontend; $env:VITE_API_SAME_ORIGIN = "true"; npm ci; npm run build; cd ..
dotnet publish Nelsar.Axia.Api -c Release -r win-x64 --self-contained -p:AxiaConsoleDist=../frontend/dist -o artifacts/publish/win-x64
dotnet build deploy/windows/Nelsar.Axia.Installer.wixproj -c Release -p:Platform=x64 -p:AxiaPublishDir=artifacts/publish/win-x64 -o artifacts/msi
```

`artifacts/msi/Nelsar.Axia-<version>-x64.msi` ist das Ergebnis, versioniert aus
`Directory.Build.props`. Der Build bricht ab, wenn die Plattform, das Publish-Verzeichnis oder die Konsole darin
fehlt.

Was das Paket auf dem Zielrechner tut, prüft `deploy/windows/test-install.ps1`, das der
*Installers*-Workflow bei jedem Pull Request ausführt, der die API oder das Installationsprogramm berührt:
Installation mit Einstellungen, der Dienst unter `NT SERVICE\NelsarAxia`, Erreichbarkeit von Konsole und API,
Schutz der Einstellungsdatei vor allen anderen Zugriffen, ein Upgrade unter Beibehaltung der Schlüssel, eine
Deinstallation unter Beibehaltung der Daten. Das Skript installiert einen echten Dienst; führen Sie es daher
selbst nur auf einem Rechner aus, den Sie verwerfen können.

Die Einstellungsdatei wird von der API selbst geschrieben — `Nelsar.Axia.Api init-settings <path>
[Section:Key=value]…`, was das Paket als Custom Action ausführt —, sodass das Geschriebene in
`SettingsFileTests` statt in WiX per Unit-Test geprüft wird.

## Datenbankmigrationen

Das Modell — `AppDbContext` und die Konfigurationen unter `Persistence/Configurations` — ist einheitlich und
weiß nicht, auf welcher Datenbank es läuft. Die Migrationen sind pro Datenbank getrennt, weil eine Migration SQL
für genau eine Engine ist: `Nelsar.Axia.Migrations.PostgreSql/Migrations` und
`Nelsar.Axia.Migrations.Sqlite/Migrations`. `AxiaDatabase` wählt das in `Database:Provider`
genannte Paket aus, und die API wendet es beim Start an.

Eine Änderung am Modell erfordert eine Migration **in jedem** der beiden Projekte unter demselben Namen. Jedes
Projekt ist sein eigenes Startup-Projekt mit einer `DesignTimeContextFactory`, die ihre Datenbank kennt, sodass
nichts laufen muss:

```bash
dotnet tool install -g dotnet-ef        # einmalig
dotnet ef migrations add <Name> --project Nelsar.Axia.Migrations.PostgreSql --startup-project Nelsar.Axia.Migrations.PostgreSql
dotnet ef migrations add <Name> --project Nelsar.Axia.Migrations.Sqlite --startup-project Nelsar.Axia.Migrations.Sqlite
```

`EachDatabasesMigrations_DescribeTheModel` schlägt fehl, wenn eines der beiden Pakete hinter dem Modell
zurückliegt. Lesen Sie den generierten Code: Beide unterscheiden sich dort, wo sich die Engines unterscheiden.
Datenmigrationen in SQL müssen für jede Datenbank einzeln geschrieben werden.

Eine Migration, die das Verhalten für bestehende Datenbanken ändert (wie es `RevokeAccidentalDefaultGrants` und
`AddProviderSecurity` taten), benötigt einen Upgrade-Hinweis im README.

### Eine weitere Datenbank

`DatabaseProvider` listet die Datenbanken auf. Um eine hinzuzufügen: ihr EF-Core-Provider-Paket in
Infrastructure, ein Wert im Enum und ein Zweig in `AxiaDatabase.UseAxiaDatabase`, ein
`Nelsar.Axia.Migrations.<Name>`-Projekt analog zu den anderen beiden mit eigener
`DesignTimeContextFactory`, referenziert von der API und kopiert im `Dockerfile`, sowie seine initiale
Migration. Alles, was eine Engine benötigt und eine andere nicht haben darf, kommt in `AppDbContext.OnModelCreating`
hinter `Database.Is…()`, wie es der Audit-Zeitstempel von SQLite und die UTC-Konvertierung von PostgreSQL tun.
`copy-database` überträgt eine bestehende Bereitstellung darauf.

## Dinge hinzufügen

### Ein Endpunkt

1. Ein Request-/Response-Typ in `Contracts`, falls er die Schichtgrenze überschreitet.
2. Ein Command oder eine Query in `Application/Features/<Area>`, `internal`, der bzw. die
   `IRequirePermission` (und `IAuditedCommand` bei einer Änderung) implementiert, mit einem FluentValidation-Validator.
3. Eine Modulmethode in `Application/Modules` und eine Controller-Action mit
   `[Authorize(Policy = Permissions.X)]`.
4. Autorisierungstests (abgelehnt wenn abgemeldet, abgelehnt ohne Berechtigung, die Ablehnung nennt
   die Berechtigung nicht) sowie Verhaltenstests.
5. Für Benutzer sichtbare Texte in den `.resx`-Ressourcen, in allen Sprachen.
6. Das DTO in `frontend/src/api/dto.ts` und eine Methode in `frontend/src/api/index.ts`.
7. Diese Dokumentation: [api.md](api.md) und [features.md](features.md).

### Eine Berechtigung

Fügen Sie sie in `Domain/Authorization/Permissions.cs` (und `All`) hinzu, legen Sie ihre Standardzuweisungen in
`DbInitializer.DefaultGrants` fest und denken Sie daran, dass bestehende Datenbanken neue Standardzuweisungen
nicht automatisch erhalten: Es braucht eine Migration oder einen Upgrade-Hinweis. Aktualisieren Sie [access-control.md](access-control.md).

### Eine Einstellung

Eine Options-Klasse mit `SectionName`, eine Validierung (`IValidateOptions`, `ValidateOnStart`), die
den Schlüssel und die Behebung benennt, die `.example`-Datei sowie [configuration.md](configuration.md).

### Eine Sprache

Eine Datei `frontend/src/lib/i18n/messages.<code>.ts` (typisiert gegen Englisch, sodass ein fehlender
Schlüssel `tsc` fehlschlagen lässt) und drei `.resx`-Dateien (`ApplicationMessages`, `ApiMessages`, `DomainMessages`).

## Konventionen

Die Konventionen, die ein Test erzwingt, stehen in
[CONTRIBUTING.md](https://github.com/Nelsar/Axia/blob/main/CONTRIBUTING.md#conventions-worth-knowing-before-you-write).
Der Rest in Kürze:

- Keine für Benutzer sichtbaren Texte im Code; keine Logik, die übersetzte Texte vergleicht.
- Kommentare und Commit-Nachrichten auf Englisch; Commit-Nachrichten erklären das Warum.
- Keine echten Hostnamen, Domänen, Anmeldenamen oder Passwörter irgendwo im Repository, in Tests oder in
  Kommentaren. Verwenden Sie `example.com` / `example.org`.
- CSS: ausschließlich logische Eigenschaften (`margin-inline-start`, nicht `margin-left`), für
  Rechts-nach-links-Sprachen.
- Eine Verhaltensänderung bringt einen Test mit, der ohne sie fehlschlägt.
