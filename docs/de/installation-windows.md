---
title: Windows-Installationsprogramm
parent: Deutsch
nav_order: 3.5
lang: de
description: >-
  Installation von Nelsar.Axia unter Windows über ein MSI-Paket als Dienst ohne Docker:
  unbeaufsichtigte Installationen, Upgrades und Bereitstellung über Intune, Configuration Manager
  oder Gruppenrichtlinien.
---

# Windows-Installationsprogramm

Nelsar.Axia als Windows-Dienst aus einem einzigen MSI-Paket: die API und die von ihr
ausgelieferte Konsole auf einem Port, ohne dass zuvor Docker, nginx oder eine .NET-Laufzeitumgebung
installiert werden muss. Für Windows Server 2016 und neuer sowie Windows 10 und 11.

Die Installation erfolgt so, wie Softwarekataloge es erwarten – still, mit den Einstellungen auf der
Befehlszeile und direkt aktualisierbar –, sodass die Bereitstellung manuell, über
Gruppenrichtlinien, Configuration Manager, Intune oder jedes Tool erfolgen kann, das `msiexec`
ausführt.

## Download

Jedes [Release](https://github.com/Nelsar/Axia/releases) enthält zwei Pakete, die aus dem jeweiligen Tag erstellt wurden:

| Datei | Für |
| --- | --- |
| `Nelsar.Axia-x.y.z-x64.msi` | 64-Bit Intel und AMD |
| `Nelsar.Axia-x.y.z-arm64.msi` | 64-Bit ARM |

Die Pakete sind noch nicht signiert, sodass SmartScreen beim Öffnen aus einem Browser warnt und eine
Richtlinie, die nur signierte Installationsprogramme zulässt, sie ablehnt. Jedes Paket bringt jedoch
seine Build-Provenance mit: eine von GitHub aufbewahrte Bescheinigung darüber, dass diese Datei vom
Workflow dieses Repositorys aus dem Tag des Releases erstellt wurde. Mit der
[GitHub CLI](https://cli.github.com/):

```powershell
gh attestation verify Nelsar.Axia-x.y.z-x64.msi --repo Nelsar/Axia
```

### Über Chocolatey

[`deploy/chocolatey`](https://github.com/Nelsar/Axia/tree/main/deploy/chocolatey) enthält ein
[Chocolatey](https://chocolatey.org/)-Paket, `nelsar-axia`, für 64-Bit Intel und AMD. Es lädt das
x64-MSI seiner Version aus dem Release herunter, lehnt es ab, falls der SHA-256-Hash nicht
übereinstimmt, und installiert es auf dem [unbeaufsichtigten](#unbeaufsichtigt) Weg.
Paketparameter stehen für die Eigenschaften des MSI:

| Parameter | Eigenschaft |
| --- | --- |
| `/Port:` | `PORT` |
| `/LdapServer:` | `LDAP_SERVER` |
| `/LdapBaseDn:` | `LDAP_BASEDN` |
| `/LdapUsername:` | `LDAP_USERNAME` |
| `/AdminGroup:` | `ADMIN_GROUP` |
| `/DatabaseProvider:` | `DATABASE_PROVIDER` |
| `/StartService` | `START_SERVICE=1` |

Bis es im Chocolatey-Community-Repository veröffentlicht ist, bauen Sie es aus einem ausgecheckten
Repository in einer PowerShell mit Administratorrechten:

```powershell
cd deploy\chocolatey
choco pack
choco install nelsar-axia --source . -y --params "'/LdapServer:dc01.corp.example.com /LdapBaseDn:DC=corp,DC=example,DC=com /StartService'"
```

Wie beim MSI ist das Bind-Passwort kein Parameter: [schließen Sie die
Konfiguration](#konfiguration-fertigstellen) danach ab. `choco upgrade` installiert das neuere MSI
über das ältere, und `choco uninstall nelsar-axia` entfernt es wie bei einer
[Deinstallation](#deinstallation).

## Was wohin installiert wird

| Speicherort | Inhalt | Bei Upgrade | Bei Deinstallation |
| --- | --- | --- | --- |
| `%ProgramFiles%\Nelsar.Axia\` | Die API, die mitgebrachte .NET-Laufzeitumgebung, die Konsole in `wwwroot\` | ersetzt | entfernt |
| `%ProgramData%\Nelsar.Axia\appsettings.json` | Alle Einstellungen, einschließlich der Signatur- und Verschlüsselungsschlüssel | beibehalten | **beibehalten** |
| `%ProgramData%\Nelsar.Axia\nelsar-axia.db` | Die SQLite-Datenbank, wenn SQLite verwendet wird | beibehalten | **beibehalten** |
| `%ProgramData%\Nelsar.Axia\logs\` | Rollierende JSON-Logs | beibehalten | **beibehalten** |
| Dienst `NelsarAxia` ("Nelsar.Axia") | Startet automatisch, startet bei Fehler neu | ersetzt | entfernt |

Der Dienst läuft unter seinem eigenen virtuellen Konto `NT SERVICE\NelsarAxia`, nicht als
`LocalSystem`. Er kann in `%ProgramData%\Nelsar.Axia\` schreiben und nirgendwo sonst. Dieser Ordner
ist für alle außer SYSTEM, Administratoren und den Dienst gesperrt: `appsettings.json` enthält die
Schlüssel, die jede Sitzung signieren und jedes gespeicherte Bind-Passwort entschlüsseln.

Der Dienst wird mit `--SettingsFile "%ProgramData%\Nelsar.Axia\appsettings.json"` gestartet.
Umgebungsvariablen überschreiben die Datei weiterhin, wie unter
[Konfiguration](configuration.md#wie-die-konfiguration-gelesen-wird) beschrieben.

## Installation

### Interaktiv

Führen Sie das MSI aus und bestätigen Sie die Abfrage zur Rechteerhöhung. Es gibt keinen
Assistenten: Es installiert die Dateien, erstellt `appsettings.json` mit neuen Schlüsseln und lässt
den Dienst **beendet**, da noch kein Verzeichnis konfiguriert ist.
[Schließen Sie danach die Konfiguration ab](#konfiguration-fertigstellen).

### Unbeaufsichtigt

```powershell
msiexec /i Nelsar.Axia-x.y.z-x64.msi /qn /l*v axia-install.log `
  LDAP_SERVER=dc01.corp.example.com `
  LDAP_BASEDN="DC=corp,DC=example,DC=com" `
  LDAP_USERNAME=svc-axia@corp.example.com `
  ADMIN_GROUP="CN=Axia-Admins,OU=Groups,DC=corp,DC=example,DC=com"
```

| Eigenschaft | Schreibt | Standard |
| --- | --- | --- |
| `PORT` | `Urls` = `http://+:PORT` | `8080` |
| `LDAP_SERVER` | `Ldap:Server` | — |
| `LDAP_BASEDN` | `Ldap:BaseDn` | — |
| `LDAP_USERNAME` | `Ldap:AdminUsername` | — |
| `ADMIN_GROUP` | `RoleMappings:GroupDns:Admin` | — |
| `DATABASE_PROVIDER` | `Database:Provider` (`Sqlite` oder `PostgreSql`) | `Sqlite` |
| `START_SERVICE` | `1` startet den Dienst nach Abschluss der Installation | nicht gestartet |

Eine nicht angegebene Eigenschaft ändert nichts; das erneute Ausführen desselben oder eines neueren
Pakets ohne Eigenschaften behält die Einstellungen also unverändert bei. Eine angegebene Eigenschaft
ersetzt die Einstellung.

**Keine Geheimnisse auf der Befehlszeile.** msiexec schreibt seine Befehlszeile in sein Log, und
dieses Log ist für mehr Personen lesbar als die Einstellungsdatei. Das Bind-Passwort und ein
PostgreSQL-Connection-String gehören anschließend in `appsettings.json` – siehe nächster Abschnitt.

Die Exit-Codes sind die Standardcodes: `0` Erfolg, `3010` Erfolg mit erforderlichem Neustart
(nicht zu erwarten), `1603` Fehler – das `/l*v`-Log gibt den Grund an.

### Konfiguration fertigstellen

Öffnen Sie `%ProgramData%\Nelsar.Axia\appsettings.json` in einem als Administrator gestarteten
Editor und ergänzen Sie, was über die Eigenschaften nicht abgedeckt wurde – mindestens das
Bind-Passwort:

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

Jede Einstellung aus der [Konfigurationsreferenz](configuration.md) kann in dieser Datei stehen.
Vom Installationsprogramm geschriebene Schlüssel – `Jwt:Key`, `Encryption:Key`, die Datenbank- und
Log-Pfade sowie `Urls` – lassen Sie am besten unverändert; siehe
[Was nicht angepasst werden sollte](#was-nicht-angepasst-werden-sollte). Starten Sie dann den
Dienst:

```powershell
Start-Service NelsarAxia
```

und öffnen Sie `http://<server>:8080/`. Wenn er nicht antwortet, nennt die neueste Datei in
`%ProgramData%\Nelsar.Axia\logs\` den Grund; die meisten Startverweigerungen sind unter
[Konfiguration → Was den Start verhindert](configuration.md#was-den-start-verhindert) aufgeführt.

Das Installationsprogramm öffnet die Windows-Firewall nicht. Um die Konsole von anderen Rechnern aus
zu erreichen:

```powershell
New-NetFirewallRule -DisplayName "Nelsar.Axia" -Direction Inbound -Protocol TCP -LocalPort 8080 -Action Allow
```

### HTTPS

Der Dienst spricht einfaches HTTP. Stellen Sie ihn hinter einen Reverse-Proxy, der TLS terminiert –
IIS mit Application Request Routing, nginx, einen Load Balancer – und benennen Sie den Proxy in
`ReverseProxy:KnownProxies`, wie unter [Produktivbereitstellung](production.md) beschrieben. Oder
geben Sie Kestrel über einen Abschnitt `Kestrel:Endpoints` in der Einstellungsdatei ein eigenes
Zertifikat und setzen Sie `Https:RedirectToHttps`.

## Upgrades

Installieren Sie das neuere MSI auf demselben Weg über das ältere. Der Dienst wird gestoppt, die
Binärdateien werden ersetzt, `appsettings.json` wird aktualisiert – Fehlendes wird ergänzt, bereits
Vorhandenes bleibt unverändert – und der Dienst wird wieder gestartet. Datenbankmigrationen laufen
beim Start ab.

Lesen Sie zuerst das [Changelog](https://github.com/Nelsar/Axia/blob/main/CHANGELOG.md): Vor 1.0
kann eine Minor-Version eine geänderte Einstellung erfordern, und der entsprechende Eintrag nennt
diese. Die Installation einer älteren Version über eine neuere wird abgelehnt.

## Deinstallation

Über *Apps* / *Programme und Features* oder:

```powershell
msiexec /x Nelsar.Axia-x.y.z-x64.msi /qn
```

Der Dienst und `%ProgramFiles%\Nelsar.Axia\` werden entfernt. **`%ProgramData%\Nelsar.Axia\` bleibt
erhalten** – die Schlüssel, die Datenbank und ihr Audit-Trail sind nichts, was eine Deinstallation
zerstören sollte. Eine Neuinstallation übernimmt sie wieder. Um sie ebenfalls zu entfernen, löschen
Sie den Ordner manuell, sobald Sie sicher sind.

## Bereitstellung über einen Katalog

| | |
| --- | --- |
| Installationsbefehl | `msiexec /i Nelsar.Axia-x.y.z-x64.msi /qn` und die [Eigenschaften](#unbeaufsichtigt) |
| Deinstallationsbefehl | `msiexec /x {ProductCode} /qn` |
| Erkennung | Der MSI-Produktcode oder der `UpgradeCode` `{79655DA3-9C1A-4CDE-B8EC-50CA96C5DEF3}` mit einer Version – der Produktcode ändert sich mit jeder Version, der Upgrade-Code nie |
| Installationskontext | System (pro Maschine); erfordert Administratorrechte |
| Neustart | Keiner |

**Gruppenrichtlinien** weisen ein MSI ohne Eigenschaften zu. Der Dienst wird beendet und mit einer
leeren Konfiguration installiert; legen Sie `appsettings.json` über ein Dateielement der
Gruppenrichtlinieneinstellungen oder ein Startskript ab und starten Sie den Dienst, oder stellen Sie
über ein Tool bereit, das Eigenschaften übergibt.

**Intune**: Fügen Sie das MSI als *Branchen-App* mit den Eigenschaften in den Befehlszeilenargumenten
hinzu. Intune erkennt es anhand des Produktcodes.

**Configuration Manager**: Bereitstellungstyp *Windows Installer (\*.msi-Datei)* mit dem obigen
Installationsbefehl.

## Was nicht angepasst werden sollte

- **`Encryption:Key`.** Er entschlüsselt die Bind-Passwörter jedes über die Konsole hinzugefügten
  Verzeichnisses. Wird er geändert oder geht er verloren, muss jedes Passwort erneut eingegeben
  werden. Sichern Sie ihn zusammen mit der Datenbank.
- **`Jwt:Key`.** Eine Änderung ist harmlos – alle werden abgemeldet –, aber es gibt keinen Grund
  dafür.
- **Das Dienstkonto.** Der Einstellungsordner ist für `NT SERVICE\NelsarAxia` über seine SID
  freigegeben; ein Dienst, der unter einem anderen Konto läuft, kann seine eigenen Einstellungen
  nicht lesen.

## Das MSI erstellen

Siehe [Entwicklung → Das Windows-Installationsprogramm](development.md#the-windows-installer).
