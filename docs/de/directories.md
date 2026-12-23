---
title: Verzeichnisse
parent: Deutsch
nav_order: 7
lang: de
description: >-
  Verwaltung von Active Directory und OpenLDAP mit Nelsar.Axia: LDAPS und StartTLS, mehrere
  Verzeichnisse gleichzeitig, Failover sowie Lese- und Schreibzugriffe.
---

# Verzeichnisse

Wie sich die Anwendung mit Active Directory- und LDAP-Servern verbindet, wie sie mit mehreren
gleichzeitig arbeitet, was sie liest und was sie schreibt. Der letzte Teil ist besonders wichtig,
bevor Sie sie auf eine Produktivumgebung richten.

## Unterstützte Verzeichnisse

| Verzeichnis | Lesen, Suchen, Anmelden | Verwalten | Hinweise |
| --- | --- | --- | --- |
| **OpenLDAP** | ja | Benutzer, Gruppen, Organisationseinheiten, Computer (mit einem AD-ähnlichen Schema) | |
| **Active Directory** | ja | Benutzer, Gruppen, Organisationseinheiten, Computer | Konten und Gruppen werden als AD-eigene `user`- und Sicherheits-`group`-Objekte angelegt. |
| **Samba AD** | ja | wie Active Directory | In der CI gegen Samba 4.22 getestet. Siehe [Samba AD](#samba-ad). |
| **Novell eDirectory** | ja | wie OpenLDAP | Weniger intensiv getestet. |
| Andere LDAP-v3-Server | wahrscheinlich | wahrscheinlich | Alles mit `person`-Einträgen, Simple Bind und Paging nach RFC 2696. |

## Provider-Typen

| | `StandardLdap` | `ActiveDirectory` |
| --- | --- | --- |
| Bibliothek | Novell LDAP (RFC 4511) | `System.DirectoryServices` |
| Betriebssystem | beliebig | **nur Windows**; Start wird anderswo verweigert |
| Verzeichnisse | AD, Samba AD, OpenLDAP, eDirectory | AD |
| Verbindungssicherheit | LDAPS, StartTLS, None | LDAPS, None (kein StartTLS) |
| Gruppen | vollständig | `501 Not Implemented` |
| Empfohlen | **ja** | nein |

Der Rest dieser Seite bezieht sich auf `StandardLdap`, sofern nicht anders angegeben.

## Verbindungssicherheit

| `Security` | Port | Auf der Leitung |
| --- | --- | --- |
| `Ldaps` (Standard) | 636 | TLS ab dem ersten Byte. |
| `StartTls` | 389 | Unverschlüsselte Verbindung, die per StartTLS hochgestuft wird; schlägt fehl, wenn das Upgrade scheitert, fällt niemals zurück. |
| `None` | 389 | Unverschlüsseltes LDAP. **Das Passwort jedes Benutzers bei der Anmeldung und das Bind-Passwort bei jeder Verbindung werden lesbar über das Netzwerk übertragen.** Wird jedes Mal als Warnung protokolliert. |

Die Anmeldung ist ein Simple Bind mit dem Passwort des Benutzers. Deshalb ist TLS hier wichtiger
als bei den meisten LDAP-Clients.

**Zertifikate werden immer überprüft.** Das Zertifikat des Servers muss auf eine CA zurückführen,
der der Host vertraut oder die in `Ldap:TrustedCaCertificatePath` angegeben ist, und muss den
Hostnamen enthalten, zu dem die API sich verbindet. Es gibt keine Einstellung, mit der eine der
beiden Prüfungen übersprungen wird. So vertrauen Sie einer internen CA, ohne sie systemweit zu
installieren:

```jsonc
"Ldap": { "TrustedCaCertificatePath": "/etc/nelsar-axia/corp-ca.pem" }
```

Die Datei kann das CA-Zertifikat oder – bei einem selbstsignierten Server – das eigene Zertifikat
des Servers enthalten. Eine Datei gilt für jedes `StandardLdap`-Verzeichnis, einschließlich der in
der Datenbank gespeicherten.

Der Widerrufsstatus (CRL/OCSP) wird nicht geprüft. Siehe
[SECURITY.md](https://github.com/Nelsar/Axia/blob/main/SECURITY.md#known-limitations).

**Active Directory** benötigt auf seinen Domänencontrollern ein Zertifikat für LDAPS (AD CS oder
eine beliebige CA, der der API-Host vertraut). AD akzeptiert Passwortänderungen (`unicodePwd`) nur
über eine verschlüsselte Verbindung; mit `Security=None` gegen AD schlägt das Setzen von
Passwörtern daher fehl.

**Global-Catalog**-Ports 3268 und 3269 werden zum Lesen akzeptiert. Jeder Schreibvorgang wird mit
einer entsprechenden Meldung abgelehnt, da der Global Catalog schreibgeschützt ist.

## Mehrere Verzeichnisse

Eine Instanz kann mehrere Verzeichnisse bedienen: zwei AD-Gesamtstrukturen, AD zusammen mit
OpenLDAP, ein Test- und ein Produktivverzeichnis.

### Woher Verzeichnisse stammen

| Quelle | Verwaltet über | Bind-Passwort | In der Anmeldeauswahl angezeigt |
| --- | --- | --- | --- |
| Abschnitt `Ldap` | Konfiguration | Konfiguration / Umgebung | als „default“ (ohne ID) |
| Datenbankzeilen | `/api/v1/providers`, Konsole → *LDAP-Provider* | verschlüsselt mit `Encryption:Key` | ja, wenn aktiv |
| Abschnitte `Ldap:Providers:{id}` | Konfiguration | Konfiguration / Umgebung | nein |

Ein Datenbankverzeichnis besitzt: Name, Host, Port, Sicherheit, Provider-Typ, Failover-Hosts,
Basis-DN, Bind-Konto und -Passwort, Benutzersuchfilter, Seitengröße sowie ein Aktiv-Flag. Ein
inaktives Verzeichnis kann weder verwendet noch ausgewählt werden.

Eine frische Datenbank enthält keine Verzeichniszeilen: Bis ein Verzeichnis hinzugefügt wird,
existiert nur das Standardverzeichnis. (Die API schreibt beim ersten Start außerdem eine Zeile in
eine veraltete Tabelle `LdapConfigurations`, die auf `localhost:389` verweist. Nichts liest sie;
sie ist kein Verzeichnis und erscheint nirgendwo.)

### Auswahl pro Anfrage

Der Header `X-LDAP-Provider-Id` benennt das Verzeichnis über die GUID der Zeile oder den Schlüssel
`Ldap:Providers:{id}`.

- **Kein Header**: das Standardverzeichnis (Abschnitt `Ldap`).
- **Bei der Anmeldung**: Der Header wählt das Verzeichnis, gegen das die Zugangsdaten geprüft
  werden. Die Konsole zeigt eine Auswahl an, sobald es mehr als eines gibt (sie liest
  `GET /api/v1/providers/selectable`, anonym und mit Rate-Limit, das nur IDs und Namen zurückgibt).
- **Nach der Anmeldung**: Das Token ist an das Verzeichnis gebunden, an dem die Anmeldung erfolgte.
  Eine Anfrage, die ein anderes Verzeichnis nennt, wird abgelehnt und niemals von einem anderen
  bedient. Das Weglassen des Headers ist in Ordnung.

Fehler werden getrennt behandelt:

| Situation | Status |
| --- | --- |
| Unbekannte oder inaktive Verzeichnis-ID | `400` |
| Verzeichnis fehlkonfiguriert (z. B. widerspricht der Port der Sicherheitseinstellung) | `502` |
| Kein Host des Verzeichnisses erreichbar | `502` |

### Failover

Die *Failover-Hosts* eines Verzeichnisses (kommagetrennt) werden nach dem Haupthost der Reihe nach
jeweils mit einem 2-Sekunden-TCP-Verbindungstest geprüft. Der erste, der antwortet, wird verwendet.
Das Ergebnis wird 30 Sekunden lang zwischengespeichert; ein Fehlschlag wird 5 Sekunden lang
zwischengespeichert, damit ein ausgefallenes Verzeichnis nicht bei jeder Anfrage erneut getestet
wird.

Das Ändern von Host, Port oder Failover-Hosts eines Verzeichnisses **erfordert die erneute Eingabe
des Bind-Passworts**. Andernfalls würde das gespeicherte Passwort an die neue Zieladresse gesendet
werden. Auch das Umstellen der Sicherheit auf `None` erfordert die erneute Eingabe: Das
gespeicherte Passwort würde sonst unverschlüsselt über das Netzwerk übertragen. Der Wechsel zwischen
`Ldaps` und `StartTls` oder das Einschalten der Verschlüsselung erfordert dies nicht.

Verzeichnisse, die vor Einführung von LDAPS angelegt wurden, wurden durch die Migration
`AddProviderSecurity` auf `None` gesetzt, damit sie weiter funktionierten. Die Konsole kennzeichnet
sie als *nicht verschlüsselt*.

## Was die Anwendung liest

### Konten

- Ein Konto ist jeder Eintrag mit `objectClass=person`, der **nicht** `computer` oder `contact` ist.
  Computer und Kontakte werden bei jeder Benutzersuche, Auflistung und jedem Schreibvorgang
  ausgeschlossen.
- Bei der Anmeldung wird der Anmeldename unterhalb des Basis-DN gesucht, wobei nacheinander geprüft
  wird: `Ldap:UserSearchFilter` (`{0}` wird durch den maskierten Anmeldenamen ersetzt), dann
  `mail`, `userPrincipalName`, `sAMAccountName` und `uid` gleich dem Anmeldenamen sowie bei einem
  `user@domain`-Anmeldenamen `sAMAccountName` oder `uid` gleich dem Teil vor `@`. Dieser letzte
  Schritt ist für AD-Konten gedacht, die sich per implizitem UPN anmelden, ohne ein
  `userPrincipalName`-Attribut zu tragen. Das Passwort wird anschließend gegen den ersten
  gefundenen Kontoeintrag gebunden. Wenn sich zwei Konten einen Anmeldenamen oder eine Adresse
  teilen, gewinnt das zuerst gefundene – halten Sie diese daher eindeutig.
- Gelesene Attribute: `cn`, `displayName`, `mail`, `uid`, `sAMAccountName`, `userPrincipalName`,
  `memberOf`, `objectClass`, `adminCount`, `objectSid`.
- `GET /api/v1/users/{id}/attributes` gibt jedes Attribut des Eintrags zurück, wobei
  zugangsdatenähnliche Attribute (Passwörter, LAPS) namentlich aufgeführt, ihre Werte jedoch
  zurückgehalten werden.

### Gruppenmitgliedschaft

Mitgliedschaften – für Rollen und für die Anzeige – werden von beiden Seiten gelesen, sodass auch
ein Verzeichnis ohne das `memberof`-Overlay funktioniert:

| Gruppenklasse | Mitgliedschaftsattribut | Abgeglichen über |
| --- | --- | --- |
| AD `group`, `groupOfNames` | `member` | Konto-DN |
| `groupOfUniqueNames` | `uniqueMember` | Konto-DN |
| `posixGroup` | `memberUid` | Anmeldename des Kontos |
| beliebig | das eigene `memberOf` des Kontos | Gruppen-DN |

**Verschachtelte Gruppen werden nicht verfolgt.** Ordnen Sie die Gruppe zu, in der ein Konto direkt
Mitglied ist.

`memberUid` benennt einen Anmeldenamen, keinen Eintrag, und bleibt in der Gruppe bestehen, nachdem
das Konto gelöscht wurde. Das Anlegen eines Kontos, dessen Anmeldenamen noch eine `posixGroup`
aufführt, wird daher mit `409` abgelehnt, da das neue Konto sonst im Moment seiner Anmeldung dieser
Gruppe beitreten – und deren Rolle erhalten – würde. Entfernen Sie zuerst den Anmeldenamen aus der
Gruppe oder verwenden Sie eine andere Adresse.

### Auflistungen

Verzeichnisweite Auflistungen (alle Benutzer, Gruppen, Organisationseinheiten, Computer) verwenden
RFC 2696 Paged Results mit der Seitengröße `UserSearchPageSize` (500). Sie lesen das gesamte
Verzeichnis und paginieren das Ergebnis für den Client. Bricht das Verzeichnis eine Auflistung
vorzeitig ab, werden die bereits gelesenen Seiten mit `isComplete: false` zurückgegeben, anstatt sie
als vollständige Menge darzustellen. Häufige Ursachen sind ein serverseitiges Größen- oder
Zeitlimit oder eine unterbrochene Verbindung.

### Computer

Einträge mit `objectClass=computer` (AD) oder `objectClass=device` (RFC 4519, wie es OpenLDAP für
Drucker und Appliances verwendet). Bei `device`-Einträgen werden Betriebssystem und Aktivierungsstatus
als leer/`null` gemeldet und nicht erraten.

## Was die Anwendung schreibt

Alles wird mit dem Bind-Konto geschrieben. Distinguished Names und Filterwerte werden maskiert.

### Passwörter

Werden so gesetzt, wie das Verzeichnis sie hasht, niemals als Klartextattribut. Das Verfahren wird
aus dem Root-DSE des Verzeichnisses erkannt:

| Verzeichnis kündigt an | Verfahren |
| --- | --- |
| AD-Fähigkeiten | Ersetzen von `unicodePwd` (verschlüsselte Verbindung erforderlich) |
| Extended Operation „Password Modify“ (RFC 3062) | Password Modify |
| keines von beiden | abgelehnt: Es wird kein Passwort geschrieben |

Wird ein neues Konto angelegt und sein Passwort anschließend abgelehnt (z. B. durch eine
Richtlinie), wird das halb angelegte Konto wieder gelöscht.

### Neue Konten

`POST /api/v1/users`, Massenanlage-Zeilen und Selbstregistrierung legen jeweils ein Konto an und
setzen dann sein Passwort. Welche Art von Konto entsteht, entscheidet der Root-DSE des
Verzeichnisses: Active Directory (von Windows oder Samba) gibt dies in `supportedCapabilities` an.

In Active Directory:

```
dn: CN=<name>,<Ldap:BaseDn>
objectClass: top, person, organizationalPerson, user
cn, displayName: <name>
sn: <last word of name>
mail: <e-mail>
sAMAccountName: <local part of the e-mail>
```

AD legt es deaktiviert an; sobald das Passwort gesetzt ist, wird `userAccountControl` zu `512`
(`NORMAL_ACCOUNT`: aktiviert, Passwort erforderlich). Der Anmeldename muss ein gültiger
`sAMAccountName` sein – höchstens 20 Zeichen, keines der Zeichen
`" / \ [ ] : ; | = , + * ? < >` – und wird andernfalls mit `400` abgelehnt, bevor etwas
geschrieben wird. Ein im Basis-DN bereits vergebener Name ergibt `409`.

Anderswo:

```
dn: uid=<local part of the e-mail>,<Ldap:BaseDn>
objectClass: top, person, organizationalPerson, inetOrgPerson
cn, displayName: <name>
sn: <last word of name>
mail: <e-mail>
uid: <local part>
```

- Neue Konten landen immer im **Basis-DN**, nicht in einer gewählten OU. Verschieben Sie sie
  anschließend mit den Werkzeugen Ihres Verzeichnisses.
- Wird das Passwort abgelehnt oder lässt sich das Konto nicht aktivieren, wird der halb angelegte
  Eintrag wieder gelöscht.

### Kontoänderungen

| Änderung | Attribut |
| --- | --- |
| Name | `displayName` |
| E-Mail | nur `mail`. RDN und `uid` bleiben bestehen, sodass sich der Anmeldename nicht ändert. |
| Passwort | wie oben |
| Löschen | der Eintrag |

Konten werden immer per DN adressiert, niemals durch erneutes Suchen nach einem Anmeldenamen oder
einer Adresse.

### Gruppen

- Beim Anlegen in Active Directory werden `objectClass: top, group` mit `cn`, `sAMAccountName`
  (derselbe Name), `groupType: -2147483646` – eine globale Sicherheitsgruppe, wie sie ADs eigene
  Werkzeuge erstellen – sowie die Mitglieder geschrieben. Anderswo `objectClass: top, groupOfNames`
  mit `cn` und den Mitgliedern. In beiden Fällen ist mindestens ein Mitglied erforderlich, sowie eine
  `description`, falls angegeben.
- Das Umbenennen einer AD-Gruppe ändert ihr `cn`, nicht ihren `sAMAccountName` (ihren
  Prä-Windows-2000-Namen).
- Umbenennen, Verschieben, Beschreibung und Mitgliedschaft funktionieren sowohl bei AD `group` als
  auch bei `groupOfNames` und `groupOfUniqueNames`. Das Speichern der Mitgliedschaft **ersetzt sie
  vollständig** durch die gesendete Liste.

### Organisationseinheiten

`objectClass: top, organizationalUnit` mit `ou` und `description`. Umbenennen und Verschieben sind
LDAP-ModDN-Operationen. Das Löschen einer Einheit, die noch Einträge enthält, wird vom Verzeichnis
verweigert und als `409` gemeldet; nichts wird rekursiv gelöscht.

### Computer

Beim Anlegen wird das AD-Format geschrieben:

```
objectClass: top, person, organizationalPerson, user, computer
cn: <name>
sAMAccountName: <name>$
userAccountControl: 4096           (WORKSTATION_TRUST_ACCOUNT)
description, dNSHostName           (when given)
```

Dies *bereitet ein Konto vor* (Pre-Staging), das ein Rechner beim Domänenbeitritt übernehmen kann.
Es fügt keinen Rechner zur Domäne hinzu. Unter OpenLDAP muss die Klasse `computer` im Schema
existieren, und OpenLDAPs `person` erfordert `sn`, das nicht geschrieben wird, sodass **das Anlegen
von Computern gegen OpenLDAP fehlschlägt** (`502`). Alles andere funktioniert.

Aktivieren und Deaktivieren schalten Bit `0x2` von `userAccountControl` um und lassen die übrigen
Flags unberührt. Umbenennen aktualisiert `cn` und `sAMAccountName`. **Das Löschen eines
Computerkontos widerruft die Vertrauensstellung des beigetretenen Rechners**; er muss der Domäne
erneut beitreten.

### Was niemals geändert wird

- Das Bind-Konto selbst (`Ldap:AdminUsername`), durch niemanden.
- Alles Privilegierte – in Active Directory eine seiner geschützten Gruppen, per SID ermittelt, oder
  ein beliebig tief verschachteltes Mitglied davon, oder alles mit `adminCount=1`; sowie eine Gruppe
  in `DirectoryProtection:ProtectedGroups` und ihre Mitglieder –, außer durch einen Aufrufer, der
  über jede Berechtigung verfügt.

Siehe [Zugriffskontrolle](access-control.md#geschützte-ziele).

## Ein Verzeichnis vorbereiten

### Active Directory

1. LDAPS auf den Domänencontrollern mit einem Zertifikat, dessen Name zu dem passt, wohin sich die
   API verbindet.
2. Ein Dienstkonto für den Bind (siehe
   [Produktivbereitstellung → Das Bind-Konto](production.md#das-bind-konto)), kein Domänen-Admin.
3. Sicherheitsgruppen für die Rollen (z. B. `Axia-Admins`, `Axia-Editors`). Tragen Sie Personen
   direkt darin ein; Verschachtelungen werden nicht verfolgt.
4. `RoleMappings:GroupDns:Admin` auf den DN der Admin-Gruppe setzen.
5. `UserSearchFilter`: Der Standard funktioniert. Computer und Kontakte werden von der API selbst
   von der Anmeldung ausgeschlossen, unabhängig vom Filter.
6. `UserSearchPageSize` kleiner oder gleich ADs `MaxPageSize` (1000).

### Samba AD

Ein Samba-Domänencontroller verhält sich für die API über `ProviderType: StandardLdap` wie Active
Directory: Die obigen Schritte gelten ebenso wie alles, was auf dieser Seite über AD steht. Was
sich unterscheidet:

1. **LDAPS oder StartTLS.** Samba lehnt einen Simple Bind über unverschlüsseltes LDAP standardmäßig
   ab (`ldap server require strong auth = yes`), sodass `Security: None` beim Bind fehlschlägt;
   belassen Sie es dabei.
2. **Das Zertifikat.** Samba erstellt beim ersten Start ein selbstsigniertes Zertifikat unter
   `/var/lib/samba/private/tls/` nur für den eigenen Namen des Servers. Verbinden Sie sich entweder
   über diesen Namen und vertrauen Sie seiner `ca.pem` über `Ldap:TrustedCaCertificatePath`, oder –
   besser – geben Sie Samba ein Zertifikat Ihrer CA mit jedem Namen, den die API verwenden könnte
   (`tls certfile`, `tls keyfile`, `tls cafile` in `smb.conf`).
3. **Delegation** wird mit `samba-tool dsacl set` oder über ADUC unter Windows am Samba-DC
   eingerichtet, genau wie bei Windows AD. Das Bind-Konto sollte weiterhin kein Domänen-Admin sein.
4. **Kein SDProp.** Samba setzt `adminCount` niemals bei einem Administrator, der nach Erstellung
   der Domäne angelegt wurde ([Samba-Bug 13954](https://bugzilla.samba.org/show_bug.cgi?id=13954)).
   Die API verlässt sich nicht darauf: Geschützte Gruppen werden per SID und ihre Mitglieder über
   ADs Mitgliedschaftsketten-Regel ermittelt, die Samba beide beantwortet.
5. **Ein zurückgesetztes Passwort** macht das alte nicht sofort ungültig: Samba akzeptiert das
   vorherige Passwort noch `old password allowed period` Minuten lang, standardmäßig 60.
6. `ProviderType: ActiveDirectory` (Windows’ `System.DirectoryServices`) ist gegen Samba nicht
   getestet; verwenden Sie `StandardLdap`.

[`deploy/dev/samba`](https://github.com/Nelsar/Axia/tree/main/deploy/dev/samba) erstellt einen
Samba-Domänencontroller mit Demo-Konten; die CI führt bei jedem Pull Request `SambaAdTests` dagegen
aus. Siehe [Lokales Testverzeichnis](local-directory.md#samba-ad).

### OpenLDAP

1. TLS (`olcTLSCertificateFile` usw.) und `Security: Ldaps` oder `StartTls`.
2. Ein Bind-Konto mit Schreibzugriff auf die von ihm verwalteten Teilbäume über ACLs. Vermeiden Sie
   in der Produktivumgebung das Binden als Root-DN der Datenbank: Dieser umgeht ACLs und Limits.
3. Die Extended Operation „Password Modify“ (in `slapd` standardmäßig aktiviert), damit Passwörter
   vom Server gehasht werden.
4. Rollengruppen (`groupOfNames` ist am einfachsten).
5. `DirectoryProtection:ProtectedGroups` mit den Gruppen, deren Mitglieder das Verzeichnis
   administrieren, sowie der Admin-Gruppe.
6. Für Computerkonten ein Schema mit ADs `computer`-Klasse.
   [`deploy/dev/ad-schema.ldif`](https://github.com/Nelsar/Axia/blob/main/deploy/dev/ad-schema.ldif)
   ist ein solches. Beachten Sie die obige `sn`-Einschränkung.
