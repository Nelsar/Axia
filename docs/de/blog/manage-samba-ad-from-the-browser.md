---
title: Samba AD über den Browser verwalten
parent: Blog
grand_parent: Deutsch
nav_order: 3
lang: de
description: >-
  Eine Samba-AD-Domäne über eine Weboberfläche verwalten – samba-tool, RSAT und LDAP-Tools – und die
  drei Samba-Besonderheiten, mit denen jedes davon umgehen muss, einschließlich der Frage, warum neue
  Admins ohne SDProp ungeschützt bleiben.
---

# Samba AD über den Browser verwalten

Ein Samba-Active-Directory-Domänencontroller verhält sich gegenüber allem, was sich mit ihm verbindet,
wie Active Directory – dasselbe Schema, dasselbe Kerberos, dasselbe LDAP. Genau darin liegt der Sinn von
Samba AD, und genau deshalb ist die Verwaltung über den Browser im Stillen umständlich: Tools, die von
*Windows* AD ausgehen, funktionieren größtenteils; Tools, die von *OpenLDAP* ausgehen, größtenteils
nicht – und ein paar Samba-spezifische Details bringen jeden zum Stolpern.

Dieser Leitfaden geht die realen Möglichkeiten durch, eine Samba-AD-Domäne – Benutzer, Gruppen,
Passwort-Resets – über eine Weboberfläche zu verwalten, sowie die drei Stolpersteine, die unabhängig
von Ihrer Wahl zuschlagen.

## Die integrierten Optionen sind keine Weboberflächen

Sambas eigene Verwaltungswerkzeuge basieren auf der Kommandozeile und Windows:

- **`samba-tool`** läuft direkt auf dem Domänencontroller. Es ist vollständig und skriptfähig –
  `samba-tool user create`, `samba-tool group addmembers`, `samba-tool user setpassword` – und genau das,
  was Sie dem Helpdesk nicht in die Hand geben möchten.
- **RSAT (Active Directory Users and Computers)** verbindet sich von einem in die Domäne eingebundenen
  Windows-Rechner aus mit einem Samba-DC, da Samba AD dieselben Protokolle spricht. Die Delegation wird
  mit `samba-tool dsacl set` oder über ADUC eingerichtet, genau wie unter Windows. Das funktioniert gut –
  aber es ist ein Windows-Desktop-Tool, sodass der Helpdesk einen in die Domäne eingebundenen
  Windows-Rechner benötigt, was oft genau das ist, was ein Samba-auf-Linux-Betrieb eigentlich vermeiden wollte.

Beides ist kein Browser. Für eine Weboberfläche greifen Sie zu einem LDAP-Tool oder einer
Verwaltungsanwendung, und genau dort beginnen die Samba-Besonderheiten eine Rolle zu spielen.

## LDAP-Webtools gegen Samba AD

Webtools wie phpLDAPadmin oder LDAP Account Manager können sich über LDAP auf einen Samba-DC richten,
aber Samba AD ist **wie AD aufgebaut, nicht wie OpenLDAP**, sodass sich OpenLDAP-Standardannahmen nicht
übertragen lassen. Drei Dinge bereiten Probleme – und es sind genau dieselben drei, die jedes Tool,
einschließlich eines selbst entwickelten, richtig machen muss:

1. **Sie müssen sich über TLS verbinden.** Samba lehnt einen Simple Bind über unverschlüsseltes LDAP
   standardmäßig ab (`ldap server require strong auth = yes`). Das Tool muss also **LDAPS oder StartTLS**
   verwenden und dem Zertifikat von Samba vertrauen – das bei einer Neuinstallation selbstsigniert ist,
   beim ersten Start erzeugt wird und nur für den eigenen Namen des Servers gültig ist. Verbinden Sie
   sich über genau diesen Namen und vertrauen Sie seiner `ca.pem`, oder geben Sie Samba ein Zertifikat
   Ihrer eigenen CA.
2. **Ein Passwort ist kein normales Attribut.** Wie bei Windows AD setzen Sie ein Samba-AD-Passwort,
   indem Sie `unicodePwd` über eine verschlüsselte Verbindung schreiben – nicht durch Schreiben von
   `userPassword`. Ein Tool, das `userPassword` schreibt (die OpenLDAP-Gewohnheit), meldet scheinbar
   Erfolg und ändert nichts. Ein Zurücksetzen macht das alte Passwort zudem nicht sofort ungültig:
   Samba akzeptiert das vorherige Passwort noch für `old password allowed period` Minuten, standardmäßig 60.
3. **Der Kontostatus liegt in `userAccountControl`**, dem AD-Bitfeld, und nicht in einem
   OpenLDAP-`ppolicy`-Attribut. Ein Konto zu deaktivieren oder zu aktivieren bedeutet, dort ein Bit umzuschalten.

phpLDAPadmin zeigt Ihnen bereitwillig den rohen Verzeichnisbaum samt aller Tücken; LAM bietet zwar
Samba-Unterstützung, fühlt sich aber mit OpenLDAP am wohlsten. Beides kann funktionieren – Sie
übernehmen dabei nur die AD-spezifische Buchführung selbst.

## Die Admin-Schutz-Falle, die es nur bei Samba gibt

Dieser Punkt verdient einen eigenen Abschnitt, denn er ist eine echte Sicherheitslücke und kaum etwas
warnt Sie davor.

Bei Windows AD versieht ein Hintergrundprozess namens **SDProp** Mitglieder der Domain Admins und der
übrigen geschützten Gruppen etwa einmal pro Stunde mit dem Stempel `adminCount=1`. Viele Tools nutzen
diesen Stempel als ihre Definition von „Das ist ein geschützter Admin, der Helpdesk darf ihn nicht
anfassen.“

**Samba führt SDProp nie aus.** Ein Administrator, der nach der Bereitstellung der Domäne erstellt
wurde, wird niemals markiert ([Samba-Bug 13954](https://bugzilla.samba.org/show_bug.cgi?id=13954)).
Jedes Tool, das seinen Schutz an `adminCount` knüpft, behandelt Ihre frisch beförderten Admins also
wie gewöhnliche Benutzer – und jeder, der Passwörter zurücksetzen darf, kann auch deren Passwort
zurücksetzen.

Die Lösung, die ein Tool für Sie übernehmen muss, besteht darin, `adminCount` nicht mehr zu vertrauen
und stattdessen die geschützten Gruppen **anhand ihrer Well-Known-SID** aufzulösen und die
Mitgliedschaftskette zu durchlaufen, die das Verzeichnis selbst meldet. Wenn Sie ein beliebiges
Webtool mit Samba AD testen, prüfen Sie genau das: Legen Sie einen neuen Admin an und versuchen Sie
dann, dessen Passwort über ein Konto auf Helpdesk-Ebene zurückzusetzen. Wenn das Tool es zulässt,
verlässt es sich auf einen Stempel, den Samba nie gesetzt hat.

## Wo ein verzeichnisübergreifendes Webtool seinen Platz hat

Wenn Sie eine Browser-Oberfläche ohne Windows-Rechner möchten, die die drei oben genannten
Stolpersteine für Sie abfängt und Samba AD *sowie* Windows AD *und* OpenLDAP mit einem einzigen
Rollensatz verwalten kann, ist das die Nische für eine Verwaltungsanwendung wie
[Nelsar.Axia](https://github.com/Nelsar/Axia) (das Projekt, zu dem dieser Blog gehört). Sie behandelt
einen Samba-DC als Active Directory, verbindet sich über LDAPS, schreibt `unicodePwd` und findet
geschützte Gruppen über die SID statt über `adminCount` – und ihre CI läuft bei jeder Änderung gegen
einen laufenden Samba-4.22-Domänencontroller, sodass diese Annahmen tatsächlich getestet sind.

Der Kompromiss ist der für diese Toolklasse übliche: Sie meldet sich mit einem Dienstkonto an und
setzt Berechtigungen selbst durch. Sie gewinnen also gruppenbasierte Rollen, ein Audit-Log und eine
API, aber die Aufgabe, Ihre Admins zu schützen, verlagert sich vom Verzeichnis in die Anwendung.
Lesen Sie für den größeren Zusammenhang auch, [wie Sie Passwort-Resets sicher
delegieren](helpdesk-reset-ad-password-without-rsat.md) und welche
[Weboberflächen-Optionen es für OpenLDAP gibt](openldap-web-interface-options.md).

## Im direkten Vergleich

| | Browser | Kein Windows-Rechner | Kümmert sich um unicodePwd / TLS | Schützt neue Admins ohne SDProp |
| --- | --- | --- | --- | --- |
| `samba-tool` | nein (CLI auf dem DC) | ja | entfällt | Sie schreiben ein Skript |
| RSAT / ADUC | nein (Windows-Desktop) | nein | ja | ja (unter Windows), entfällt bei Sambas eigenem |
| phpLDAPadmin / LAM | ja | ja | Sie erledigen es manuell | nein, es sei denn, Sie bauen die Prüfung selbst |
| Verzeichnisübergreifendes Tool | ja | ja | ja | nur, wenn es Gruppen per SID auflöst |

## Entscheidungshilfe

- **Skripting und Automatisierung auf dem DC:** `samba-tool`.
- **Sie betreiben bereits in die Domäne eingebundene Windows-Rechner und sind mit ADUC zufrieden:** RSAT
  funktioniert gegen Samba AD unverändert.
- **Sie möchten einen Browser, kein Windows – und insbesondere, wenn Sie auch Windows AD oder OpenLDAP
  betreiben:** ein verzeichnisübergreifendes Webtool – prüfen Sie aber das Schreiben von `unicodePwd` und
  den Admin-Schutz per SID, bevor Sie ihm Passwort-Resets anvertrauen.

---

Nelsar.Axia ist eine Open-Source-Weboberfläche (Apache-2.0) für Active Directory, Samba AD und
OpenLDAP. Sie können sie [mit einem einzigen Docker-Befehl ausprobieren](../installation.md) oder
nachlesen, [was sie in jedem Verzeichnis liest und schreibt](../directories.md), einschließlich der
Besonderheiten von Samba.
