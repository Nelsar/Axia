---
title: Produktionsbereitstellung
parent: Deutsch
nav_order: 5
lang: de
description: >-
  Nelsar.Axia für reale Benutzer bereitstellen: Container-Image, Secrets, Reverse-Proxy und TLS,
  das Bind-Konto, Persistenz, Upgrades und eine Checkliste.
---

# Produktionsbereitstellung

So betreiben Sie Nelsar.Axia für reale Benutzer. Lesen Sie zuerst
[SECURITY.md](https://github.com/Nelsar/Axia/blob/main/SECURITY.md), insbesondere die bekannten
Einschränkungen: Diese Instanz hält Anmeldedaten, mit denen Ihr Verzeichnis geändert werden kann.

## Architektur einer Bereitstellung

```
            HTTPS                         HTTP (privat)                 LDAPS
 Browser ─────────► Reverse-Proxy ──┬──► Konsole (nginx, statisch) 
                    (TLS, :443)     └──► API (:8080) ──────────────────────────► Verzeichnis
                                              │
                                              ├──► PostgreSQL (TLS)
                                              └──  /app/logs
```

- **Eine API-Instanz.** Massen-Jobs, Rate-Limit-Zähler und Zähler für fehlgeschlagene Anmeldungen
  werden im Prozess gehalten; eine zweite Instanz würde daher ihre eigenen führen. Betreiben Sie
  eine Instanz mit einer Neustart-Richtlinie statt Replikaten. Die Datenbank steht mehr Instanzen
  nicht mehr im Weg.
- **PostgreSQL** für den eigenen Zustand der API. SQLite funktioniert weiterhin für eine einzelne
  kleine Instanz; siehe [Konfiguration](configuration.md#database-und-connectionstrings).
- **Konsole und API unter demselben Origin** (`https://axia.example.com/` und `…/api/`), sodass
  der Browser kein CORS benötigt. So ist auch das nginx des Schnellstarts aufgebaut, und es ist am
  einfachsten richtig einzurichten.
- **TLS am Proxy**, unverschlüsseltes HTTP intern, der Proxy in `ReverseProxy:KnownProxies`
  aufgeführt.
- **LDAPS zum Verzeichnis**, mit überprüftem Zertifikat.

## Images

Jedes Release veröffentlicht beide Images in der GitHub Container Registry für `linux/amd64` und
`linux/arm64`, gebaut aus dem Tag des Releases. Die neueste Version befindet sich auf der
[Release-Seite](https://github.com/Nelsar/Axia/releases).

```bash
docker pull ghcr.io/nelsar/axia-api:x.y.z
docker pull ghcr.io/nelsar/axia-console:x.y.z
```

Dieselben Images liegen auf Docker Hub als `nelsar/axia-api` und `nelsar/axia-console` mit
denselben Tags; beide Registries funktionieren gleichermaßen.

| Tag | Zeigt auf |
| --- | --- |
| `x.y.z` | immer dieses Release. Pinnen Sie dies – oder den Digest – in der Produktion. |
| `x.y` | das neueste Patch-Release von `x.y`. |
| `latest` | das neueste Release. |

Gepinnt erfolgt ein Upgrade dann, wenn Sie es entscheiden, nachdem Sie das
[Changelog](https://github.com/Nelsar/Axia/blob/main/CHANGELOG.md) gelesen haben: Vor 1.0 kann eine
Minor-Version beim Upgrade Eingriffe erfordern, und der jeweilige Eintrag beschreibt, welche. Jedes
Image enthält seine Build-Provenance und ein SBOM; `docker buildx imagetools inspect ghcr.io/nelsar/axia-api:x.y.z`
listet sie auf.

Um sie stattdessen selbst aus einem geprüften Commit zu bauen – beide Dockerfiles liegen im
Repository:

```bash
docker build -t nelsar-axia-api:$(git rev-parse --short HEAD) .
docker build -t nelsar-axia-console:$(git rev-parse --short HEAD) frontend
```

| Image | Basis | Lauscht auf | Hinweise |
| --- | --- | --- | --- |
| API | `mcr.microsoft.com/dotnet/aspnet:10.0` | `8080` | `ASPNETCORE_ENVIRONMENT` ist standardmäßig `Production`. Keine `appsettings.json` enthalten; Konfiguration über Umgebungsvariablen oder eine gemountete Datei. |
| Konsole | `nginxinc/nginx-unprivileged:1.27-alpine` | `8080` | Gebaut mit `VITE_API_SAME_ORIGIN=true`: Sie ruft die API unter ihrem eigenen Origin auf. Ihre [`nginx.conf`](https://github.com/Nelsar/Axia/blob/main/frontend/nginx.conf) leitet `/api/` per Proxy an `http://api:8080` weiter – im Netzwerk der Konsole muss die API also unter dem Namen `api` erreichbar sein, oder eine eigene `nginx.conf` muss über `/etc/nginx/conf.d/default.conf` gemountet werden – und sendet eine `Content-Security-Policy`, die nichts außer dem eigenen Origin zulässt (kein Inline-Skript, keine Skripte, Styles, Schriftarten oder API von anderswo), `X-Frame-Options: DENY`, `X-Content-Type-Options`, `Referrer-Policy`, `Cross-Origin-Opener-Policy`, `Permissions-Policy` sowie `Strict-Transport-Security` (wirksam, sobald TLS davor terminiert wird). |

Wenn die Konsole unter einem anderen Origin als die API bereitgestellt wird, bauen Sie sie ohne
`VITE_API_SAME_ORIGIN` (sie verwendet dann standardmäßig `http://localhost:5063`, änderbar auf dem
Anmeldebildschirm) und tragen Sie ihren Origin in `Cors:AllowedOrigins` ein.

## Konfiguration

Eine minimale Produktionsumgebung für die API:

```bash
ASPNETCORE_ENVIRONMENT=Production

# Secrets: aus Ihrem Secret-Store, niemals aus einer Datei im Image
Jwt__Key=…                      # openssl rand -base64 48
Encryption__Key=…               # openssl rand -base64 32; aufbewahren, siehe unten
Ldap__AdminPassword=…
ConnectionStrings__DefaultConnection="Host=db.internal;Database=nelsar_axia;Username=nelsar_axia;Password=…;SSL Mode=VerifyFull"

Database__Provider=PostgreSql

Ldap__Server=dc01.corp.example.com
Ldap__BaseDn=DC=corp,DC=example,DC=com
Ldap__AdminUsername=svc-axia@corp.example.com
# Ldap__Security=Ldaps          (Standard)
Ldap__TrustedCaCertificatePath=/run/secrets/corp-ca.pem   # falls die CA nicht im Trust-Store des Images enthalten ist

RoleMappings__GroupDns__Admin=CN=Axia-Admins,OU=Groups,DC=corp,DC=example,DC=com
RoleMappings__GroupDns__UserEditor=CN=Axia-Helpdesk,OU=Groups,DC=corp,DC=example,DC=com

Observability__File__Path=/app/logs/axia-.json

ReverseProxy__KnownProxies__0=10.0.0.7
Jwt__Issuer=axia.example.com
Jwt__Audience=axia.example.com
```

Alles Weitere steht in der [Konfigurationsreferenz](configuration.md).

### Secrets

| Secret | Hinweise |
| --- | --- |
| `Jwt:Key` | Jeder, der diesen Schlüssel besitzt, kann ein Token für ein beliebiges Konto ausstellen. Ihn zu rotieren meldet alle ab, was harmlos ist. |
| `Encryption:Key` | Verschlüsselt die in der Datenbank gespeicherten Bind-Passwörter der Verzeichnisse. **Ihn zu verlieren oder zu ändern macht jedes gespeicherte Bind-Passwort unlesbar**; jedes Verzeichnis muss dann sein Passwort erneut erhalten. Sichern Sie ihn zusammen mit der Datenbank. |
| `Ldap:AdminPassword` | Das Bind-Konto. Siehe unten. |
| Das Datenbankpasswort in `ConnectionStrings:DefaultConnection` | Wer es besitzt, kann Rollenzuordnungen und Berechtigungen sowie den Audit-Trail umschreiben. |
| Bind-Passwörter weiterer Verzeichnisse | Über die API/Konsole eingegeben; verschlüsselt gespeichert. |

Verwenden Sie den Secret-Mechanismus Ihrer Plattform (Docker-/Kubernetes-Secrets, ein Vault-Agent,
der Umgebungsvariablen schreibt). Der Schnellstart zeigt einen Weg: Ein `init`-Container schreibt
Schlüssel in ein Volume, und der Entrypoint lädt sie unmittelbar vor dem Start per `source`, sodass
sie niemals in `docker inspect` erscheinen.

Die API verweigert den Start bei fehlendem, zu kurzem oder Platzhalter-Schlüssel.

### Persistenz

| Speicherort | Enthält | Bei Verlust |
| --- | --- | --- |
| Die Datenbank | Verzeichnisse, Rollenzuordnungen, Rollenberechtigungen, Rate-Limits, Audit-Protokoll | Einstellungen fallen auf die Standardwerte der Konfiguration zurück; **das Audit-Protokoll ist verloren** |
| `/app/logs` im Container (über `Observability:File:Path`) | rotierende JSON-Logs | Logs sind verloren (sofern sie nicht weitergeleitet wurden) |

Sichern Sie die Datenbank wie unter [Betrieb](operations.md#backup-and-restore) beschrieben. Mounten
Sie das Log-Verzeichnis als Volume; das Image deklariert keines. Bei SQLite benötigt auch die
Datenbankdatei ein Volume – dafür ist `/data` vorgesehen.

Die API läuft als der unprivilegierte Benutzer der .NET-Images mit der UID **1654**, nicht als root.
Ein benanntes Volume unter einem der beiden Pfade gehört beim Anlegen automatisch diesem Benutzer. Ein
Host-Verzeichnis oder ein Volume, das von einer Version angelegt wurde, die noch als root lief, muss
zuerst übergeben werden:

```bash
sudo chown -R 1654 /srv/nelsar-axia/data /srv/nelsar-axia/logs
```

Der `init`-Container des Schnellstarts erledigt dies für seine eigenen Volumes bei jedem Start.

## Reverse-Proxy und TLS

Jeder Proxy funktioniert. Die Regeln:

1. Terminieren Sie TLS am Proxy; lassen Sie `Https:RedirectToHttps` ausgeschaltet.
2. Senden Sie `X-Forwarded-For` und `X-Forwarded-Proto` und führen Sie die Adresse des Proxys in
   `ReverseProxy:KnownProxies` (oder sein Netz in `KnownNetworks`) auf. Andernfalls teilen sich
   alle Benutzer einen einzigen Rate-Limit-Bucket, und das Audit-Protokoll zeichnet die Adresse des
   Proxys auf.
3. Leiten Sie `/api/` per Proxy an die API und alles Übrige an die Konsole weiter (oder liefern Sie
   die statischen Dateien der Konsole direkt aus).

nginx vor beiden Containern:

```nginx
server {
    listen 443 ssl http2;
    server_name axia.example.com;
    ssl_certificate     /etc/ssl/axia.crt;
    ssl_certificate_key /etc/ssl/axia.key;

    location /api/ {
        proxy_pass http://axia-api:8080;
        proxy_set_header Host $host;
        proxy_set_header X-Forwarded-For $proxy_add_x_forwarded_for;
        proxy_set_header X-Forwarded-Proto $scheme;
    }
    location / {
        proxy_pass http://axia-console:8080;
    }
}
```

Die API sendet HSTS außerhalb von Development. Swagger ist außerhalb von Development deaktiviert.

Falls die API selbst das Zertifikat halten muss (kein Proxy), konfigurieren Sie Kestrel
(`ASPNETCORE_URLS=https://+:8443` und ein Zertifikat) und setzen Sie `Https:RedirectToHttps=true`.

## Das Bind-Konto

Jede Operation wird mit `Ldap:AdminUsername` ausgeführt. Seine Rechte im Verzeichnis bilden die
Obergrenze dessen, was die Anwendung für jeden ihrer Benutzer tun kann; geben Sie ihm daher **nur
das, was die Instanz benötigt**. Niemals Domain Admin, niemals der OpenLDAP-Root-DN.

### Active Directory

Ein dediziertes Dienstkonto (z. B. `svc-axia`), nicht interaktiv, mit einem langen zufälligen
Passwort. Delegieren Sie auf den OUs, die die Anwendung verwaltet (*Objektverwaltung zuweisen* in
ADUC oder `dsacls`), und wählen Sie dabei nur das aus, was Sie verwenden:

| Funktion | Delegierung auf den verwalteten OUs |
| --- | --- |
| Alles lesen | Standard-Leserecht für *Authentifizierte Benutzer* genügt |
| Benutzer bearbeiten | Schreibrecht für `displayName`, `mail` auf Benutzerobjekten |
| Passwörter zurücksetzen | *Kennwort zurücksetzen* auf Benutzerobjekten |
| Benutzer erstellen / löschen | *Benutzer*- (und *inetOrgPerson*-)Objekte erstellen/löschen |
| Gruppen | Schreibrecht für `member`, `description`; *Gruppen*-Objekte erstellen/löschen |
| Organisationseinheiten | *organizationalUnit*-Objekte erstellen/löschen |
| Computer | *Computer*-Objekte erstellen/löschen; Schreibrecht für `userAccountControl`, `description`, `dNSHostName` |
| Einträge verschieben | Löschen in der Quell-OU und Erstellen in der Ziel-OU |

Geschützte Konten (`adminCount=1`) unterliegen AdminSDHolder, was eine Delegierung überschreibt; die
Anwendung lehnt Änderungen an ihnen ab, sofern der Aufrufer nicht über alle Berechtigungen hier
verfügt, und selbst dann benötigt das Bind-Konto explizite Rechte auf ihnen.

Das Konto muss das Root-DSE lesen können (das kann es standardmäßig): Die Anwendung liest es aus,
um zu bestimmen, wie Passwörter gesetzt werden.

### OpenLDAP

Ein dedizierter Eintrag, z. B. `cn=axia,ou=services,dc=example,dc=org`, sowie ACLs, die ihm nur
dort Schreibzugriff geben, wo er benötigt wird, zum Beispiel:

```
olcAccess: to dn.subtree="ou=people,dc=example,dc=org"
  by dn.exact="cn=axia,ou=services,dc=example,dc=org" write
  by self read
  by users read
  by * none
olcAccess: to dn.subtree="ou=groups,dc=example,dc=org"
  by dn.exact="cn=axia,ou=services,dc=example,dc=org" write
  by users read
  by * none
```

Dazu `auth`-Zugriff auf `userPassword` für anonyme Binds (Anmeldung) und die erweiterte Operation
Password Modify (standardmäßig aktiv). Beachten Sie das Größenlimit des Servers für dieses Konto
(`olcLimits: dn.exact="cn=axia,…" size.prtotal=unlimited`), falls Ihr Verzeichnis mehr Einträge als
das Limit enthält.

Fügen Sie die Gruppen, die jemanden zum Administrator machen, zu
`DirectoryProtection:ProtectedGroups` hinzu.

## Mehrere Verzeichnisse betreiben

Fügen Sie Verzeichnisse über die Konsole (*LDAP-Provider*) oder `POST /api/v1/providers` hinzu.
Jedes besitzt sein eigenes Bind-Konto und Passwort (verschlüsselt gespeichert) sowie seine eigene
Sicherheitseinstellung. Verwenden Sie für alle LDAPS. Rollenzuordnungen können auf ein Verzeichnis
beschränkt werden. Siehe [Verzeichnisse](directories.md#several-directories).

## Upgrades

1. Lesen Sie die Upgrade-Hinweise in der [README](https://github.com/Nelsar/Axia#readme) für alles
   zwischen Ihrer Version und der neuen. Manche Upgrades erfordern eine Einstellung, bevor der neue
   Build startet (zum Beispiel `RoleMappings:GroupDns:Admin`).
2. **Sichern Sie die Datenbank** (siehe [Betrieb](operations.md#backup-and-restore)).
3. Stellen Sie das neue Image bereit. Migrationen werden beim Start automatisch unter einer Sperre
   angewendet, bevor die API Anfragen annimmt.
4. Beobachten Sie das Start-Log. Bei einer Ablehnung wird die Einstellung genannt, die geändert werden
   muss.

Es gibt keinen Downgrade-Pfad für die Datenbank außer der Wiederherstellung des Backups.

## Checkliste

Bevor Sie Benutzer zulassen:

- [ ] Aus einem geprüften Commit gebaut; `dotnet test` läuft erfolgreich durch.
- [ ] `ASPNETCORE_ENVIRONMENT=Production` (kein Swagger, HSTS aktiv).
- [ ] `Jwt:Key` und `Encryption:Key` generiert, als Secrets gespeichert, `Encryption:Key` gesichert.
- [ ] `Jwt:Issuer`/`Audience` benennen diese Bereitstellung; `Jwt:ExpiresInMinutes` so kurz wie vertretbar.
- [ ] Jedes Verzeichnis verwendet `Ldaps` oder `StartTls` mit verifizierbaren Zertifikaten.
- [ ] Das Bind-Konto ist ein dediziertes Konto mit minimalen Rechten, kein Domain Admin oder Root-DN.
- [ ] `RoleMappings:GroupDns:Admin` benennt eine kleine, reale Gruppe per DN.
- [ ] Bei OpenLDAP listet `DirectoryProtection:ProtectedGroups` die Admin-Gruppen auf.
- [ ] `Auth:AllowSelfRegistration` ist `false`.
- [ ] `Cors` ist leer (gleicher Origin) oder listet exakt den Origin der Konsole auf; `AllowAnyOrigin` ist `false`.
- [ ] TLS am Proxy; `ReverseProxy:KnownProxies` benennt ihn.
- [ ] `Database:Provider` ist `PostgreSql`, über TLS (`SSL Mode=VerifyFull`), wenn der Server ein anderer Host ist; Datenbank-Backups geplant, `Encryption:Key` zusammen mit ihnen aufbewahrt.
- [ ] Das Log-Verzeichnis ist ein Volume.
- [ ] Logs gelangen an einen Ort, den jemand prüft (Datei + Log-Shipper).
- [ ] Rate-Limits geprüft (`/api/v1/rate-limit-settings`).
- [ ] Die Liste *not in scope* in der README sowie die bekannten Einschränkungen in SECURITY.md gelesen und akzeptiert: keine Token-Widerrufung, keine Sperrlistenprüfung bei Verzeichniszertifikaten, Einzelinstanz.
