---
title: Warum memberOf in OpenLDAP leer ist und wie Sie das beheben
parent: Blog
grand_parent: Deutsch
nav_order: 5
lang: de
description: >-
  Warum memberOf in OpenLDAP leer ist: das memberof-Overlay, die drei Fälle, in denen es dennoch
  falsch liegt (Backfill, Objektklasse, Verschachtelung), und die umgekehrte Gruppensuche, die
  ohne das Overlay funktioniert.
---

# Warum memberOf in OpenLDAP leer ist und wie Sie das beheben

Sie fragen einen Benutzer in OpenLDAP ab, erwarten seine Gruppen in `memberOf`, doch das Attribut
fehlt – oder es ist leer, obwohl der Benutzer eindeutig Mitglied einer Gruppe ist. Ein Filter wie
`(memberOf=cn=admins,ou=groups,dc=example,dc=org)` liefert niemanden zurück. In Active Directory
funktioniert das einfach; in OpenLDAP nicht.

Der Grund ist simpel und überrascht fast jeden: **OpenLDAP pflegt `memberOf` standardmäßig
nicht.** Die Mitgliedschaft wird auf der *Gruppe* gespeichert (`member` verweist auf den Benutzer),
nicht auf dem Benutzer. Der Rückverweis auf dem Benutzer existiert nur, wenn Sie ihn aktivieren.
Hier erfahren Sie, wie das geht – und vor allem, warum Sie sich ohnehin besser nicht darauf
verlassen sollten.

## Warum es leer ist

In Active Directory wird `memberOf` berechnet und ist immer vorhanden. In OpenLDAP ist eine
Gruppe ein `groupOfNames`-Objekt, dessen `member`-Attribute die Benutzer auflisten. Nichts schreibt
den Rückverweis auf jeden Benutzer, solange nicht das **`memberof`-Overlay** (`slapo-memberof`)
geladen ist. Eine Standardinstallation lädt es nicht, sodass `memberOf` schlicht nie befüllt wird.

## Lösung 1: Das memberof-Overlay aktivieren

Bei einem modernen Setup mit `cn=config` (dynamische Konfiguration) laden Sie das Modul und
hängen das Overlay an Ihre Datenbank an. Passen Sie `{1}mdb` an Ihre tatsächliche Datenbank an
(zu prüfen mit `ldapsearch -Y EXTERNAL -H ldapi:/// -b cn=config olcDatabase`):

```ldif
# Modul laden (einmal pro Server)
dn: cn=module{0},cn=config
changetype: modify
add: olcModuleLoad
olcModuleLoad: memberof

# Overlay an die Datenbank anhängen
dn: olcOverlay=memberof,olcDatabase={1}mdb,cn=config
changetype: add
objectClass: olcOverlayConfig
objectClass: olcMemberOf
olcOverlay: memberof
olcMemberOfRefInt: TRUE
olcMemberOfGroupOC: groupOfNames
olcMemberOfMemberAD: member
olcMemberOfMemberOfAD: memberOf
```

Wenden Sie die Konfiguration mit `ldapmodify -Y EXTERNAL -H ldapi:/// -f memberof.ldif` an.

Fügen Sie außerdem das **Overlay für referenzielle Integrität (`refint`)** hinzu, damit `memberOf`
(und `member`) korrekt bleiben, wenn ein Eintrag umbenannt oder gelöscht wird – ohne dieses
Overlay hinterlässt das Löschen eines Benutzers verwaiste `member`-Werte:

```ldif
dn: cn=module{0},cn=config
changetype: modify
add: olcModuleLoad
olcModuleLoad: refint

dn: olcOverlay=refint,olcDatabase={1}mdb,cn=config
changetype: add
objectClass: olcOverlayConfig
objectClass: olcRefintConfig
olcOverlay: refint
olcRefintAttribute: memberof member manager owner
```

## Die drei Haken, die beim Overlay bleiben

Mit dem Aktivieren ist es nicht getan. Genau in diesen Fällen liefert `memberOf` weiterhin
falsche Ergebnisse:

1. **Es trägt keine Altbestände nach (kein Backfill).** Das Overlay pflegt `memberOf` nur für
   Mitgliedschaften, die *nach* dem Laden geändert werden. Benutzer, die bereits in Gruppen waren,
   erhalten keinen Eintrag, bis ihre Mitgliedschaft neu geschrieben wird. Um bestehende Einträge
   zu befüllen, fügen Sie die Mitgliedschaften erneut hinzu (jedes `member` entfernen und wieder
   hinzufügen) oder laden Sie die Datenbank mit `slapcat` / `slapadd` neu.
2. **Es überwacht nur eine Objektklasse und ein Attribut.** Standardmäßig ist das `groupOfNames`
   mit `member`. Wenn Ihre Gruppen **`groupOfUniqueNames`** (mit `uniqueMember`) oder POSIX
   **`posixGroup`** (mit `memberUid`) verwenden, ignoriert das Overlay sie und `memberOf` bleibt
   für diese Mitgliedschaften leer. Sie können `olcMemberOfGroupOC` / `olcMemberOfMemberAD` auf
   eine andere Variante umstellen, aber nicht auf alle gleichzeitig.
3. **Es löst keine verschachtelten Gruppen auf.** `memberOf` führt nur die Gruppen auf, in denen
   der Benutzer *direktes* Mitglied ist. Ist ein Benutzer in einer Gruppe, die ihrerseits Mitglied
   einer anderen Gruppe ist, erscheint die äußere Gruppe nicht.

In einer replizierten Umgebung gibt es noch einen vierten Punkt: Betreiben Sie das Overlay dort,
wo Schreibvorgänge stattfinden, und lassen Sie die Replikation das resultierende `memberOf` an
die Replikate übertragen, statt es auf jedem Server unabhängig hinzuzufügen.

## Lösung 2 (die robuste): gar nicht auf memberOf verlassen

Wenn Sie eigentlich wissen möchten „In welchen Gruppen ist dieser Benutzer?“ – für eine Anmeldung,
eine Berechtigungsprüfung oder eine Anwendung –, dann besteht die zuverlässige Antwort darin,
**von der Gruppenseite her zu suchen**. Das funktioniert unabhängig davon, ob das Overlay geladen
ist und welche Objektklasse Ihre Gruppen verwenden. Fragen Sie das Verzeichnis nach jeder Gruppe,
die diesen Benutzer nennt – in allen drei Mitgliedschaftsformen gleichzeitig:

```text
(|(&(objectClass=groupOfNames)(member=<userDN>))
  (&(objectClass=groupOfUniqueNames)(uniqueMember=<userDN>))
  (&(objectClass=posixGroup)(memberUid=<uid>)))
```

Mit ein paar Regeln bleibt das sicher:

- **Maskieren (escapen) Sie den eingesetzten DN.** Ein Name kann Klammern oder ein Sternchen
  enthalten; unmaskiert beenden diese den Filter vorzeitig oder weiten ihn auf die Gruppen anderer
  Benutzer aus (Escaping nach RFC 4515).
- Die Abfrage liefert **direkte** Mitgliedschaften, genau wie das Overlay; lösen Sie
  Verschachtelungen nur dann selbst auf, wenn Sie sie tatsächlich benötigen.
- Es ist eine zusätzliche Abfrage pro Benutzer – völlig in Ordnung für eine Anmeldung oder eine
  Berechtigungsprüfung, allerdings nicht, um Tausende von Benutzern auf einmal aufzulisten.

Im Code sollten Sie diesen Ansatz bevorzugen, weil er keine serverseitigen Voraussetzungen hat und
nicht daran scheitern kann, dass niemand das Overlay geladen hat. Eine Anwendung, die stillschweigend
eine leere Gruppenliste erhält, ist schlimmer als eine, die immer die richtige Frage stellt.

## So überprüfen Sie es

- Overlay geladen? `ldapsearch -Y EXTERNAL -H ldapi:/// -b cn=config "(olcOverlay=memberof)"`.
- Die Gruppen eines Benutzers auf die zuverlässige Art: Führen Sie den Filter oben mit seinem DN
  und seiner uid aus.
- Eine bestimmte Mitgliedschaft: `ldapsearch -b dc=example,dc=org "(&(objectClass=groupOfNames)(member=<userDN>))" dn`.

Wenn der Weg über das Overlay nichts zeigt, die umgekehrte Suche aber schon, greift einer der
drei oben genannten Haken – am häufigsten fehlender Backfill oder die falsche Objektklasse.

## Einmal richtig umgesetzt

[Nelsar.Axia](https://github.com/Nelsar/Axia) (das Projekt, zu dem dieser Blog gehört) verfolgt den
umgekehrten Ansatz: Es sucht in allen drei Formen nach den Gruppen, die das Konto nennen, führt das
mit `memberOf` zusammen, sofern das Verzeichnis es liefert, und maskiert den DN. So stimmen
Gruppenmitgliedschaften – und die daran hängenden Berechtigungen – gleichermaßen bei einem
Standard-OpenLDAP ohne Overlay, bei einem nur für `groupOfNames` konfigurierten OpenLDAP und
bei Active Directory.

---

Nelsar.Axia ist eine Open-Source-Weboberfläche (Apache-2.0) für Active Directory, Samba AD und
OpenLDAP. Sie können [sie mit einem einzigen Docker-Befehl](../installation.md) gegen ein
Demo-OpenLDAP ausprobieren und sehen, wie Gruppenmitgliedschaften ohne das Overlay aufgelöst werden.
