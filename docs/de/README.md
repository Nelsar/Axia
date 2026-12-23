---
title: Dokumentation
parent: Deutsch
nav_order: 1
permalink: /de/documentation/
lang: de
description: >-
  Wo Sie beginnen sollten und was die einzelnen Seiten der Nelsar.Axia-Dokumentation abdecken.
---

# Nelsar.Axia-Dokumentation

Nelsar.Axia ist eine selbst gehostete Webkonsole und REST-API zur Verwaltung von Active Directory,
OpenLDAP und anderen LDAP-Verzeichnissen: Benutzer, Gruppen, Organisationseinheiten und
Computerkonten, mit aus Verzeichnisgruppen abgebildeten Rollen, einem Audit-Log und
Massenbereitstellung.

Die [README](https://github.com/Nelsar/Axia#readme) ist die Kurzfassung. Dieser Ordner enthält die
ausführliche Version: jede Funktion, jede Einstellung und die Details, die erst dann wichtig werden,
wenn Sie Nelsar.Axia gegen ein echtes Verzeichnis betreiben.

## Hier beginnen

| Wenn Sie… | Lesen Sie |
| --- | --- |
| es in fünf Minuten in Aktion sehen möchten | [Installation → Schnellstart](installation.md#weg-1-docker-schnellstart) |
| es aus dem Quellcode gegen Ihr eigenes Verzeichnis ausführen möchten | [Installation → Aus dem Quellcode](installation.md#weg-2-aus-dem-quellcode-gegen-ihr-verzeichnis) |
| gegen ein realistisches Verzeichnis auf Ihrem Rechner entwickeln möchten | [Lokales Testverzeichnis](local-directory.md) |
| es unter Windows als Dienst installieren möchten | [Windows-Installationsprogramm](installation-windows.md) |
| es für echte Benutzer bereitstellen möchten | [Produktivbereitstellung](production.md) |

## Referenz

| Seite | Inhalt |
| --- | --- |
| [Übersicht](overview.md) | Woraus die Anwendung besteht und welche Konzepte die übrige Dokumentation verwendet: Verzeichnisse, Sitzungen, Rollen, Berechtigungen, Eintrags-IDs. |
| [Installation](installation.md) | Voraussetzungen und Abhängigkeiten sowie die drei Wege zu einer laufenden Instanz. |
| [Windows-Installationsprogramm](installation-windows.md) | Das MSI-Paket: ein Windows-Dienst ohne Docker, unbeaufsichtigte Installationen, Upgrades, Bereitstellung über Softwarekataloge. |
| [Lokales Testverzeichnis](local-directory.md) | Das Entwicklungs-OpenLDAP in `deploy/dev`: eine Domäne mit AD-Struktur, rund 1.500 Konten, 2.000 Computern und 110 Gruppen. |
| [Produktivbereitstellung](production.md) | Container-Image, Secrets, Reverse-Proxy und TLS, das Bind-Konto, Persistenz, Upgrades, eine Checkliste. |
| [Konfigurationsreferenz](configuration.md) | Jede Einstellung, ihr Standardwert und womit die API den Start verweigert. |
| [Verzeichnisse](directories.md) | Active Directory und OpenLDAP, Verbindungssicherheit, mehrere Verzeichnisse gleichzeitig, Failover, was gelesen und was geschrieben wird. |
| [Zugriffskontrolle](access-control.md) | Rollen, der Berechtigungskatalog, Rollenzuordnungen, geschützte Konten und Gruppen. |
| [Funktionen](features.md) | Benutzer, Massenoperationen, der Login-Generator, Gruppen, Organisationseinheiten, Computer, Audit-Log, Rate-Limits, die Konsole. |
| [REST-API](api.md) | Konventionen — Authentifizierung, Header, Paginierung, Fehler — und alle Endpunkte. |
| [Betrieb](operations.md) | Protokollierung und Log-Shipping, Datenbank und Migrationen, Caches, Backups. |
| [Fehlerbehebung](troubleshooting.md) | Startverweigerungen, fehlgeschlagene Anmeldungen und auffällige Auflistungen mit ihren Ursachen. |
| [Entwicklung](development.md) | Architektur, Bauen, Testen und die Konventionen, die die Tests erzwingen. |

## An anderer Stelle im Repository

- [SECURITY.md](https://github.com/Nelsar/Axia/blob/main/SECURITY.md) — das Vertrauensmodell,
  bekannte Einschränkungen und wie Sie eine Sicherheitslücke melden. Lesen Sie die bekannten
  Einschränkungen vor der Bereitstellung.
- [CONTRIBUTING.md](https://github.com/Nelsar/Axia/blob/main/CONTRIBUTING.md) — wie Sie ausführen,
  was die CI ausführt, und welche Konventionen für einen Pull Request gelten.
- [ROADMAP.md](https://github.com/Nelsar/Axia/blob/main/ROADMAP.md) — was geplant ist und was noch
  nicht fertig ist.
- [frontend/README.md](https://github.com/Nelsar/Axia/blob/main/frontend/README.md) — die eigene
  Struktur der Konsole.
