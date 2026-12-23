---
title: "Eine Weboberfläche für OpenLDAP: Die Optionen im Vergleich"
parent: Blog
grand_parent: Deutsch
nav_order: 2
lang: de
description: >-
  Die Weboberflächen für OpenLDAP im Vergleich – phpLDAPadmin, LDAP Account Manager und
  Dienstkonto-Tools – gruppiert danach, wer sich anmeldet und wer Berechtigungen durchsetzt.
---

# Eine Weboberfläche für OpenLDAP: Die Optionen im Vergleich

OpenLDAP wird mit `ldapsearch`, `ldapmodify` und einer Konfigurationsdatei ausgeliefert. Das reicht aus, um ein
Verzeichnis zu betreiben, ist aber viel zu mächtig für die Person, die dienstags mal eben ein Passwort zurücksetzt. Deshalb greifen die meisten Teams zu
einer Weboberfläche. Es gibt mehrere davon, und sie sind keine bloßen Variationen derselben Idee – sie unterscheiden sich in dem einen
Punkt, auf den es am meisten ankommt: **als wer sich das Tool anmeldet und wer somit die Berechtigungen durchsetzt.**

Diese eine Entscheidung bestimmt, wie sicher das Tool ist und wie viel es leisten kann. Dieser Leitfaden stellt die konkreten
Optionen für die Verwaltung von OpenLDAP über den Browser vor, gruppiert nach genau dieser Unterscheidung.

## Zunächst: Was „Weboberfläche für OpenLDAP“ bedeuten kann

Unter demselben Begriff verbergen sich drei verschiedene Aufgaben:

1. **Ein Baum-Editor** – rohe LDAP-Einträge und Attribute direkt und protokollnahe durchsuchen und bearbeiten.
2. **Ein Kontenmanager** – Benutzer, Gruppen und der alltägliche Lebenszyklus, wobei LDAP hinter
   Formularen verborgen bleibt.
3. **Ein Self-Service-Portal** – ermöglicht es Benutzern, ihr eigenes Passwort zurückzusetzen oder ihre eigenen Daten zu aktualisieren.

Wählen Sie die Tools nach der Aufgabe aus, nicht nach dem Logo. Und eine beliebte Option ist gar keine Webanwendung: **Apache
Directory Studio** ist eine hervorragende Eclipse-Desktop-Anwendung und kein Browser-Tool – gut zu wissen,
damit Sie nicht nach einer Web-Version suchen, die es nicht gibt.

## Tools, die sich als der jeweilige Benutzer anmelden

Bei diesen Tools authentifiziert sich jede Person mit ihrem *eigenen* DN am Verzeichnis, und die eigenen
Zugriffsregeln von OpenLDAP (`olcAccess`) entscheiden, was sie sehen und ändern darf. Das Tool besitzt keine dauerhaften
Privilegien. Dies ist das sicherste Modell: Es gibt kein Konto dazwischen, das bei einer Kompromittierung die Kontrolle über
das gesamte Verzeichnis preisgibt.

- **phpLDAPadmin** – der klassische Editor für den rohen Verzeichnisbaum. Er zeigt das Verzeichnis so, wie es ist, Attribut für
  Attribut, und ist unschlagbar, wenn es darum geht, das Schema zu untersuchen oder einen einzelnen ungewöhnlichen Eintrag zu korrigieren. Allerdings ist er in die
  Jahre gekommen, und bei der freien Bearbeitung schleichen sich leicht Fehler ein. Ein Werkzeug für Power-User, nichts für
  den Helpdesk.
- **LDAP Account Manager (LAM)** – auf Konten ausgerichtet: Benutzer, Gruppen, Hosts, mit schemabewussten Formularen
  statt roher Attribute. Die kostenlose Edition deckt die tägliche Verwaltung ab; eine kostenpflichtige Pro-Edition ergänzt
  Self-Service und weitere Funktionen. Wenn Sie reines OpenLDAP betreiben und mit dem Schreiben von `olcAccess`-Regeln vertraut sind, bietet Ihnen LAM
  eine übersichtliche Weboberfläche **ohne privilegierten Vermittler** – was grundsätzlich sicherer ist als alles im
  nächsten Abschnitt.
- **LDAP User Manager / FusionDirectory** – ein schlankes Self-Service- und Konten-Tool bzw. eine
  umfangreichere pluginbasierte Identity-Suite. Beide sind einen Blick wert, wenn Sie Self-Service oder eine vollständige
  IAM-Plattform suchen.

Der Preis dieses Modells ist die Kehrseite seiner Sicherheit: Ihre Berechtigungen liegen in `olcAccess`-Regeln
im Verzeichnisbaum. Diese sind mächtig, aber schwer zu lesen; ein Fehler in ihrer Reihenfolge gewährt unbemerkt
mehr Rechte als beabsichtigt, und die Frage „Was darf diese Person?“ muss aus mehreren Regeln rekonstruiert werden.

## Tools, die sich über ein Dienstkonto anmelden

Hier verbindet sich das Tool einmalig mit einem einzigen Dienstkonto, das weitreichende Rechte besitzt, mit dem Verzeichnis und
entscheidet *selbst*, wer was tun darf. Benutzer melden sich am Tool an, nicht direkt am Verzeichnis.

- **[Nelsar.Axia](https://github.com/Nelsar/Axia)** (das Projekt, zu dem dieser Blog gehört) fällt in diese
  Kategorie, ebenso wie kommerzielle Produkte wie Adaxes und ManageEngine ADManager Plus. Verzeichnisgruppen
  werden Rollen zugeordnet, Rollen einer Menge von Berechtigungen, und Berechtigungen werden bei jeder Anfrage geprüft.

Warum sollte man dieses Modell überhaupt wählen, wenn es standardmäßig weniger sicher ist?

- **Es arbeitet verzeichnisübergreifend.** Eine Instanz kann OpenLDAP *und* Active Directory (sowie Samba AD)
  mit denselben Rollen und derselben Oberfläche verwalten. Ein Tool mit Benutzer-Bind ist an die Authentifizierung eines einzelnen Verzeichnisses gebunden.
- **Berechtigungen orientieren sich an Personen, nicht am Baum.** „Mitglieder dieser Gruppe erhalten diese Rolle“ ist leichter
  nachzuvollziehen als ACLs, die über verschiedene OUs verteilt sind.
- **Es kann Dinge, die ein schlanker Client nicht beherrscht:** Massen-Provisioning, ein Login-Generator und ein Audit-Log,
  das auch *abgelehnte* Versuche protokolliert, nicht nur Änderungen.
- **Eine API.** Onboarding- und Offboarding-Skripte rufen einen dokumentierten REST-Endpunkt auf, statt
  LDAP direkt zu skripten.

Und der Haken, offen ausgesprochen: Sobald ein privilegiertes Dienstkonto zwischen den Menschen und dem
Verzeichnis steht, **schützt das Verzeichnis Sie nicht mehr vor Rechteausweitung (Privilege Escalation), und das Tool muss
diesen Schutz selbst nachbilden.** Die wichtigste Regel – wer Passwörter zurücksetzen darf, darf nicht
das Passwort eines Administrators zurücksetzen können – liegt nun in der Verantwortung der Anwendung, nicht mehr bei OpenLDAP. Es lohnt sich, dies zu testen,
bevor Sie einem solchen Tool vertrauen; siehe [Passwort-Resets
sicher delegieren](helpdesk-reset-ad-password-without-rsat.md).

## Im direkten Vergleich

| | Anmelden als | Am besten geeignet für | Auch AD | Audit-Log | REST-API |
| --- | --- | --- | --- | --- | --- |
| phpLDAPadmin | der Benutzer | Bearbeitung im rohen Baum, Schema-Arbeit | über LDAP | nein | nein |
| LDAP Account Manager | der Benutzer | OpenLDAP-Kontenverwaltung | eingeschränkt | nein | nein |
| FusionDirectory | ein Manager-DN | vollständiges IAM, viele Plugins | teilweise | teilweise | nein |
| Apache Directory Studio | der Benutzer (Desktop-App) | Entwickler, tiefe Analyse | ja | nein | nein |
| Nelsar.Axia | ein Dienstkonto | AD + OpenLDAP, rollenbasierte Delegation | ja | ja (auch Ablehnungen) | ja |

## Die richtige Wahl treffen

- **Sie betreiben reines OpenLDAP und schreiben `olcAccess`-Regeln sicher selbst.** Nutzen Sie **LAM**. Das Verzeichnis bleibt
  die einzige Durchsetzungsinstanz, und es gibt keinen privilegierten Vermittler, der geschützt werden müsste.
- **Sie müssen rohe Einträge und das Schema untersuchen.** **phpLDAPadmin** oder **Apache Directory Studio**
  auf dem Desktop.
- **Sie betreiben sowohl AD als auch OpenLDAP, möchten lieber über Gruppen statt über ACLs delegieren und wünschen sich ein Audit-Log
  für Ablehnungen sowie eine API.** Ein Dienstkonto-Tool wie **Nelsar.Axia** macht sich bezahlt – vorausgesetzt,
  Sie überprüfen den Admin-Schutz vor dem Produktiveinsatz.

Es gibt keine allgemeingültige beste Antwort, und das ist das ehrliche Fazit: Das richtige Tool ergibt sich daraus, ob
das Verzeichnis oder die Anwendung Ihre Berechtigungen durchsetzen soll.

---

Nelsar.Axia ist eine Open-Source-Weboberfläche (Apache-2.0) für Active Directory und OpenLDAP. Sie können
sie [mit einem einzigen Docker-Befehl gegen ein Demo-OpenLDAP ausprobieren](../installation.md) oder nachlesen, wie sie
[Rollen aus Verzeichnisgruppen zuordnet und Administratoren schützt](../access-control.md).
