---
title: Zugriffskontrolle
parent: Deutsch
nav_order: 8
lang: de
description: >-
  Rollenbasierter Zugriff in Nelsar.Axia: Rollen, der Berechtigungskatalog, Rollenzuordnungen aus
  Verzeichnisgruppen, geschützte Konten und Gruppen.
---

# Zugriffskontrolle

Wer darf was tun und wie wird das entschieden.

Kurz gesagt: **Die Anmeldung beweist, wer Sie sind** (ein LDAP-Bind). **Ihre Verzeichnisgruppen bestimmen Ihre
Rollen** (Rollenzuordnungen). **Ihre Rollen bestimmen Ihre Berechtigungen** (Rollenberechtigungen). **Jeder Vorgang
prüft eine Berechtigung**, und Vorgänge für andere Konten und Gruppen prüfen zusätzlich, dass das Ziel
nicht über mehr Rechte verfügt als Sie.

## Berechtigungen

Der Katalog ist im Code festgelegt. Jede Berechtigung schützt genau eine Art von Vorgang.

| Berechtigung | Erlaubt |
| --- | --- |
| `users.read` | Ein Konto nachschlagen, Konten suchen, die Rohattribute eines Kontos lesen. |
| `users.list` | Alle Konten im Verzeichnis auflisten (`GET /api/v1/users`). |
| `users.create` | Ein Konto erstellen. |
| `users.update` | Name, E-Mail-Adresse oder Passwort eines Kontos ändern. |
| `users.delete` | Ein Konto löschen. |
| `users.bulk` | Massenvorgänge (Batches) synchron oder in der Warteschlange einreichen und deren Status lesen. Jede Zeile benötigt außerdem `users.create` oder `users.update`. |
| `users.generate` | Den Login-Generator und seine Konfliktprüfung ausführen. |
| `groups.read` | Gruppen auflisten und lesen. |
| `groups.manage` | Gruppen erstellen, umbenennen, verschieben, Mitgliedschaften bearbeiten und Gruppen löschen. |
| `orgunits.read` | Organisationseinheiten auflisten und lesen. |
| `orgunits.manage` | Einheiten erstellen, umbenennen, verschieben und löschen. |
| `computers.read` | Computerkonten auflisten und lesen. |
| `computers.manage` | Computerkonten erstellen, umbenennen, verschieben, aktivieren/deaktivieren und löschen. |
| `audit.read` | Das Audit-Protokoll lesen. |
| `providers.manage` | Die in der Datenbank gespeicherten Verzeichnisse verwalten. |
| `ratelimits.manage` | Rate-Limit-Einstellungen lesen und ändern. |
| `roles.manage` | Rollenzuordnungen bearbeiten und festlegen, was jede Rolle tun darf. **De facto Root**: Wer diese Berechtigung besitzt, kann sich selbst alle anderen gewähren. |

`GET /api/v1/me/permissions` liefert die aktuell für den Aufrufer geltenden Berechtigungen zurück.

## Rollen

Fünf feste Rollen: `Admin`, `UserCreator`, `UserEditor`, `UserDeleter`, `User`.

Was jede Rolle bei einer neuen Datenbank umfasst:

| Berechtigung | User | UserCreator | UserEditor | UserDeleter | Admin |
| --- | :-: | :-: | :-: | :-: | :-: |
| `users.read` | ✓ | ✓ | ✓ | ✓ | ✓ |
| `groups.read` | ✓ | ✓ | ✓ | ✓ | ✓ |
| `orgunits.read` | ✓ | ✓ | ✓ | ✓ | ✓ |
| `computers.read` | ✓ | ✓ | ✓ | ✓ | ✓ |
| `users.list` | | ✓ | | | ✓ |
| `users.create` | | ✓ | | | ✓ |
| `users.generate` | | ✓ | | | ✓ |
| `users.bulk` | | ✓ | ✓ | | ✓ |
| `users.update` | | | ✓ | | ✓ |
| `users.delete` | | | | ✓ | ✓ |
| `groups.manage`, `orgunits.manage`, `computers.manage` | | | | | ✓ |
| `audit.read`, `providers.manage`, `ratelimits.manage`, `roles.manage` | | | | | ✓ |

Hinweise:

- **`User`** erhält jeder. Ein Konto, das keiner zugeordneten Gruppe angehört, meldet sich als `User` an und kann somit
  nur lesen und sonst nichts.
- **Änderungen an der Verzeichnisstruktur** (Gruppen, Einheiten, Computer) sind standardmäßig nur für Admin zulässig,
  da die Gruppenverwaltung ein Weg zu jeder Rolle ist: Man könnte sich selbst zur Gruppe hinzufügen, die Admin zugeordnet ist.
- **`users.bulk` verleiht niemals zusätzliche Rechte.** Die Erstellungszeilen eines Batches erfordern `users.create` und die Aktualisierungszeilen
  `users.update`; dies wird beim Einreichen und erneut bei der Ausführung eines Auftrags in der Warteschlange geprüft.

### Berechtigungen einer Rolle bearbeiten

`PUT /api/v1/roles/{role}/permissions` oder die Rollenansicht der Konsole erfordert `roles.manage`.
Es gelten drei Regeln:

- `Admin` kann nicht bearbeitet werden. Diese Rolle besitzt immer alle Berechtigungen.
- `roles.manage` kann keiner anderen Rolle gewährt werden.
- Niemand kann eine Berechtigung gewähren, die er nicht selbst besitzt.

Änderungen wirken sich innerhalb von 30 Sekunden auf angemeldete Sitzungen aus (Berechtigungs-Cache).

Hinweis zum Upgrade: Ein früherer Build gewährte jedem angemeldeten Konto die Verwaltungsberechtigungen. Die
Migration `RevokeAccidentalDefaultGrants` entfernt beim Upgrade genau diese Berechtigungen.

## Rollenzuordnungen

Eine Rollenzuordnung besagt: *Mitglieder dieser Verzeichnisgruppe erhalten diese Rolle*.

| Feld | Bedeutung |
| --- | --- |
| `groupName` | Der **vollständige Distinguished Name** der Gruppe. Wird normalisiert gespeichert. |
| `roleName` | Eine der fünf Rollen. |
| `providerId` | Eine Verzeichnis-ID, um die Zuordnung nur dort anzuwenden, oder leer für jedes Verzeichnis. |
| `priority` | Reihenfolge für die *angezeigte* Rolle eines Kontos. Niedrigere Werte haben Vorrang. |

Wie sie pro Anfrage angewendet werden:

1. Die Gruppen des angemeldeten Kontos lesen (siehe [Verzeichnisse → Gruppenmitgliedschaft](directories.md#gruppenmitgliedschaft)).
2. Jede Zuordnung sammeln, deren Gruppe zu diesen gehört – sowohl aus den Zuordnungen dieses Verzeichnisses als auch aus den globalen.
3. **Die Berechtigungen sind die Vereinigungsmenge** all dessen, was diese Rollen gewähren. Wenn keine Zuordnung zutrifft, hat das
   Konto die Rolle `User` und deren Berechtigungen. `User` wird nicht zusätzlich zu zugeordneten Rollen vergeben,
   sodass eine Rolle, aus der Sie alle Berechtigungen entfernen, tatsächlich nichts gewährt; die Standardberechtigungen umfassen die
   Leseberechtigungen in jeder Rolle.
4. Die einzelne Rolle, die in der Konsole und in `UserDto.role` angezeigt wird, ist der erste Treffer: Eine auf
   dieses Verzeichnis beschränkte Zuordnung hat Vorrang vor einer globalen für dieselbe Gruppe, danach entscheidet die niedrigere `priority`. Dies
   dient nur der Anzeige und schränkt die Berechtigungen aus Schritt 3 nicht ein.

Zuordnungen stammen aus zwei Quellen:

- **Konfiguration**, `RoleMappings:GroupDns`: Werden bei einer neuen Datenbank als globale Zuordnungen vorbefüllt. Siehe
  [Konfiguration](configuration.md#rolemappings).
- **Die API und die Konsole**: `/api/v1/role-mappings`, erfordert `roles.manage`. Neue und bearbeitete
  Zuordnungen müssen die Gruppe per DN angeben.

### Zuordnungen nach Namen (veraltet)

Builds vor den DN-Zuordnungen speicherten nur den CN der Gruppe (`Administrators`). Eine solche Zuordnung trifft auf
**jede** Gruppe mit diesem CN irgendwo im Verzeichnis zu, sodass jeder, der eine Gruppe erstellen darf,
seine eigene `Administrators`-Gruppe anlegen könnte. Sie werden daher:

- standardmäßig **ignoriert**, wobei bei jedem Start für jede solche Zuordnung ein Fehler protokolliert und sie in der Konsole markiert wird;
- einmalig automatisch in DNs umgewandelt, sofern es sich um globale Zuordnungen von Rollen handelt, die in
  `RoleMappings:GroupDns` aufgeführt sind;
- nur dann wieder berücksichtigt, wenn `RoleMappings:AllowMappingsByName=true` gesetzt ist, was die Sicherheitslücke wieder öffnet.

Die API verweigert den Start, solange keine Zuordnung Admin per DN gewährt.

## Geschützte Ziele

Eine Berechtigung legt fest, welche Art von Änderung Sie vornehmen dürfen, nicht an wem. Die Verzeichnisoperationen laufen über das
Bind-Konto, das jeden ändern kann. Daher fügen Vorgänge für ein anderes Konto oder eine andere Gruppe eine zweite
Prüfung hinzu: **Das Ziel darf nicht über mehr Rechte verfügen als der Aufrufer.**

| Ziel | Wer es ändern darf |
| --- | --- |
| Ein Konto, dessen Berechtigungen hier keine Teilmenge Ihrer eigenen sind | niemand außer jemandem, der mindestens diese Berechtigungen besitzt |
| Eine Gruppe, die einer Rolle zugeordnet ist, welche etwas gewährt, das Ihnen fehlt | ebenso |
| Ein Konto oder eine Gruppe, die von Active Directory geschützt wird: eine der geschützten Gruppen (Domain Admins, Enterprise Admins, Schema Admins, Administrators, Account/Server/Backup/Print Operators, …), jedes Mitglied einer solchen Gruppe unabhängig von der Verschachtelungstiefe, der integrierte Administrator und `krbtgt` sowie jedes Objekt mit `adminCount=1` | nur ein Aufrufer, der **jede** Berechtigung besitzt |
| Eine in `DirectoryProtection:ProtectedGroups` aufgeführte Gruppe und ihre Mitglieder | nur ein Aufrufer, der **jede** Berechtigung besitzt |
| Das Bind-Konto (`Ldap:AdminUsername`) | **niemand** |
| Ein Computer, der ein Domänencontroller ist (beschreibbar oder schreibgeschützt), ein kritisches Systemobjekt, ein Mitglied einer geschützten Gruppe oder `adminCount=1` besitzt | nur ein Aufrufer, der **jede** Berechtigung besitzt |
| Eine Organisationseinheit beim Umbenennen oder Verschieben, beurteilt nach dem, was sich darunter befindet: eine einer Rolle zugeordnete Gruppe, alles oben Genannte, das Bind-Konto | wie für das, was sich darunter befindet |

Die Mitgliedschaft wird bei Bedarf beim Verzeichnis abgefragt – anhand der SIDs der Gruppen und der
AD-Mitgliedschaftskettenregel –, anstatt sie allein aus `adminCount` zu lesen. `adminCount` wird von SDProp gesetzt,
das unter Windows einmal pro Stunde läuft, sodass ein neuer Domänenadministrator bis zum nächsten Durchlauf ungeschützt
blieb; Samba besitzt kein SDProp und setzt das Attribut bei einem nach der Domänenerstellung angelegten Administrator nie.

Dies gilt für das Aktualisieren, Zurücksetzen des Passworts und Löschen von Konten (einzeln und im Batch),
für das Ändern, Ändern der Mitgliedschaften und Löschen von Gruppen, für das Ändern, Aktivieren, Deaktivieren und Löschen
von Computern sowie für das Umbenennen und Verschieben von Organisationseinheiten. Eine abgelehnte Batch-Zeile lässt nur
diese einzelne Zeile fehlschlagen.

Eine Einheit wird anhand ihres Inhalts beurteilt, da das Umbenennen oder Verschieben alles darunter Befindliche neu
adressiert: Eine per DN einer Rolle zugeordnete Gruppe passt nicht mehr zu ihrer Zuordnung, und eine Gruppe in `ProtectedGroups`
verliert ihren Schutz. Das bloße Ändern der Beschreibung einer Einheit oder deren Löschen (das Verzeichnis verweigert
das Löschen nicht leerer Einheiten) verschiebt nichts mit und wird nicht geprüft.

Beispiele:

- Ein Bearbeiter kann das Passwort eines Kollegen zurücksetzen, nicht aber das eines Administrators.
- Jemand mit `groups.manage` kann sich selbst nicht zu der Gruppe hinzufügen, die Admin zugeordnet ist, es sei denn,
  er besitzt bereits alle Berechtigungen von Admin.
- Ein Domänenadministrator, dessen Gruppen keiner Rolle zugeordnet sind, ist hier ein einfacher `User`, sein Konto ist
  aber dennoch geschützt, da es zu den Domain Admins gehört.
- Jemand mit `orgunits.manage` kann die Einheit, die die Admin zugeordnete Gruppe enthält, nicht verschieben – andernfalls
  hätte diese Person mit `users.update` das Passwort eines Administrators zurücksetzen können, während die Zuordnung
  niemandem mehr entsprach, und die Einheit anschließend zurückverschieben können.
- Jemand mit `computers.manage` kann eine Arbeitsstation deaktivieren, nicht aber einen Domänencontroller.

Die Ablehnung erfolgt mit einem `403`, der nicht verrät, welche Berechtigung das Ziel besitzt; die Einzelheiten stehen
im Protokoll.

## Sitzungen und Tokens

- Ein Token wird nach einem erfolgreichen Bind ausgestellt und gilt für `Jwt:ExpiresInMinutes` (60) Minuten.
- Es enthält den DN des Eintrags und das Verzeichnis. Berechtigungen sind **nicht** darin enthalten; sie werden bei
  jeder Anfrage neu eingelesen (30-Sekunden-Cache).
- Das Entfernen einer Person aus einer zugeordneten Gruppe wird innerhalb von 30 Sekunden wirksam.
- Das Löschen des Kontos oder dessen Deaktivierung im Verzeichnis beendet seine Sitzung innerhalb von 30 Sekunden:
  Die nächste Anfrage wird mit `401` beantwortet. Deaktiviert bedeutet: deaktiviert oder abgelaufen in Active Directory
  (`userAccountControl`, `accountExpires`), durch einen Administrator über die Passwortrichtlinie von OpenLDAP
  gesperrt (`pwdAccountLockedTime` mit dem Wert `000001010000Z`) oder `loginDisabled` in eDirectory.
- Eine Kontosperrung nach fehlgeschlagenen Anmeldeversuchen beendet eine Sitzung absichtlich **nicht**: Jeder kann eine solche
  durch falsche Passworteingaben auslösen. Sie verhindert lediglich eine neue Anmeldung beim Bind.
- Es gibt keine serverseitige Abmeldung und keinen Widerruf, sodass ein gestohlenes Token bis zu seinem Ablauf verwendbar bleibt.
  Verkürzen Sie die Gültigkeitsdauer, wo dies relevant ist.
- Tokens, die von Builds vor der Einführung DN-gebundener Sitzungen ausgestellt wurden, enthalten keinen DN und werden abgelehnt; eine erneute Anmeldung
  stellt ein neues Token aus.

## Die Konsole ist keine Sicherheitskontrolle

Die Konsole blendet Menüs und Schaltflächen aus Komfortgründen je nach Rolle aus. Jede hier beschriebene Prüfung wird
von der API durchgeführt. Eine manuell erstellte Anfrage erhält exakt dieselbe Antwort wie eine Anfrage aus der Konsole.
