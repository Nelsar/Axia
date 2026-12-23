---
title: "Ein Active-Directory-Passwort über LDAP setzen: unicodePwd vs. userPassword"
parent: Blog
grand_parent: Deutsch
nav_order: 4
lang: de
description: >-
  Ein Active-Directory-Passwort über LDAP setzen: Warum userPassword Klartext speichert und
  nichts ändert, wie unicodePwd funktioniert (in Anführungszeichen, UTF-16LE, über TLS) und was
  unwillingToPerform und constraintViolation bedeuten.
---

# Ein Active-Directory-Passwort über LDAP setzen: unicodePwd vs. userPassword

Sie haben ein neues Passwort über LDAP in das Attribut `userPassword` eines Benutzers geschrieben.
Der Server hat Erfolg zurückgemeldet. Der Benutzer meldet sich trotzdem weiterhin mit seinem *alten*
Passwort an, und das neue liegt im Klartext im Verzeichnis. Oder Sie haben `unicodePwd` versucht und
`unwillingToPerform` oder `constraintViolation` erhalten – ohne jede Erklärung.

Dies ist einer der häufigsten Fehler bei LDAP-Passwortänderungen gegen Active Directory. Die
Kurzfassung: **AD setzt Passwörter nicht über `userPassword`. Es verwendet `unicodePwd`, mit einer
exakten Kodierung und ausschließlich über eine verschlüsselte Verbindung.** Hier ist das vollständige
Bild, einschließlich der Fehlermeldungen und ihrer jeweiligen Ursache.

## Warum `userPassword` kein AD-Passwort ändert

In OpenLDAP ist `userPassword` *das* Passwortattribut, und (mit einer Hashing-Richtlinie) setzt das
Schreiben dieses Attributs das Passwort des Kontos. Diese Gewohnheit wird oft direkt auf Active
Directory übertragen, wo sie jedoch stillschweigend das Falsche tut.

In AD ist `userPassword` standardmäßig ein **gewöhnliches Zeichenketten-Attribut**. Sofern
`dSHeuristics` der Domäne nicht `fUserPwdSupport` aktiviert, gilt beim Schreiben dieses Attributs:

- Es ändert **nicht** das Passwort, mit dem sich das Konto anmeldet, und
- es speichert Ihren neuen Wert als **Klartext** am Objekt, lesbar für jeden, der das Attribut
  lesen darf.

Der Schreibvorgang „gelingt“ also, die Anmeldung bleibt unverändert, und Sie haben ein Passwort im
Verzeichnis offengelegt. Das ist das Schlechteste aus beiden Welten – und kein Fehler weist Sie
darauf hin.

## Der richtige Weg: `unicodePwd`

Active Directory setzt Passwörter über das Attribut **`unicodePwd`** und ist dabei bei zwei Dingen
wählerisch: bei der Kodierung und bei der Verbindung.

**Die Kodierung.** Der Wert ist das **in doppelte Anführungszeichen gesetzte** Passwort, das
anschließend als **UTF-16LE** (Little-Endian) kodiert wird. In .NET entspricht das `Encoding.Unicode`:

```csharp
// Admin-Reset: ein MODIFY mit REPLACE auf unicodePwd.
byte[] value = Encoding.Unicode.GetBytes($"\"{password}\"");
// z. B. new DirectoryAttributeModification {
//   Name = "unicodePwd",
//   Operation = DirectoryAttributeOperation.Replace,
//   [ value ] }
```

Die Anführungszeichen sind Teil des Werts, nicht bloß Syntax – vergessen Sie sie, lehnt AD den Wert
ab. Die Kodierung muss ausdrücklich UTF-16LE sein; UTF-8 funktioniert nicht.

**Die Verbindung.** AD akzeptiert `unicodePwd` **nur über einen verschlüsselten Kanal** – LDAPS oder
LDAP mit StartTLS. Über eine unverschlüsselte LDAP-Verbindung antwortet es mit `unwillingToPerform`
und ändert nichts. Das ist beabsichtigt: Das Passwort wird innerhalb der Modify-Anfrage über das
Netzwerk übertragen, sodass AD sich weigert, es im Klartext zu transportieren.

**Zurücksetzen vs. Änderung durch den Benutzer selbst.** Es gibt zwei Varianten:

- **Ein Administrator, der das Passwort eines Benutzers zurücksetzt**, sendet ein einzelnes
  `REPLACE` für `unicodePwd` mit dem neuen Wert in Anführungszeichen.
- **Ein Benutzer, der sein eigenes Passwort ändert**, sendet ein MODIFY mit zwei Operationen: einem
  `DELETE` des alten Werts in Anführungszeichen und einem `ADD` des neuen Werts. Dadurch wird
  nachgewiesen, dass das aktuelle Passwort bekannt ist, und das minimale Kennwortalter wird
  eingehalten, das ein Zurücksetzen umgeht.

## OpenLDAP macht es anders: die Extended Operation „Password Modify“

Wenn Ihr Code sowohl mit AD als auch mit OpenLDAP kommuniziert, beachten Sie, dass der korrekte Weg
bei OpenLDAP **gar kein** Attribut-Schreibvorgang ist. Es ist die **Extended Operation „Password
Modify“** (RFC 3062): Sie bitten den Server, das Passwort zu setzen, und er hasht und speichert es
gemäß seiner eigenen Richtlinie. Das direkte Schreiben von `userPassword` in OpenLDAP ohne ein
Hashing-Overlay speichert das Passwort ungehasht – dieselbe Klartext-Falle, nur von der anderen
Seite.

„Ein LDAP-Passwort setzen“ hat also zwei korrekte Implementierungen, und Sie wählen je nach
Verzeichnisdienst.

## Wie Sie erkennen, mit welchem Verzeichnis Sie sprechen

Raten Sie nicht anhand der Konfiguration – fragen Sie den Server. Lesen Sie das **Root-DSE**:

- Active Directory kündigt die Capability-OID **`1.2.840.113556.1.4.800`** in
  `supportedCapabilities` an. Ist sie vorhanden, verwenden Sie `unicodePwd`.
- Server, die Password Modify unterstützen, führen **`1.3.6.1.4.1.4203.1.11.1`** in
  `supportedExtension` auf. Ist diese vorhanden (und die AD-Capability nicht), verwenden Sie die
  Extended Operation.

Wenn keine der beiden vorhanden ist, weichen Sie nicht auf das Schreiben von `userPassword` aus –
Sie würden Klartext schreiben. Besser laut fehlschlagen, als ein Passwort im Klartext zu speichern.

## Die Fehler und was sie bedeuten

| LDAP-Ergebnis | Code | Was es normalerweise bedeutet |
| --- | --- | --- |
| `unwillingToPerform` | 53 | Sie haben `unicodePwd` über eine unverschlüsselte Verbindung gesendet. Verwenden Sie LDAPS oder StartTLS. |
| `constraintViolation` | 19 | Das Passwort verstößt gegen die Richtlinie: zu kurz, nicht komplex genug, in der Kennworthistorie oder unter dem minimalen Kennwortalter. Geben Sie dies als klares „Passwort abgelehnt“ aus, nicht als „Verzeichnisfehler“. |
| Erfolg, aber Anmeldung unverändert | — | Sie haben `userPassword` in AD geschrieben. Wechseln Sie zu `unicodePwd`. |
| `insufficientAccessRights` | 50 | Das Bind-Konto darf diesen Benutzer nicht zurücksetzen. Bei einem Reset ist das ein ACL-/Delegationsproblem. |

Ein brauchbares Tool macht aus `constraintViolation` ein „Dieses Passwort ist nicht zulässig“ im
Stil eines 400er-Fehlers statt einer vagen Fehlermeldung, denn es handelt sich um einen
Benutzerfehler, nicht um einen Ausfall.

## Einmal richtig umgesetzt

Genau solche Details sollte man einmal hinter einer Schnittstelle implementieren und nie wieder bei
jedem Aufrufer neu. [Nelsar.Axia](https://github.com/Nelsar/Axia) (das Projekt, zu dem dieser Blog
gehört) entscheidet anhand des Root-DSE zwischen `unicodePwd` und Password Modify, sendet den in
Anführungszeichen gesetzten UTF-16LE-Wert über eine verschlüsselte Verbindung, verweigert das
Schreiben eines Passworts vollständig, wenn keine der beiden Capabilities vorhanden ist, und bildet
`constraintViolation` auf ein klares „Passwort abgelehnt“ ab. Derselbe Ablauf zum Zurücksetzen
funktioniert dann gegen Windows AD, Samba AD und OpenLDAP, ohne dass der Aufrufer wissen muss, mit
welchem System er spricht – siehe
[was Axia in jedem Verzeichnis liest und schreibt](../directories.md).

---

Nelsar.Axia ist eine Open-Source-Weboberfläche (Apache-2.0) für Active Directory, Samba AD und
OpenLDAP. Sie können [sie mit einem einzigen Docker-Befehl ausprobieren](../installation.md) und
beobachten, wie ein Passwort-Reset an die richtige Stelle geht.
