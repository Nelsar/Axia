---
title: "adminCount und SDProp: Warum Ihr neu ernannter Admin nicht geschützt ist"
parent: Blog
grand_parent: Deutsch
nav_order: 7
lang: de
description: >-
  Was adminCount und SDProp wirklich tun, auf welche drei Weisen der Verlass auf adminCount Admins
  ungeschützt lässt (die einstündige Lücke, verwaiste Werte und Samba, das es nie setzt) und wie
  man geschützte Gruppen stattdessen per SID auflöst.
---

# adminCount und SDProp: Warum Ihr neu ernannter Admin nicht geschützt ist

Wenn Sie Active Directory verwalten, kennen Sie das Attribut `adminCount`: `1` bei Ihren
privilegierten Konten, bei allen anderen nicht vorhanden. Es ist verlockend, es als *das* Kennzeichen
für „Das ist ein Admin, Vorsicht“ zu behandeln – Skripte filtern danach, Tools nutzen es, um zu
entscheiden, wer geschützt ist. Diese Abkürzung hat drei Fehlerarten, und jede einzelne ist eine
echte Sicherheitslücke. Hier erfahren Sie, was `adminCount` tatsächlich bedeutet, wo es Sie
belügt und was Sie stattdessen verwenden sollten.

## Was adminCount setzt

`adminCount` ist nichts, was Sie selbst setzen. Es wird von **SDProp** (dem Security Descriptor
Propagator) gesetzt, einem Prozess auf dem Domänencontroller mit der PDC-Emulator-Rolle. SDProp
nimmt die ACL eines speziellen Containers, **AdminSDHolder**, und kopiert sie auf jedes Mitglied
der **geschützten Gruppen** – Domain Admins, Enterprise Admins, Schema Admins, Administrators,
Account Operators, Backup Operators, Server Operators, Print Operators und einige weitere. Bei
jedem dieser Konten führt es Folgendes aus:

- Es deaktiviert die Vererbung und überschreibt die ACL mit der von AdminSDHolder, und
- es setzt `adminCount = 1`.

Das verhindert, dass eine delegierte Berechtigung wie „Helpdesk darf in dieser OU Passwörter
zurücksetzen“ auf einen Domänen-Administrator greift: SDProp überschreibt die privilegierten Konten
immer wieder mit einer streng abgeschotteten ACL. Nützlich. Das Problem beginnt, wenn irgendetwas
`adminCount` als verlässliche Live-Antwort auf die Frage „Ist dieses Konto privilegiert?“ behandelt.

## Fehler 1: Die bis zu einstündige Lücke

SDProp läuft nicht durchgehend. Standardmäßig wird es **alle 60 Minuten** ausgeführt. Wenn Sie
also jemanden zu den Domain Admins hinzufügen, ist diese Person bis zu einer Stunde lang *nicht*
markiert. Während dieses Zeitfensters:

- fehlt ihr `adminCount`-Attribut, und
- ihre ACL enthält weiterhin alle geerbten und delegierten Berechtigungen, die sie zuvor hatte.

Jedes Tool, das die Frage „Ist das ein geschützter Admin?“ durch Auslesen von `adminCount`
entscheidet, behandelt einen brandneuen Domänen-Administrator in dieser Stunde wie einen normalen
Benutzer – und erlaubt jedem mit einer Passwort-Zurücksetzungs-Delegierung, dessen Passwort
zurückzusetzen. Das gefährlichste Konto in der Domäne ist am wenigsten geschützt – ausgerechnet
dann, wenn es gerade erst erstellt wurde.

## Fehler 2: adminCount bleibt kleben und lügt somit auch in die andere Richtung

SDProp setzt `adminCount = 1`. Es löscht den Wert **nicht** wieder. Entfernen Sie jemanden aus den
Domain Admins, bleibt `adminCount` auf `1` und die Vererbung für immer deaktiviert – ein
**verwaistes adminCount**.

Das Attribut liefert Ihnen also sowohl falsch-positive als auch falsch-negative Ergebnisse:

- Ein mit `adminCount=1` markiertes Konto ist möglicherweise längst kein Admin mehr, und
- die unterbrochene Vererbung verursacht Monate später im Stillen Support-Tickets à la „Warum erhält
  dieser Benutzer nicht die Berechtigungen, die alle anderen in der OU bekommen?“.

`adminCount=1` als „aktuell privilegiert“ zu behandeln, ist in beide Richtungen falsch: Es übersieht
neue Admins und zählt alte weiterhin mit.

## Fehler 3: Samba AD setzt es überhaupt nicht

Wenn Sie **Samba AD** einsetzen, wird es noch schlimmer. Samba führt kein SDProp aus und setzt
`adminCount` niemals bei einem Administrator, der nach der Bereitstellung der Domäne erstellt
wurde ([Samba-Bug 13954](https://bugzilla.samba.org/show_bug.cgi?id=13954)). Unter Samba schützt ein
Tool, das den Schutz an `adminCount` festmacht, also *fast niemanden*: Ihre Admins werden schlicht
nie markiert. Die einstündige Lücke wird zu einem Dauerzustand.

## Der richtige Weg: Geschützte Gruppen per SID auflösen

Die verlässliche Frage lautet nicht „Hat dieses Konto `adminCount=1`?“, sondern „**Ist dieses Konto
genau jetzt Mitglied einer geschützten Gruppe?**“ – beantwortet anhand des Verzeichnisses selbst
und nicht anhand eines Attributs, das es möglicherweise gesetzt hat oder auch nicht.

- Identifizieren Sie die geschützten Gruppen über ihre **bekannte SID (Well-Known SID)**, nicht über
  den Namen (Namen sind lokalisiert und umbenennbar): Administrators `S-1-5-32-544` sowie die
  Domänengruppen über ihre RID – Domain Admins `…-512`, Enterprise Admins `…-519`, Schema Admins
  `…-518` und so weiter.
- Lösen Sie die Mitgliedschaft über die **gesamte vom Verzeichnis gemeldete Kette** auf: direkte
  Mitglieder, Gruppen, die in geschützten Gruppen verschachtelt sind, und Mitglieder über die
  **primäre Gruppe** (ein Benutzer, dessen primäre Gruppe Domain Admins ist, hat keinen
  `member`-Eintrag – dies wird über `primaryGroupID` abgebildet).

Diese Antwort ist aktuell, stimmt auch nach einer Entfernung und funktioniert unter Windows AD und
Samba AD identisch, weil sie das Verzeichnis fragt, was jetzt gerade gilt, statt einen Cache
auszulesen, den SDProp möglicherweise nicht geschrieben hat.

## Eigenes Verzeichnis prüfen

Finden Sie alles, was derzeit markiert ist, sowie die verwaisten Konten darunter:

```powershell
# Konten, die irgendwann von SDProp markiert wurden
Get-ADObject -LDAPFilter "(adminCount=1)" -Properties adminCount, memberOf

# Verwaist: adminCount=1, aber gar nicht mehr in einer geschützten Gruppe
# (diese prüfen – ihre Vererbung ist deaktiviert und muss möglicherweise korrigiert werden)
```

Mit reinem LDAP:

```text
# Markierte Konten
(adminCount=1)

# Mitglieder von Domain Admins per SID, aufgelöst durch Verschachtelung (AD-Extensible-Match)
(memberOf:1.2.840.113556.1.4.1941:=<DN of the protected group>)
```

Die Matching-Regel `1.2.840.113556.1.4.1941` (LDAP_MATCHING_RULE_IN_CHAIN) ist der Weg von AD,
die verschachtelte Mitgliedschaftskette in einer einzigen Abfrage zu durchlaufen – genau die
Live-Antwort, der sich `adminCount` nur annähert.

## Einmal richtig umgesetzt

[Nelsar.Axia](https://github.com/Nelsar/Axia) (das Projekt, zu dem dieser Blog gehört) vertraut
`adminCount` nicht. Es findet die geschützten Gruppen anhand ihrer bekannten SID und löst deren
Mitglieder – verschachtelt sowie über die primäre Gruppe – direkt durch Abfrage des Verzeichnisses
auf. Dadurch ist ein frisch ernannter Admin sofort geschützt, ein entfernter wird nicht zum
Fehlalarm, und dieselbe Logik greift auch unter Samba AD, wo `adminCount` nie gesetzt wird. Genau
das ermöglicht die Garantie, dass eine Helpdesk-Rolle kein Administrator-Passwort zurücksetzen kann;
siehe [wie Axia Administratoren schützt](../access-control.md) und
[die Samba-Besonderheiten](../directories.md#samba-ad).

---

Nelsar.Axia ist eine Open-Source-Weboberfläche (Apache-2.0) für Active Directory, Samba AD und
OpenLDAP. Sie können [sie mit einem einzigen Docker-Befehl ausprobieren](../installation.md) und
die Admin-Schutzregel selbst testen.
