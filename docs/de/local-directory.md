---
title: Lokales Testverzeichnis
parent: Deutsch
nav_order: 4
lang: de
description: >-
  Ein OpenLDAP für die Entwicklung mit der Struktur einer Active-Directory-Domäne, rund 1.500
  Konten, 2.000 Computern und 110 Gruppen, um Nelsar.Axia auf Ihrem Rechner auszuprobieren.
---

# Lokales Testverzeichnis

[`deploy/dev`](https://github.com/Nelsar/Axia/tree/main/deploy/dev) ist ein OpenLDAP für die Entwicklung
und manuelle Tests. Es enthält genügend Daten, damit Auflistungen, Paginierung und Suche sich so
verhalten wie gegen eine echte Domäne, und ist dort wie Active Directory strukturiert, wo es für die
Anwendung relevant ist.

Es ist **nicht** das Verzeichnis des Schnellstarts. Der Schnellstart führt alles in Docker aus und
erreicht sein Verzeichnis über LDAPS innerhalb des Docker-Netzwerks. Dieses hier wird auf Ihrem
Rechner veröffentlicht, sodass eine aus der IDE oder mit `dotnet run` gestartete API es erreichen kann.

## Starten, stoppen, zurücksetzen

```bash
docker compose -f deploy/dev/docker-compose.ldap.yml up -d --wait     # starten (erster Start lädt Daten, ~40 s)
docker compose -f deploy/dev/docker-compose.ldap.yml down             # stoppen, Daten behalten
docker compose -f deploy/dev/docker-compose.ldap.yml down -v          # stoppen und alles löschen
```

Unter Linux ohne Mitgliedschaft in der Gruppe `docker` stellen Sie jedem Befehl `sudo` voran.

Die Daten werden nur beim **ersten Start eines leeren Verzeichnisses** geladen. Um eine Änderung an
einer der LDIF-Dateien zu übernehmen, führen Sie `down -v` aus und starten Sie erneut.

| | |
| --- | --- |
| Adresse | `ldap://127.0.0.1:389`, unverschlüsseltes LDAP, kein TLS |
| Base-DN | `dc=example,dc=org` |
| Verzeichnis-Admin | `cn=admin,dc=example,dc=org` / `adminpassword` |
| Konfigurations-Admin (`cn=config`) | `cn=admin,cn=config` / `config` (Standardwert des Images) |
| Passwort jedes Kontos | `Axia-Demo-1` |

TLS ist absichtlich deaktiviert. Das Zertifikat des Schnellstarts nennt den Host `openldap`, unter dem
ein Prozess außerhalb von Docker es nicht erreicht, und die Zertifikatsprüfung in der API lässt sich
nicht lockern. Konfigurieren Sie die API für dieses Verzeichnis mit `Ldap:Security=None`; siehe
[Installation, Weg 3](installation.md#weg-3-aus-dem-quellcode-gegen-das-lokale-testverzeichnis).

Dieselbe Datei startet auch eine PostgreSQL-Instanz für den eigenen Zustand der API, auf die die
Development-Beispielkonfiguration bereits verweist:

| | |
| --- | --- |
| Adresse | `127.0.0.1:5432` |
| Datenbank, Benutzer | `nelsar_axia` / `nelsar_axia` |
| Passwort | `nelsar-axia-dev` |

`up -d --wait postgres` startet nur PostgreSQL, wenn die API auf ein eigenes Verzeichnis zeigt.
`down -v` löscht dessen Daten zusammen mit denen des Verzeichnisses.

## Was darin enthalten ist

Die Dateien werden in alphabetischer Reihenfolge geladen:

| Datei | Geladen als | Inhalt |
| --- | --- | --- |
| [`ad-schema.ldif`](https://github.com/Nelsar/Axia/blob/main/deploy/dev/ad-schema.ldif) | `40-ad-schema` | Die AD-Klassen `user`, `computer` und `group` sowie die von der API verwendeten Attribute (`sAMAccountName`, `userPrincipalName`, `userAccountControl`, `dNSHostName`, `operatingSystem`, `operatingSystemVersion`, `groupType`, `managedBy`, `adminCount`, `lastLogonTimestamp`, …) mit den eigenen OIDs von AD. |
| [`ad-memberof.ldif`](https://github.com/Nelsar/Axia/blob/main/deploy/dev/ad-memberof.ldif) | `45-ad-memberof` | Richtet das `memberOf`-Overlay auf `group`/`member` aus, wie AD es pflegt. |
| [`../quickstart/bootstrap.ldif`](https://github.com/Nelsar/Axia/blob/main/deploy/quickstart/bootstrap.ldif) | `50-demo` | Die Demo-Konten und Rollengruppen des Schnellstarts. |
| [`test-data.ldif`](https://github.com/Nelsar/Axia/blob/main/deploy/dev/test-data.ldif) | `60-test` | Ein UserDeleter-Konto samt Gruppe, weitere Organisationseinheiten und die Gruppenformen, die die API liest: `groupOfNames`, `groupOfUniqueNames`, `posixGroup`, eine verschachtelte Gruppe. |
| [`bulk-users.ldif`](https://github.com/Nelsar/Axia/blob/main/deploy/dev/bulk-users.ldif) | `70-bulk` | 300 Konten im OpenLDAP-Stil (`inetOrgPerson`) unter `ou=staff`, mit einer Gruppe pro Abteilung. |
| [`ad-data.ldif`](https://github.com/Nelsar/Axia/blob/main/deploy/dev/ad-data.ldif) | `80-ad-data` | Eine an AD angelehnte Domäne unter `ou=Corp`. Siehe unten. |

Gesamtzahlen nach einem frischen Start: rund 1.525 Konten, 2.056 Computerkonten, 20 Drucker, 110
Gruppen und 74 Organisationseinheiten.

### Konten, die sich mit einer Rolle anmelden

| Anmeldung | Rolle | Gruppe |
| --- | --- | --- |
| `admin.demo` | Admin | `cn=axia-admins,ou=groups,dc=example,dc=org` (geschützt) |
| `creator.demo` | UserCreator | `cn=axia-creators,ou=groups,…` (`groupOfUniqueNames`) |
| `editor.demo` | UserEditor | `cn=axia-editors,ou=groups,…` |
| `deleter.demo` | UserDeleter | `cn=axia-deleters,ou=groups,…` |
| `user.demo` | User | keine |

Jedes andere Konto meldet sich als `User` an.

### Die AD-strukturierte Domäne (`ou=Corp`)

```
ou=Corp,dc=example,dc=org
├── ou=Users
│   └── ou=Almaty | Astana | Shymkent | Karaganda
│       └── ou=IT | Finance | Sales | HR | Marketing | Support | Logistics | Legal | Management
├── ou=Disabled Users          Ausgeschiedene, userAccountControl 514
├── ou=Service Accounts        Konten adm.* (adminCount=1) und svc.*
├── ou=Computers
│   ├── ou=Workstations
│   │   └── ou=Almaty | Astana | Shymkent | Karaganda     ALA-WS-00001, ALA-NB-00002, …
│   ├── ou=Servers
│   │   └── ou=Domain Controllers | File | Database | Web | Application | Remote Desktop
│   └── ou=Printers            Geräteeinträge (RFC 4519), keine AD-Computer
└── ou=Groups
    ├── ou=Security            DL-VPN-Users, DL-Share-*-RW/RO, GG-Workstations-*, GG-Servers, …
    ├── ou=Distribution        All Staff, Managers, Sales Team, … (mit mail)
    ├── ou=Departments         GG-<dept>-<office>, GG-<dept> (verschachtelt), GG-Office-*
    ├── cn=Domain Admins       adminCount=1
    ├── cn=Enterprise Admins   adminCount=1
    ├── cn=Server Operators    adminCount=1
    ├── cn=Domain Users        jedes aktivierte Konto
    └── cn=Domain Computers    jedes Computerkonto
```

**Konten** tragen `cn` als Anzeigenamen (wie bei AD), `sAMAccountName` (`first.last`, höchstens
20 Zeichen), `userPrincipalName` und `mail` (`first.last@example.org`), `title`,
`department`, `company`, `employeeID`, `l`, `telephoneNumber`, `mobile`, `manager` und
`lastLogonTimestamp`. Etwa 4 % sind deaktiviert (`userAccountControl` 514) und liegen in
`ou=Disabled Users`.

**Computer** tragen `sAMAccountName` mit angehängtem `$`, `dNSHostName`, `operatingSystem` und
`operatingSystemVersion` (Windows 10/11, Windows Server 2019/2022, Ubuntu, RHEL, macOS),
`userAccountControl` (4096 Workstation, 8192 Domänencontroller, +2 wenn deaktiviert; etwa 6 % sind es),
`managedBy` (der Eigentümer), `location` und `lastLogonTimestamp`.

**Gruppen** sind AD-`group`-Objekte mit `sAMAccountName` und `groupType` (global, domänenlokal oder
universell; Sicherheits- oder Verteilergruppe), einige mit `managedBy` oder `mail`. Darunter sind
verschachtelte Gruppen (`GG-<dept>` enthält die Standortgruppen; `All Staff` enthält Abteilungsgruppen)
sowie eine leere Gruppe, `DL-Empty-Legacy`.

Jedes dieser Konten kann sich über `sAMAccountName`, `userPrincipalName` oder `mail` anmelden, sofern
`Ldap:UserSearchFilter` diese Attribute einschließt (der Standardfilter tut dies).

### Wo es sich von echtem Active Directory unterscheidet

Es geht darum, die Anwendung zu testen, nicht AD vollständig zu emulieren. Dinge, die sich anders
verhalten:

- **`userAccountControl` wird vom Verzeichnis nicht durchgesetzt.** OpenLDAP speichert das Flag,
  wertet es aber nicht aus, sodass sich ein deaktiviertes Konto weiterhin per Bind anmelden kann. Die
  Anwendung liest das Flag selbst, daher wird das Konto trotzdem abgewiesen (`401`) und verliert
  jede bestehende Sitzung; Active Directory lehnt bereits den Bind ab.
- **Computer tragen `sn`.** Die `person`-Klasse von OpenLDAP erfordert es, die von AD nicht. Aus
  diesem Grund **schlägt das Anlegen eines Computers über die API gegen dieses Verzeichnis fehl**
  (`502`, "The directory rejected the creation of the entry"): Die API schreibt den AD-Attributsatz,
  der kein `sn` enthält. Auflisten, Bearbeiten, Aktivieren, Deaktivieren, Verschieben und Löschen von
  Computern funktionieren alle.
- **`memberOf` folgt nur `group`/`member`.** Das Overlay kann nur einer Klasse folgen. `memberOf`
  fehlt daher bei den `groupOfUniqueNames`-Gruppen (`axia-creators`, `it-staff`). Die API liest
  Mitgliedschaften zusätzlich direkt aus den Gruppen aus, sodass Rollen davon unberührt bleiben.
- **Passwörter sind `userPassword`** und werden über die LDAP-Operation Password Modify gesetzt. AD
  verwendet `unicodePwd`.
- **Keine `objectGUID` / `objectSid`**, kein `whenCreated`, kein Global Catalog.
- **Größenlimits gelten nicht**: Die API bindet sich als Root-DN der Datenbank, den OpenLDAP von
  Limits ausnimmt.

## Daten neu generieren

Beide Generatoren verwenden einen festen Seed und erzeugen daher jedes Mal dieselbe Datei, sofern
nichts anderes angegeben wird.

```bash
python3 deploy/dev/generate-ad-data.py                                  # 1.200 Benutzer, 2.000 Computer
python3 deploy/dev/generate-ad-data.py --users 5000 --computers 10000   # größer
python3 deploy/dev/generate-bulk-users.py --count 500                   # die Konten in ou=staff
```

Danach `down -v` und `up`, um sie zu laden. Um eine generierte Datei stattdessen in ein laufendes
Verzeichnis einzuspielen:

```bash
ldapadd -x -H ldap://127.0.0.1 -D cn=admin,dc=example,dc=org -w adminpassword -c -f deploy/dev/ad-data.ldif
```

Der Compose-Healthcheck wartet auf `cn=Domain Computers,ou=Groups,ou=Corp,dc=example,dc=org`, den
letzten Eintrag, den der Generator schreibt, sodass `--wait` erst zurückkehrt, wenn alles geladen ist.

## Nützliche Abfragen

```bash
# alles Deaktivierte, Benutzer und Computer (die bitweise UND-Regel von AD funktioniert auch in OpenLDAP)
ldapsearch -x -LLL -H ldap://127.0.0.1 -D cn=admin,dc=example,dc=org -w adminpassword \
  -b ou=Corp,dc=example,dc=org -E pr=500/noprompt '(userAccountControl:1.2.840.113556.1.4.803:=2)' dn

# Gruppen eines Kontos
ldapsearch -x -LLL -H ldap://127.0.0.1 -D cn=admin,dc=example,dc=org -w adminpassword \
  -b dc=example,dc=org '(sAMAccountName=alexei.rakhimov)' memberOf

# Computer zählen (seitenweise, damit nicht beim Größenlimit des Servers abgeschnitten wird)
ldapsearch -x -LLL -H ldap://127.0.0.1 -D cn=admin,dc=example,dc=org -w adminpassword \
  -b dc=example,dc=org -E pr=500/noprompt '(objectClass=computer)' dn | grep -c '^dn:'
```

## Samba AD

Für das, was nur ein echtes Active Directory zeigt – als `user` von AD erstellte Konten,
Sicherheitsgruppen, `unicodePwd`, die Passwortrichtlinie, per SID ermittelte geschützte Gruppen –,
enthält dieselbe Datei einen Samba-Domänencontroller hinter einem Profil, sodass er nur auf
Anforderung startet:

```bash
docker compose -f deploy/dev/docker-compose.ldap.yml --profile samba up -d samba
docker compose -f deploy/dev/docker-compose.ldap.yml cp samba:/export/ca.crt samba-ca.crt
```

Der erste Start richtet die Domäne ein und dauert etwa eine Minute
(`docker compose … logs -f samba` zeigt `Provisioned AXIA.TEST.`).

| | |
| --- | --- |
| Adresse | `ldaps://127.0.0.1:1636`, mit einem Zertifikat für `127.0.0.1` und `localhost` von der oben kopierten CA |
| Domäne, Base-DN | `AXIA.TEST`, `DC=axia,DC=test` |
| Administrator | `Administrator@axia.test` / `Axia-Admin-1` |
| Konten | `admin.demo`, `creator.demo`, `editor.demo`, `user.demo` in `axia-admins`, `axia-creators`, `axia-editors`; `it.admin` in Domain Admins ohne `adminCount`, da Samba jeden nach dem Provisioning angelegten Administrator so belässt; `disabled.demo`, deaktiviert. Jedes Passwort `Axia-Demo-1`. |

Um die API darauf zu richten, in `appsettings.Development.json`:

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

Das Bind-Konto ist dort der Administrator der Domäne, was eine echte Produktivumgebung niemals
verwenden sollte; siehe [Produktivbetrieb → Das Bind-Konto](production.md#the-bind-account).
