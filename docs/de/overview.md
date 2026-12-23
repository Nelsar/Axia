---
title: Übersicht
parent: Deutsch
nav_order: 2
lang: de
description: >-
  Woraus Nelsar.Axia besteht und welche Konzepte die übrige Dokumentation verwendet: Verzeichnisse,
  Sitzungen, Rollen, Berechtigungen, Eintrags-IDs.
---

# Übersicht

Diese Seite beschreibt, woraus Nelsar.Axia besteht, und definiert die Begriffe, die in der übrigen
Dokumentation verwendet werden.

## Die Bestandteile

```
 Browser ──► Konsole (React, statische Dateien) ──► API (ASP.NET Core, :5063 / :8080) ──► Verzeichnis (LDAP/LDAPS)
                                                      │
                                                      └──► PostgreSQL-Datenbank (Einstellungen, Audit-Log)
```

| Bestandteil | Was es ist | Wo es liegt |
| --- | --- | --- |
| **API** | `Nelsar.Axia.Api`, eine ASP.NET-Core-Anwendung auf .NET 10. Jede Operation läuft über sie, und sie führt alle Prüfungen durch. | `Nelsar.Axia.*`-Projekte |
| **Konsole** | Eine Single-Page-Anwendung in React + TypeScript. Sie speichert keinen Zustand über die Sitzung hinaus und erzwingt nichts; sie ist eine komfortable Oberfläche für die API. | `frontend/` |
| **Verzeichnis** | Ihr Active Directory, OpenLDAP oder ein anderer LDAP-Server. Konten, Gruppen, Organisationseinheiten und Computer liegen dort und nur dort. | Ihres |
| **Datenbank** | PostgreSQL oder SQLite für eine einzelne kleine Instanz. Speichert alles, was nicht im Verzeichnis liegt: zusätzliche Verzeichnisverbindungen, Rollenzuordnungen, Rollenberechtigungen, Rate-Limit-Einstellungen und das Audit-Log. Wird beim ersten Start angelegt und migriert. | Ein PostgreSQL-Server oder bei SQLite eine Datei neben der API bzw. auf einem Volume |

Die Anwendung kopiert niemals Verzeichnisobjekte in ihre Datenbank. Jede Auflistung und jede Abfrage
ist eine Live-LDAP-Abfrage; jede Änderung wird direkt in das Verzeichnis geschrieben.

## Konzepte

### Verzeichnis (Provider)

Ein *Verzeichnis* ist ein einzelner LDAP-Server oder eine Gruppe von Failover-Servern mit einem
Base-DN und einem Bind-Konto. Im Code und in der API wird es als *Provider* bezeichnet. Es kann aus
drei Quellen stammen:

1. **Das Standardverzeichnis**: der Abschnitt `Ldap` in der Konfiguration. Es gibt immer eines;
   eine Anfrage, die kein Verzeichnis angibt, verwendet dieses.
2. **In der Datenbank gespeicherte Verzeichnisse**: angelegt über `POST /api/v1/providers` oder
   die Ansicht *LDAP-Provider* der Konsole. Ihre Bind-Passwörter sind mit `Encryption:Key`
   verschlüsselt.
3. **In der Konfiguration deklarierte Verzeichnisse** unter `Ldap:Providers:{id}`, vor allem für
   skriptgesteuerte Bereitstellungen.

Eine Anfrage wählt ein Verzeichnis über den Header `X-LDAP-Provider-Id`. Siehe
[Verzeichnisse](directories.md).

### Provider-Typ

Wie die API mit einem Verzeichnis kommuniziert:

- **`StandardLdap`** (Standardwert und Empfehlung): reines LDAP v3 (RFC 4511) über die
  Novell-LDAP-Bibliothek. Funktioniert mit Active Directory, OpenLDAP und eDirectory unter jedem
  Betriebssystem über LDAPS oder StartTLS.
- **`ActiveDirectory`**: `System.DirectoryServices`. Läuft nur unter Windows, auf anderen Systemen
  verweigert die API damit den Start, und unterstützt weniger Objekttypen: Gruppen liefern
  `501 Not Implemented`. Bevorzugen Sie `StandardLdap` auch bei AD.

### Sitzung

Die Anmeldung ist ein LDAP-*Bind* mit dem eigenen Anmeldenamen und Passwort des Benutzers gegen das
gewählte Verzeichnis. Ist der Bind erfolgreich, stellt die API ein JWT-Bearer-Token aus. Das Token
hält fest:

- den Verzeichniseintrag (seinen DN), der das Passwort nachgewiesen hat;
- das Verzeichnis, an dem er sich angemeldet hat.

Jede nachfolgende Anfrage erfolgt *als dieser Eintrag, in diesem Verzeichnis*. Eine Anfrage, die in
`X-LDAP-Provider-Id` ein anderes Verzeichnis angibt, wird abgelehnt, statt aus einem anderen
Verzeichnis bedient zu werden.

Tokens sind `Jwt:ExpiresInMinutes` (standardmäßig 60) Minuten lang gültig und können nicht
widerrufen werden. Es gibt keine serverseitige Abmeldung und kein Refresh-Token, aber ein im
Verzeichnis deaktiviertes Konto verliert seine Sitzung innerhalb von 30 Sekunden. Siehe
[SECURITY.md](https://github.com/Nelsar/Axia/blob/main/SECURITY.md#known-limitations).

### Rollen und Berechtigungen

- Eine **Berechtigung** ist eine geschützte Operation, zum Beispiel `users.create` oder
  `groups.manage`. Der Katalog ist im Code fest vorgegeben; es gibt 17 Berechtigungen. Siehe
  [Zugriffskontrolle](access-control.md#berechtigungen).
- Eine **Rolle** ist eine benannte Menge von Berechtigungen: `Admin`, `UserCreator`, `UserEditor`,
  `UserDeleter`, `User`. Die Menge der Rollen ist fest; welche Berechtigungen jede Rolle enthält,
  lässt sich bearbeiten – außer `Admin`, die immer alles umfasst.
- Eine **Rollenzuordnung** gewährt den Mitgliedern einer Verzeichnisgruppe (benannt durch ihren DN)
  eine Rolle.

Berechtigungen werden bei jeder Anfrage (für 30 Sekunden zwischengespeichert) aus der aktuellen
Gruppenmitgliedschaft des angemeldeten Eintrags ermittelt. Sie werden niemals aus dem Token gelesen,
sodass das Entfernen einer Person aus einer Gruppe innerhalb einer halben Minute wirksam wird, ohne
dass sie sich abmelden muss.

Ein Konto ohne zugeordnete Gruppe meldet sich mit der Rolle `User` an, die nur Leserechte hat.

### Eintrags-IDs

Benutzer, Gruppen, Organisationseinheiten und Computer werden in der API über eine `id` (eine GUID)
adressiert. Die ID wird nirgends gespeichert. Sie wird aus dem Eintrag selbst abgeleitet (bei
Gruppen, Organisationseinheiten und Computern aus dem DN), sodass **sie sich ändert, wenn ein
Eintrag umbenannt oder verschoben wird**. Ein Client, der eine ID über eine Umbenennung hinweg
behält, erhält `404` und sollte erneut abfragen.

### Audit-Log

Jede Anmeldung und jeder Versuch, das Verzeichnis oder die Einstellungen der Anwendung zu ändern,
wird in das Audit-Log geschrieben: wer es getan hat, an welchem Objekt, ob es erlaubt wurde und wann.
Das schließt abgelehnte Versuche ein. Siehe [Funktionen → Audit-Log](features.md#audit-log).

## Code-Aufbau

```
Nelsar.Axia.Domain          Entitäten, Wertobjekte (DistinguishedName, Email), reine Services
Nelsar.Axia.Application     Anwendungsfälle als MediatR-Commands/-Queries; Validierung, Berechtigungsprüfungen,
                            Auditing und Protokollierung als Pipeline-Behaviours
Nelsar.Axia.Infrastructure  LDAP-Provider, EF Core (PostgreSQL, SQLite), Verschlüsselung, Tokens, Hintergrundjobs
Nelsar.Axia.Migrations.*    die Schema-Migrationen, ein Projekt pro Datenbank
Nelsar.Axia.Api             Controller, Middleware, Composition Root, Observability
Nelsar.Axia.Contracts       DTOs und Modulschnittstellen, die schichtübergreifend genutzt werden
Nelsar.Axia.Tests           xUnit-Tests (Unit, Integration, Architektur)
frontend/                   die Konsole (React, TypeScript, Vite)
deploy/quickstart           was der Docker-Schnellstart einbindet: Demo-LDIF, Schlüssel-/Zertifikatsgenerator
deploy/dev                  das lokale Testverzeichnis für die Entwicklung
```

Berechtigungsprüfungen finden in der Application-Schicht statt, bevor ein Anwendungsfall ausgeführt
wird, nicht in den Controllern. Ein Handler kann nicht erreicht werden, ohne die Prüfung zu
bestehen, und ein Test stellt dies für jeden geschützten Anwendungsfall sicher. Siehe
[Entwicklung](development.md).
