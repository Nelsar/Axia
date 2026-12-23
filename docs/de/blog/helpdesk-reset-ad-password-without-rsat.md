---
title: "So ermöglichen Sie dem Helpdesk das Zurücksetzen von Passwörtern in Active Directory ohne RSAT"
parent: Blog
grand_parent: Deutsch
nav_order: 1
lang: de
description: >-
  Vier Wege, das Zurücksetzen von Passwörtern an den Helpdesk zu delegieren – OU-Delegierung, ein
  Jump-Host, PowerShell und ein Web-Tool – und die eine Sicherheitsregel, die jeder davon einhalten
  muss.
---

# So ermöglichen Sie dem Helpdesk das Zurücksetzen von Passwörtern in Active Directory ohne RSAT

Das Zurücksetzen von Passwörtern ist die mit Abstand häufigste Aufgabe des Helpdesks – und zugleich
diejenige, die man am wenigsten leichtfertig aus der Hand geben möchte. Wer ein Passwort zurücksetzen
kann, kann sich faktisch als dieses Konto anmelden. Die eigentliche Frage lautet also nicht „Wie
lasse ich den Helpdesk Passwörter zurücksetzen?“, sondern „Wie lasse ich ihn *normale* Passwörter
zurücksetzen, ohne dass er auch das eines Administrators zurücksetzen kann?“

Hier sind vier Möglichkeiten dafür – von der am stärksten integrierten bis zur am wenigsten
wartungsintensiven – und der jeweilige Kompromiss, den jede mit sich bringt.

## Option 1: Delegierung der Steuerung in Active Directory

Active Directory bringt diese Funktion von Haus aus mit. Klicken Sie mit der rechten Maustaste auf
eine Organisationseinheit (OU), starten Sie den **Objektzuweisungs-Assistenten (Delegation of
Control Wizard)**, wählen Sie eine Gruppe wie `Helpdesk` aus und erteilen Sie für diese OU das
Recht *Benutzerkennwörter zurücksetzen und Kennwortänderung bei der nächsten Anmeldung erzwingen*.

- **Vorteil:** Das Verzeichnis selbst setzt die Regel durch. Keine zusätzliche Software, kein Konto
  mit weitreichenden Rechten dazwischen. Die Delegierung ist auf die OU beschränkt, sodass der
  Helpdesk auf `ou=Staff` zugreifen darf, nicht aber auf `ou=Admins`.
- **Vorteil:** Administratoren sind automatisch geschützt. Der **AdminSDHolder / SDProp**-Mechanismus
  von AD entzieht privilegierten Konten (Domain Admins und den anderen geschützten Gruppen) etwa
  einmal pro Stunde delegierte Berechtigungen wieder, sodass eine Passwort-Zurücksetzungs-Delegierung
  für sie schlicht nicht greift.
- **Nachteil:** Es erfordert weiterhin **RSAT** (Active Directory Users and Computers) auf einem in
  die Domäne eingebundenen Windows-Rechner oder ein Tool, das dieselbe Delegierung spricht. Ein
  Helpdesk auf einem Mac, im Homeoffice oder auf einem Tablet ist außen vor.
- **Nachteil:** Die Regeln liegen auf dem OU-Baum – die Frage „Was darf diese Person zurücksetzen?“ zu
  beantworten bedeutet daher, die ACLs mehrerer OUs auszulesen.

Wenn Sie ausschließlich Active Directory nutzen und der Helpdesk bereits über RSAT auf einem
Domänenrechner verfügt, ist dies meist die richtige Antwort. Alles Weitere unten existiert für die
Fälle, in denen diese Annahme nicht zutrifft.

## Option 2: RSAT auf einem Jump-Host

Behalten Sie die Delegierung aus Option 1 bei, aber statt RSAT auf jedem Helpdesk-Rechner zu
installieren, richten Sie es auf einem einzigen **Jump-Host** ein – einem in die Domäne
eingebundenen Server, den der Helpdesk per RDP erreicht.

- **Vorteil:** Nur eine Maschine zum Patchen und Auditieren; die Delegierung wird weiterhin vom
  Verzeichnis durchgesetzt.
- **Nachteil:** Eine RDP-Sitzung auf einem in die Domäne eingebundenen Server hat eine größere
  Angriffsfläche als eine Webseite, und Sie müssen diesen Host lizenzieren und warten.

## Option 3: PowerShell hinter einem eingeschränkten Endpunkt

Kapseln Sie `Set-ADAccountPassword` in einem Skript und stellen Sie es über **eingeschränkte
PowerShell-Endpunkte** (JEA – Just Enough Administration) bereit, sodass der Helpdesk als
Dienstidentität *nur* diesen Befehl gegen *nur* die von Ihnen freigegebenen OUs ausführt.

- **Vorteil:** Sehr strikt; alles wird protokolliert; keiner Person werden weitreichende Rechte
  übertragen.
- **Nachteil:** Sie entwickeln und warten nun Software. Die JEA-Rollenkonfigurationen, der
  Selbstschutz („hiermit keinen Admin zurücksetzen lassen“), das Audit-Protokoll – all das müssen
  Sie selbst schreiben und testen. Das ist ein richtiges Projekt, keine Konfigurationsänderung.

## Option 4: Ein Web-Tool mit eigenem Berechtigungsmodell

Eine browserbasierte Konsole (ManageEngine ADManager Plus, Adaxes oder Open-Source-Tools wie
[Nelsar.Axia](https://github.com/Nelsar/Axia)) verbindet sich über ein einzelnes **Dienstkonto** mit
dem Verzeichnis und entscheidet selbst, wer was tun darf – Verzeichnisgruppen werden auf Rollen
abgebildet, Rollen auf Berechtigungen.

- **Vorteil:** Kein RSAT, kein in die Domäne eingebundener Rechner, funktioniert in jedem Browser.
  Ein zentraler Ort, um „Was darf diese Person tun?“ zu beantworten. Funktioniert in der Regel
  sowohl mit AD *als auch* mit OpenLDAP.
- **Vorteil:** Solche Tools können auch abdecken, was die Optionen 1–3 kaum leisten:
  Massen-Zurücksetzungen, einen Login-Generator und ein Audit-Protokoll, das auch abgelehnte
  Versuche festhält.
- **Nachteil – und zwar der entscheidende:** Das Verzeichnis schützt Ihre Admins nicht mehr, da
  jede Änderung über das Dienstkonto eingeht, das jeden ändern darf. **Dieser Schutz muss nun im Tool
  selbst nachgebaut werden.** AdminSDHolder hilft Ihnen hier nicht mehr.

## Die Regel, die jede Option einhalten muss

Wofür Sie sich auch entscheiden – eine Invariante muss immer gelten: **Jemand, der Passwörter
zurücksetzen darf, darf nicht das Passwort eines Administrators zurücksetzen** und sich als dieser
anmelden können.

- Die Optionen 1 und 2 bekommen das durch AdminSDHolder frei Haus.
- Die Optionen 3 und 4 müssen es selbst durchsetzen. Das Tool muss bei jedem Zurücksetzen prüfen, ob
  das Ziel nicht höher privilegiert ist als der Aufrufer – gemessen sowohl an den eigenen Rollen des
  Tools *als auch* an den geschützten Gruppen des Verzeichnisses.

Das lohnt sich direkt zu testen. Legen Sie in jedem Tool, das Sie evaluieren, ein Helpdesk-Konto an,
das Passwörter zurücksetzen darf, und versuchen Sie dann damit, das Passwort eines Domain Admins
zurückzusetzen. Wenn das Tool es zulässt, schützt es Sie nicht – und manche tun genau das,
insbesondere bei einem kürzlich beförderten Admin. Active Directory markiert geschützte Konten über
SDProp nur etwa einmal pro Stunde, und Samba AD markiert sie überhaupt nicht, sofern das Tool die
geschützten Gruppen nicht selbst auflöst.

## Welche Option ist die richtige?

| | RSAT erforderlich | Schützt Admins | Funktioniert in jedem Browser | Für AD + OpenLDAP |
| --- | --- | --- | --- | --- |
| OU-Delegierung | ja | ja (AdminSDHolder) | nein | nur AD |
| Jump-Host | ja (ein Host) | ja | über RDP | nur AD |
| PowerShell + JEA | nein | selbst implementiert | nein | nur AD |
| Web-Tool | nein | das Tool muss es tun | ja | in der Regel ja |

Wenn Sie ausschließlich auf AD setzen und RSAT bereits eingerichtet ist, nutzen Sie Delegierung. Wenn
der Helpdesk auf gemischten Geräten arbeitet, Sie OpenLDAP oder Samba AD betreiben oder
Massenoperationen sowie ein Audit-Protokoll abgelehnter Versuche benötigen, ist ein Web-Tool die
praktische Wahl – prüfen Sie nur die Admin-Schutzregel, bevor Sie ihm vertrauen.

---

Nelsar.Axia ist eine Open-Source-Weboberfläche (Apache-2.0) für Active Directory und OpenLDAP, und
genau daher stammt der oben beschriebene Test „Versuchen Sie, das Passwort eines Admins
zurückzusetzen“: Die Demo wird mit einem Konto ausgeliefert, das alles tun darf, *außer* einen
geschützten Admin anzurühren. Sie können [es mit einem einzigen Docker-Befehl gegen ein
Demo-Verzeichnis ausprobieren](../installation.md) oder nachlesen, wie es [Administratoren schützt
und Rollen aus Verzeichnisgruppen zuordnet](../access-control.md).
