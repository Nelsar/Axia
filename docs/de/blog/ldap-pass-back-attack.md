---
title: Der LDAP-Pass-Back-Angriff und wie Sie eine Webkonsole schützen
parent: Blog
grand_parent: Deutsch
nav_order: 6
lang: de
description: >-
  Der LDAP-Pass-Back-Angriff erklärt – wie ein Drucker oder eine Webkonsole dazu gebracht werden
  kann, das gespeicherte Bind-Passwort preiszugeben – und die Regel, die ihn stoppt: Das Passwort
  muss erneut eingegeben werden, wenn sich der Endpunkt oder die Verschlüsselung ändert.
---

# Der LDAP-Pass-Back-Angriff und wie Sie eine Webkonsole schützen

Alles, was in Ihrem Namen eine Verbindung zu einem Verzeichnis herstellt – ein Multifunktionsdrucker,
ein NAS, eine Webkonsole –, speichert ein Bind-Konto: einen Benutzernamen und ein Passwort für die
Kommunikation über LDAP. Der **LDAP-Pass-Back-Angriff** richtet diese gespeicherten Zugangsdaten
gegen Sie selbst. Sie stehlen das Passwort nicht, sondern bringen das Gerät dazu, es *Ihnen*
auszuhändigen.

Am bekanntesten ist er bei Bürodruckern, wo er fast schon trivial ist. Er gilt jedoch unverändert
für jede Webanwendung, die eine Verzeichnisverbindung speichert – einschließlich solcher, die Sie
selbst entwickeln. So funktioniert er, und das ist die eine Regel, die ihn stoppt.

## Der Klassiker: ein Drucker mit LDAP-Adressbuch

Ein Netzwerkdrucker mit „Scan-to-E-Mail“-Funktion verfügt in der Regel über ein LDAP-Adressbuch.
Auf der Admin-Oberfläche konfigurieren Sie einen LDAP-Server, einen Bind-DN und ein Bind-Passwort,
damit er Adressen nachschlagen kann. Das Passwortfeld zeigt Ihnen den gespeicherten Wert natürlich
nie an.

Der Angriff: Öffnen Sie diese Admin-Seite (Drucker sind oft nicht authentifiziert oder verwenden ein
Standardpasswort), ändern Sie die **LDAP-Serveradresse** auf einen Rechner, den Sie kontrollieren,
und lassen Sie alles andere unverändert. Lösen Sie dann eine Adressbuchabfrage aus. Der Drucker
verbindet sich mit *Ihrem* Rechner und führt einen **Simple Bind** durch – er sendet den
gespeicherten Bind-DN und das Passwort im Klartext an den gerade angegebenen Host. Sie starten
einen temporären LDAP-Listener und lesen die Zugangsdaten direkt aus dem Netzwerkverkehr mit.

Das Passwort, auf das Sie nie Zugriff hatten, ist geradewegs zu Ihnen spaziert, weil sich das Gerät
mit jedem Host verbindet, der ihm genannt wird – mit allem, was es gespeichert hat.

## Derselbe Angriff auf eine Webkonsole

Eine Webkonsole zur Verwaltung von AD oder OpenLDAP speichert genau dasselbe: Verzeichnis-Host,
Port, Verschlüsselungsmodus, den DN eines Dienstkontos und dessen Passwort. Das Passwort ist im
Ruhezustand (at rest) verschlüsselt und wird von der Benutzeroberfläche nie zurückgegeben. Das fühlt
sich sicher an.

Ist es aber nicht, wenn die Konsole es zulässt, **den Host zu ändern und dabei das gespeicherte
Passwort beizubehalten.** Richten Sie die Verbindung auf einen vom Angreifer kontrollierten Server,
lassen Sie das Passwort unangetastet und lösen Sie eine beliebige Operation aus, die eine Verbindung
herstellt: Der Server führt einen Simple Bind an die neue Adresse durch – und sendet das Passwort
des Dienstkontos genau so wie zuvor der Drucker.

„Aber nur ein Administrator kann Verbindungen bearbeiten.“ Stimmt, und trotzdem ist es aus zwei
Gründen relevant:

- **Eine gestohlene Sitzung darf nicht zu dauerhaftem Zugriff werden.** Das Token eines
  Administrators ist vielleicht eine Stunde gültig; das Passwort des Dienstkontos gilt oft
  jahrelang und hat meist *mehr* Rechte als der Administrator. Ein einstündiges Token in die
  langlebigen Zugangsdaten des Verzeichnisses umzuwandeln, ist eine massive Ausweitung der
  Berechtigungen.
- **Prinzip der minimalen Rechte (Least Privilege).** Nicht jeder Administrator der Anwendung
  sollte in der Lage sein, das Bind-Konto zu exfiltrieren, das Zugriff auf das gesamte Verzeichnis
  hat.

## Die beiden Varianten, die geschlossen werden müssen

Es gibt zwei Möglichkeiten, das Passwort zum Abfließen zu bringen, und eine Schutzmaßnahme muss beide
abdecken:

1. **Ein neuer Endpunkt.** Die Verbindung soll einen Host (oder Port, primär oder Failover)
   erreichen, den sie zuvor noch nie kontaktiert hat. Das ist der Drucker-Angriff.
2. **Deaktivieren der Verschlüsselung.** Der Host bleibt derselbe, aber TLS wird abgeschaltet. Beim
   nächsten Bind wird das Passwort im Klartext über das Netzwerk gesendet und ist für jeden lesbar,
   der den Datenverkehr mitschneiden kann. Gleiches Ergebnis, anderes Einfallstor.

## Die Regel, die den Angriff stoppt

Klipp und klar formuliert: **Wenn eine Verbindung ein Ziel erreichen soll, das sie noch nie
kontaktiert hat, oder nicht mehr verschlüsselt sein soll, muss das Bind-Passwort erneut eingegeben
werden – und das kann nur jemand, der es bereits kennt.**

Anders gesagt: Das gespeicherte Passwort darf nur dann beibehalten werden, wenn Ziel und
Schutzstufe unverändert bleiben. Sobald sich eines von beiden ändert, darf das gespeicherte Geheimnis
nicht wiederverwendet werden; wer die Änderung vornimmt, muss das Passwort angeben – und genau das
hat ein Angreifer, der den Host umbiegt, nicht. Im Code sind das zwei Prüfungen vor dem Speichern
einer Verbindung:

```text
keepsStoredPassword = (no new password supplied) AND (a password is stored)

if keepsStoredPassword AND wouldReachNewEndpoint(host, port, failoverHosts):
    reject — "enter the bind password to point this at a new server"

if keepsStoredPassword AND wouldDropEncryption(security):
    reject — "enter the bind password to send it over an unencrypted connection"
```

Das Entfernen eines Failover-Hosts oder das Umsortieren der Hosts erfordert kein Passwort – es wird
nichts Neues kontaktiert. Das Hinzufügen eines beliebigen Hosts oder Ports, der zuvor nicht vorhanden
war, hingegen schon.

## Auch die Drucker absichern

Die Konsolen-Regel gilt für Software, die Sie selbst entwickeln oder auswählen. Für die Geräte, die
bereits in Ihrem Netzwerk stehen:

- Geben Sie jedem Gerät ein **dediziertes Bind-Konto mit minimalen Rechten** – schreibgeschützt,
  auf das Nötigste beschränkt und niemals als Domänen-Administrator. Falls es abfließt, bleibt der
  Schaden gering.
- Erzwingen Sie **LDAPS oder StartTLS** und deaktivieren Sie Simple Bind über unverschlüsseltes
  LDAP, damit eine Abfrage nicht auf Klartext herabgestuft werden kann.
- **Sichern Sie die Admin-Oberfläche des Geräts ab:** Ändern Sie Standardpasswörter, legen Sie die
  Verwaltung in ein für Benutzer nicht erreichbares Netzwerksegment und exponieren Sie sie nicht.
- Bevorzugen Sie Verzeichnisse, die **Channel Binding und Signing** unterstützen, sodass ein Bind
  nicht so leicht weitergeleitet (Relaying) werden kann.

Der rote Faden: Ein gespeichertes Bind-Passwort ist immer nur so sicher, wie Sie verhindern können,
dass die Anwendung oder das Gerät sich damit an einem neuen Ziel anmeldet.

## Einmal richtig umgesetzt

[Nelsar.Axia](https://github.com/Nelsar/Axia) (das Projekt, zu dem dieser Blog gehört) erzwingt genau
die oben beschriebene Regel: Eine Verzeichnisverbindung, die einen neuen Host oder Port erreichen
oder ihre Verschlüsselung aufgeben würde, kann ihr gespeichertes Bind-Passwort nicht behalten – Sie
müssen es erneut eingeben, was nur jemand tun kann, der es kennt. Das Passwort wird mit AES-GCM
gespeichert, nie von der API zurückgegeben, und die Änderung wird im Audit-Protokoll erfasst. Siehe
[wie Axia Verbindungen zu Verzeichnissen herstellt](../directories.md) und
[seine Zugriffskontrolle](../access-control.md).

---

Nelsar.Axia ist eine Open-Source-Weboberfläche (Apache-2.0) für Active Directory, Samba AD und
OpenLDAP. Sie können [sie mit einem einzigen Docker-Befehl ausprobieren](../installation.md).
