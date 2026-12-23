---
title: Deutsch
nav_order: 23
has_children: true
permalink: /de/
lang: de
description: >-
  Self-hosted Webkonsole und REST-API für Active Directory und OpenLDAP: Benutzer, Gruppen,
  Organisationseinheiten und Computerkonten mit rollenbasierter Zugriffskontrolle, Audit-Log und
  Massenbereitstellung.
---

# Nelsar.Axia — Open-Source-Webkonsole und REST-API für Active Directory und LDAP

**Nelsar.Axia** ist eine selbst gehostete Weboberfläche und REST-API zur Verwaltung von **Active Directory**,
**Samba AD**, **OpenLDAP** und anderen LDAP-Verzeichnissen direkt im Browser: Benutzer, Gruppen, Organisationseinheiten (OUs)
und Computerkonten, über mehrere Verzeichnisse hinweg aus einer einzigen Instanz — mit rollenbasierter Zugriffskontrolle,
einem Audit-Log und Massenbereitstellung von Benutzern.

Basierend auf .NET 10 (ASP.NET Core) mit einer React/TypeScript-Konsole. Lizenziert unter Apache 2.0.

[In fünf Minuten ausprobieren](#in-fünf-minuten-ausprobieren){: .btn .btn-primary .mr-2 }
[Dokumentation lesen](README.md){: .btn .mr-2 }
[Blog](blog/index.md){: .btn .mr-2 }
[Quellcode auf GitHub](https://github.com/Nelsar/Axia){: .btn }

![Die Benutzeransicht: jedes Konto mit der Rolle, mit der es sich anmeldet](../screenshots/users.png)

## Für wen es gedacht ist

- **IT-Administratoren**, die routinemäßige Verzeichnisaufgaben — Konten anlegen, Attribute
  zurücksetzen, Personen zu Gruppen hinzufügen — über den Browser an den Helpdesk oder die Personalabteilung delegieren möchten,
  ohne ihnen RSAT, einen in die Domäne eingebundenen Windows-Rechner oder einen direkten LDAP-Client zu geben.
- **Teams mit OpenLDAP oder einer Mischung aus AD und LDAP**, die sich eine gemeinsame Konsole und eine einheitliche API für alle
  ihre Verzeichnisse wünschen.
- **Entwickler, die den Identitätslebenszyklus automatisieren** — Onboarding, Offboarding, Massenerstellung von Konten —
  und lieber eine dokumentierte REST-API (OpenAPI/Swagger) aufrufen, als LDAP von Hand zu skripten.

## Funktionsumfang

- **Benutzer** — suchen, lesen, anlegen, aktualisieren, löschen; unverarbeitete Verzeichnisattribute bei Bedarf;
  Massenoperationen; ein Mustergenerator für Massen-Kontonamen mit Transliteration und LDAP-Konfliktvorschau.
  Siehe [Funktionen](features.md).
- **Gruppen, Organisationseinheiten, Computerkonten** — vollständiges CRUD im Verzeichnisbaum.
- **Mehrere Verzeichnisse gleichzeitig** — Active Directory und OpenLDAP nebeneinander, über LDAPS oder
  StartTLS, mit Failover-Hosts. Siehe [Verzeichnisse](directories.md).
- **Rollenzuordnungen** — Verzeichnisgruppen werden global oder pro Verzeichnis Anwendungsrollen zugeordnet, und
  niemand darf auf ein Konto einwirken, das mehr Rechte hat als er selbst. Siehe
  [Zugriffskontrolle](access-control.md).
- **Audit-Log** — jede Anmeldung und jeder Versuch, ein Verzeichnis oder die Anwendungseinstellungen
  zu ändern, ob erlaubt oder abgelehnt, mitsamt dem Ausführenden.
- **REST-API** — alles, was die Konsole kann, dokumentiert und versioniert. Siehe [REST-API](api.md).
- **Neun Oberflächensprachen**, darunter Arabisch und Hebräisch mit gespiegeltem Layout.

| | |
| --- | --- |
| ![Mustergenerator: kyrillische Namen werden in Logins transliteriert und gegen das Verzeichnis geprüft](../screenshots/generator.png) | ![Audit-Log: durchgeführte Änderungen und abgelehnte Versuche mit dem jeweiligen Ausführenden](../screenshots/audit.png) |
| **Mustergenerator** — Namen werden in Logins transliteriert und einzeln gegen das Verzeichnis geprüft. | **Audit-Log** — Änderungen und abgelehnte Versuche mitsamt dem Ausführenden. |
| ![Rollenzuordnungen: Verzeichnisgruppen, die Rollen der Konsole zugeordnet sind](../screenshots/role-mappings.png) | ![Gruppen unterhalb des Basis-DN mit ihren Mitgliedern](../screenshots/groups.png) |
| **Rollenzuordnungen** — welche Verzeichnisgruppe welche Rolle gewährt. | **Gruppen** — die Gruppen des Verzeichnisses und ihre Mitglieder. |

## Im Vergleich

| | Nelsar.Axia | ADUC / RSAT | phpLDAPadmin | Apache Directory Studio |
| --- | --- | --- | --- | --- |
| Läuft im Browser | ja | nein — Windows-Desktop | ja | nein — Desktop-Anwendung |
| REST-API für Automatisierung | ja | nein (PowerShell) | nein | nein |
| Active Directory und OpenLDAP | beides | nur AD | beides | beides |
| Mehrere Verzeichnisse in einer Instanz | ja | eine Domäne gleichzeitig | ja | ja |
| Berechtigungen aus Verzeichnisgruppen abgeleitet | ja | AD-Delegierung | nein — Rechte des Bind-Kontos | nein |
| Audit-Log für Änderungen | ja | Windows-Ereignisprotokoll | nein | nein |
| Massenerstellung mit Namensmustern | ja | nein — csvde oder PowerShell | LDIF-Import | LDIF-Import |
| LDAPS / StartTLS zum Verzeichnis | ja — LDAPS standardmäßig | ja | ja | ja |

## In fünf Minuten ausprobieren

Die API, die Konsole und ein OpenLDAP mit Demokonten, in Docker. Benötigt wird nur Docker mit
Compose v2 und sonst nichts.

```bash
git clone https://github.com/Nelsar/Axia.git
cd Axia
docker compose up
```

Dabei werden die veröffentlichten Images für amd64 und arm64 heruntergeladen. Sobald die API `Now listening on` protokolliert, öffnen Sie <http://localhost:8080> und melden sich als `admin.demo`
mit dem Passwort `Axia-Demo-1` an. Die übrigen Demokonten sowie die beiden Möglichkeiten, es gegen Ihr
eigenes Verzeichnis zu betreiben, finden Sie unter [Installation](installation.md). Auf einem Windows-Server ohne Docker richtet das
jedem Release beigefügte [Windows-Installationsprogramm](installation-windows.md) die API und ihre Konsole
als Dienst ein. Bevor Sie es für echte Benutzer freigeben, lesen Sie
[Produktivbereitstellung](production.md) und die
[bekannten Einschränkungen](https://github.com/Nelsar/Axia/blob/main/SECURITY.md#known-limitations).
