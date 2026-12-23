---
title: "LDAP-Authentifizierung richtig gemacht: die typischen Fallstricke"
parent: Blog
grand_parent: Deutsch
nav_order: 8
lang: de
description: >-
  Die Fallstricke bei der Benutzerauthentifizierung gegen Active Directory und LDAP –
  Search-then-Bind, die Umgehung durch leere Passwörter, TLS, Autorisierung über Gruppen,
  erneute Sitzungsprüfung und Brute-Force-Limits – sowie wann stattdessen OIDC genutzt werden
  sollte.
---

# LDAP-Authentifizierung richtig gemacht: die typischen Fallstricke

Benutzer gegen Active Directory oder LDAP zu authentifizieren wirkt wie ein gelöstes Problem –
mit Benutzername und Passwort per Bind anmelden, fertig. Tatsächlich ist es gelöst, doch es gibt
etwa ein halbes Dutzend Möglichkeiten, es subtil falsch umzusetzen, von denen zwei regelrechte
Authentifizierungs-Bypasses sind. Hier ist die Liste dieser Fallstricke – entstanden bei der
Entwicklung der Anmeldung für eine Verzeichniskonsole, bei der jeder Login sitzen muss.

## Fallstrick 1: den DN zusammenbauen, statt danach zu suchen

Die verlockende Abkürzung besteht darin, den Anmeldenamen direkt in einen DN umzuwandeln –
`uid=<login>,ou=people,dc=example,dc=org` – und damit einen Bind auszuführen. Das scheitert in dem
Moment, in dem Benutzer in mehr als einer OU liegen, und es koppelt Ihre Anwendung fest an die
Struktur des Verzeichnisses.

Das richtige Muster lautet **Search-then-Bind**:

1. Führen Sie einen Bind mit einem niedrig privilegierten **Dienstkonto** aus und **suchen** Sie
   den Benutzer anhand seines Anmeldenamens mit einem konfigurierten Filter wie
   `(&(objectClass=person)(uid={0}))` (oder `sAMAccountName` bei AD).
2. Übernehmen Sie den **DN** aus dem eindeutigen Ergebnis und führen Sie einen **erneuten Bind**
   als dieser DN mit dem Passwort des Benutzers aus.

Die Suche ordnet den von einem Menschen eingegebenen Anmeldenamen dem tatsächlichen Eintrag zu,
egal wo im Verzeichnis er liegt. Zwei Schutzmechanismen für den Filter: Er muss **genau einen**
Eintrag zurückgeben (null oder mehrere → ablehnen), und der eingesetzte Anmeldename muss
**maskiert** werden (RFC 4515), damit ein `*` oder `(` den Filter nicht in „auf jeden zutreffend“
verwandeln kann.

## Fallstrick 2: das leere Passwort, mit dem sich jeder anmelden kann

Hierbei handelt es sich um einen Authentifizierungs-Bypass, der leicht unbemerkt ausgeliefert wird.

In LDAP ist eine Bind-Anfrage mit einem DN, aber einem **leeren Passwort**, ein *unauthenticated
bind* (RFC 4513). Viele Server akzeptieren das – als **anonyme** Sitzung, die erfolgreich ist.
Wenn Ihr Code also schlicht „Bind als DN des Benutzers mit dem, was eingegeben wurde“ ausführt und
der Benutzer (oder ein Angreifer) ein **leeres Passwort** abschickt, kann der Bind **erfolgreich**
sein, und naiver Code interpretiert das als „authentifiziert“.

Die Lösung ist ein Einzeiler, den Sie niemals weglassen dürfen: **Lehnen Sie ein leeres Passwort ab,
bevor Sie überhaupt Bind aufrufen.** Verlassen Sie sich nicht darauf, dass das Verzeichnis es
ablehnt – manche tun es nicht.

## Fallstrick 3: das Passwort im Klartext übertragen

Das Passwort des Benutzers wird innerhalb der Bind-Anfrage übertragen. Über unverschlüsseltes LDAP
kann jeder auf dem Übertragungsweg es mitlesen. **Verlangen Sie LDAPS oder StartTLS** für den
gesamten Austausch – sowohl für die Suche mit dem Dienstkonto *als auch* für den Benutzer-Bind – und
prüfen Sie das Serverzertifikat. „Wir sind im internen Netzwerk“ ist keine Ausrede; genau dort
findet das Mitschneiden von Zugangsdaten statt.

## Fallstrick 4: authentifizieren ohne zu autorisieren

Authentifizierung sagt *wer* jemand ist. Sie sagt nicht, was diese Person tun darf. Ein häufiger
Fehler besteht darin, „der Bind war erfolgreich“ mit „diese Person darf hinein“ gleichzusetzen,
obwohl die eigentliche Frage lautet: „Ist diese Person in der Gruppe, die den Zugriff gewährt?“

Lösen Sie daher nach der Authentifizierung die **Gruppenzugehörigkeit** auf und prüfen Sie sie. Und
genau hier lauert eine Verzeichnis-Eigenheit: Bei OpenLDAP ist das Attribut `memberOf` des Benutzers
häufig leer, sodass eine Prüfung dagegen stillschweigend *niemanden* durchlässt – oder schlimmer
noch, bei umgekehrter Logik alle. Lösen Sie Gruppen stattdessen auf, indem Sie von der Gruppenseite
aus suchen; siehe [warum memberOf in OpenLDAP leer ist](openldap-memberof-empty.md). Stützen Sie
die Autorisierung auf eine tatsächlich aufgelöste Gruppenzugehörigkeit, nicht auf ein Attribut, das
möglicherweise gar nicht gepflegt wird.

## Fallstrick 5: die Sitzung überlebt das Verzeichnis

Sie authentifizieren einmal und stellen ein Token aus – ein Cookie, ein JWT –, das beispielsweise
60 Minuten gültig ist. Doch der Zustand im Verzeichnis ändert sich *während* dieser Stunde: Jemand
wird deaktiviert oder aus der Gruppe entfernt, die den Zugriff gewährt hat. Wenn allein das Token
über den Zugriff entscheidet, arbeitet ein entlassener Mitarbeiter weiter, bis es abläuft.

**Prüfen Sie daher in kurzen Abständen erneut gegen das Verzeichnis** (eine zwischengespeicherte
30-Sekunden-Prüfung ist ein guter Kompromiss): Ist das Konto noch aktiviert, noch in den richtigen
Gruppen? Beachten Sie, dass „deaktiviert“ in jedem Verzeichnis anders abgebildet wird – das Bit
`ACCOUNTDISABLE` in `userAccountControl` oder ein abgelaufenes `accountExpires` bei AD,
`pwdAccountLockedTime` bei OpenLDAPs ppolicy, `loginDisabled` bei eDirectory – prüfen Sie also das
richtige Merkmal für das Verzeichnis, mit dem Sie arbeiten.

## Fallstrick 6: Brute-Force und der Sperrungs-DoS

Die Anmeldung per Passwort lädt zum Ausprobieren ein, und die naheliegenden Schutzmaßnahmen haben
jeweils einen Haken:

- Ein Rate-Limit **pro IP** hilft kaum gegen Rateversuche, die über viele Adressen verteilt sind,
  und jeder Versuch, den Sie an das Verzeichnis weiterleiten, ist ein echter Bind, der das Konto
  näher an die eigene Kontosperre des Verzeichnisses bringt. Ergänzen Sie daher ein Limit **pro
  Konto** *unterhalb* der Sperrschwelle des Verzeichnisses (etwa 5 Fehlversuche in 15 Minuten) und
  lehnen Sie weitere Versuche ab, bevor sie das Verzeichnis erreichen. So kann Erraten über Ihre
  Anwendung das Konto nicht im Verzeichnis selbst sperren.
- Ein Limit pro Konto stellt jedoch selbst ein kleines **Denial-of-Service** dar: Ein Angreifer
  kann jemanden an der Anmeldung hindern, indem er dessen Versuche aufbraucht. Halten Sie es
  begrenzt (ein kurzes Zeitfenster, nur in Ihrer Anwendung, keine Verzeichnissperre, bestehende
  Sitzungen bleiben unberührt) und geben Sie bei einem falschen Passwort und einem nicht
  existierenden Benutzer **dieselbe Antwort** zurück, damit das Limit nicht zur Enumeration von
  Benutzern missbraucht werden kann.

## Wann Sie gar nicht erst mit Passwort authentifizieren sollten

Der sicherste Passwort-Flow ist der, den Sie gar nicht erst betreiben. Wenn möglich, delegieren Sie
die Anmeldung über **OpenID Connect** an einen Identity Provider – Entra ID, AD FS, Keycloak – und
überlassen Sie diesem Passwort, MFA und bedingten Zugriff. Ihre Anwendung erhält dann überhaupt
keine Passwörter von Operatoren mehr, während Sie die **Autorisierung** weiterhin aus
Verzeichnisgruppen beziehen. Ordnen Sie den Benutzer anhand eines stabilen Bezeichners zu, den das
Verzeichnis führt (`objectSid`, `objectGUID`, `LDAP_ID` von Keycloak), niemals anhand von
E-Mail-Adresse oder Name, da sich diese ändern oder neu vergeben werden können. Ein Verzeichnis,
das SSO nutzt, kann die Passwortanmeldung dann vollständig abschalten – ein zweiter Faktor, den das
Passwortformular umgeht, schützt nichts.

## Einmal richtig umgesetzt

[Nelsar.Axia](https://github.com/Nelsar/Axia) (das Projekt, zu dem dieser Blog gehört)
authentifiziert seine Operatoren genau so: Search-then-Bind über ein Dienstkonto, Ablehnung leerer
Passwörter vor dem Bind, Pflicht zu TLS, Autorisierung aus aufgelösten Verzeichnisgruppen statt
Vertrauen auf `memberOf`, eine 30-Sekunden-Nachprüfung, die eine Sitzung beendet, sobald das Konto
deaktiviert wird, sowie ein Anmeldelimit pro Konto unterhalb des Limits im Verzeichnis selbst. Die
Anmeldung per OpenID Connect steht auf der [Roadmap](https://github.com/Nelsar/Axia/blob/main/ROADMAP.md).
Wie Rollen aus Gruppen entstehen, beschreibt [die Zugriffskontrolle](../access-control.md).

---

Nelsar.Axia ist eine Open-Source-Weboberfläche (Apache-2.0) für Active Directory, Samba AD und
OpenLDAP. Sie können es [mit einem einzigen Docker-Befehl ausprobieren](../installation.md).
