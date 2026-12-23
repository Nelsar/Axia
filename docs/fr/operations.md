---
title: Exploitation
parent: Français
nav_order: 11
lang: fr
description: "Exploitation de Nelsar.Axia : journalisation et envoi des journaux, base de données et migrations, caches et sauvegardes."
---

# Exploitation

Exploiter une instance : journaux, base de données, caches, sauvegardes.

## Journalisation

Journaux structurés via Serilog. Les destinations (*sinks*) sont activées sous `Observability`
([référence](configuration.md#observability)).

| Destination | Par défaut | Format |
| --- | --- | --- |
| Console (`stdout`) | activée | JSON compact ; lignes lisibles avec `Console:Json=false` |
| Fichier | activée | JSON compact, `logs/axia-YYYYMMDD.json`, 14 jours, 128 Mo par fichier |
| Logstash (entrée HTTP) | désactivée | lots JSON |
| Grafana Loki | désactivée | API push avec libellés statiques |

### Contenu d'un événement

Chaque événement contient `Application`, le nom de la machine et, lors d'une requête, le `CorrelationId`. Un
événement récapitulatif est écrit par requête HTTP (méthode, chemin, statut, durée). Les cas d'utilisation journalisent leur
démarrage, leur résultat et leur durée, ainsi que chaque décision d'autorisation.

### Données exclues

- **Secrets** : les propriétés dont le nom évoque un secret (`password`, `secret`, `token`, `key`, …)
  sont masquées avant d'atteindre toute destination.
- **Comptes** : les identifiants de connexion et les DN sont masqués dans le journal de diagnostic (`a***@example.org`). Le journal d'audit
  enregistre les acteurs en clair ; c'est sa raison d'être.
- **SQL** : les requêtes d'EF Core sont maintenues au niveau Warning.

### Suivre une requête

Chaque réponse comporte un en-tête `X-Correlation-ID`. Recherchez-le dans les journaux :

```bash
grep '"CorrelationId":"8de46f75c14170e54aef7a3b7da50aae"' logs/axia-*.json | jq .
```

Dans Kibana : `CorrelationId:"8de46f75…"`. Dans Loki : `{app="nelsar-axia"} |= "8de46f75…"`.

Un client peut envoyer son propre identifiant dans `X-Correlation-ID` (court, alphanumérique) pour relier les journaux de l'API
aux siens.

### Envoi des journaux

```bash
# ELK : soit Filebeat qui suit logs/, soit directement vers l'entrée HTTP de Logstash
Observability__Logstash__Enabled=true
Observability__Logstash__Uri=http://logstash:8080
#   input { http { port => 8080 codec => json } }

# Grafana Loki
Observability__Loki__Enabled=true
Observability__Loki__Uri=http://loki:3100
Observability__Loki__Labels__app=nelsar-axia
Observability__Loki__Labels__env=prod
```

Les expéditeurs mettent en mémoire tampon et suppriment les événements les plus anciens plutôt que de ralentir l'API lorsque la
cible est indisponible. Gardez la destination fichier activée en secours.

### Niveaux de journalisation

`Serilog:MinimumLevel` (voir [Configuration](configuration.md#serilog)). Pour inspecter plus finement le trafic LDAP,
passez `Nelsar.Axia` à `Debug` :

```bash
Serilog__MinimumLevel__Override__Nelsar.Axia=Debug
```

## Avertissements à surveiller

| Message | Signification |
| --- | --- |
| `Directory … is reached over plain LDAP because its security is set to None` | Les mots de passe circulent en clair sur le réseau. |
| `Role mapping … names its group as '…' and grants … to nobody` | Ancien mappage par nom, ignoré. |
| `Error enumerating LDAP users/computers/… after N entries` | Une liste a été tronquée ; elle est signalée comme incomplète. Généralement dû à une limite de taille ou de temps du serveur. |
| `Request named provider …, which is neither an active row nor a configured section` | Un client demande un annuaire qui n'existe pas. |
| `No available LDAP endpoints found for …` | Tous les hôtes d'un annuaire sont injoignables. |
| `… refused after …` (Warning) avec une permission | Quelqu'un a tenté une action qui lui est interdite ; consultez le journal d'audit. |
| `Nelsar.Axia.Api terminated unexpectedly` (Fatal) | Échec du démarrage ; l'exception en indique la raison. |

## La base de données

PostgreSQL ou SQLite, selon `Database:Provider`, à l'adresse `ConnectionStrings:DefaultConnection` ; voir
[Configuration](configuration.md#database-et-connectionstrings). Les tables sont identiques sur les deux moteurs.

| Table | Contenu |
| --- | --- |
| `Providers` | Annuaires ajoutés via l'API, avec mots de passe de liaison (*bind*) chiffrés |
| `RoleMappings` | Groupe → rôle |
| `RolePermissions` | Rôle → permission |
| `RateLimitSettings` | Limites par politique |
| `AuditEvents` | Le journal d'audit (indexé par date/heure) |
| `UserLookups` | Correspondance id → adresse, afin qu'un identifiant utilisateur puisse être résolu vers son entrée |
| `__EFMigrationsHistory` | Migrations appliquées. Sur SQLite, `__EFMigrationsLock` à côté constitue le verrou pris pendant leur application ; PostgreSQL verrouille la table d'historique elle-même. |
| `LdapConfigurations`, `LdapAttributeMappings` | Hérité. Une ligne est écrite au premier démarrage ; rien ne la lit. |

À chaque démarrage, l'API effectue dans l'ordre :

1. Valide les paramètres `Database`, `Jwt`, `Encryption`, `Ldap` et `RoleMappings`.
2. Applique les migrations en attente — l'ensemble propre à la base de données — sous le verrou de migration, afin que deux
   instances démarrant simultanément ne les appliquent pas toutes les deux.
3. Initialise ce qui manque : mappages de rôles depuis `RoleMappings:GroupDns` (uniquement sur une table vide),
   politiques de limitation de débit manquantes, permissions par défaut des rôles (uniquement sur une table vide) et la ligne
   héritée inutilisée `LdapConfigurations`.
4. Convertit les mappages globaux encore écrits par nom vers les DN configurés.
5. Journalise chaque mappage restant par nom.
6. Refuse de continuer sans mappage Admin par DN.

L'initialisation n'écrase jamais ce qu'un administrateur a modifié.

### Sauvegarde et restauration

Sauvegardez `Encryption:Key` avec chaque sauvegarde : sans elle, les mots de passe de liaison stockés dans la sauvegarde
sont illisibles. Les données propres à l'annuaire ne se trouvent pas dans cette base de données ; sauvegardez l'annuaire par ses
propres moyens.

**PostgreSQL** : `pg_dump` pendant que l'API fonctionne, `pg_restore` dans une base de données vide pour restaurer.

```bash
pg_dump --format=custom --file="/backups/nelsar-axia-$(date +%F).dump" "host=db.internal dbname=nelsar_axia user=nelsar_axia"
pg_restore --dbname="host=db.internal dbname=nelsar_axia user=nelsar_axia" --no-owner /backups/nelsar-axia-2026-10-20.dump
```

Dans le démarrage rapide : `docker compose exec postgres pg_dump -U nelsar_axia --format=custom nelsar_axia > nelsar-axia.dump`.

**SQLite** : la base de données est un seul fichier (plus `-wal`/`-shm` pendant que l'API fonctionne). Sauvegardez-la
de façon cohérente avec la commande de sauvegarde de SQLite, ou arrêtez l'API et copiez le fichier :

```bash
sqlite3 /data/nelsar-axia.db ".backup '/backups/nelsar-axia-$(date +%F).db'"
```

Pour restaurer l'une ou l'autre, arrêtez l'API, remettez la base de données en place, démarrez-la. Les migrations mettent à niveau
une sauvegarde plus ancienne.

### Migration vers une autre base de données

`copy-database` copie chaque table d'une base de données vers une autre, quels que soient les deux moteurs.
C'est ainsi qu'un déploiement ayant commencé sur SQLite — comme tous ceux antérieurs à la version 0.3 — migre vers PostgreSQL.

Elle copie vers la base de données avec laquelle l'API est configurée, lue telle que l'API la lit ; les
étapes sont donc : configurer la nouvelle base de données, copier, démarrer.

1. Arrêtez l'API. Sauvegardez l'ancienne base de données.
2. Créez une base de données PostgreSQL vide et un compte qui en est propriétaire.
3. Pointez la configuration vers celle-ci — `Database__Provider=PostgreSql` et son
   `ConnectionStrings__DefaultConnection` — mais ne démarrez pas encore l'API : à son premier démarrage, elle
   initialise la base de données, et la copie ne s'effectue que dans une base vide.
4. Exécutez l'image avec `copy-database`, en nommant l'ancienne base de données, avec la même configuration :

   ```bash
   docker run --rm --env-file axia.env -v /srv/nelsar-axia/data:/old:ro \
     ghcr.io/nelsar/axia-api:x.y.z copy-database --from-provider Sqlite --from "Data Source=/old/nelsar-axia.db"
   ```

   Depuis les sources : `dotnet Nelsar.Axia.Api.dll copy-database --from-provider Sqlite --from "Data Source=…"`.

5. Démarrez l'API. Elle trouve ses tables migrées et remplies, et n'initialise rien.

Ce qu'elle fait et ce qu'elle refuse :

- L'ancienne base de données est laissée intacte. Un fichier SQLite est copié, avec son `-wal` si un arrêt en a laissé
  un, dans un dossier temporaire, lu depuis celui-ci puis la copie est supprimée, de sorte que l'original n'est jamais
  ouvert et peut être monté en lecture seule. Un chemin SQLite inexistant provoque une erreur plutôt que la création d'un
  nouveau fichier vide.
- Elle refuse une ancienne base de données dont le schéma est antérieur à celui de cette version. Démarrez une fois cette version dessus,
  avec son propre `Database:Provider`, ce qui la met à jour, puis copiez.
- Elle refuse une cible qui contient déjà des lignes dans n'importe quelle table.
- Elle copie tout dans une seule transaction et vérifie le nombre de lignes de chaque table par rapport à l'ancienne
  base de données avant de valider, de sorte qu'un échec laisse la cible aussi vide qu'elle l'était.
- Les mots de passe de liaison sont copiés tels qu'ils sont stockés, chiffrés ; la nouvelle base de données a donc besoin de la même
  clé `Encryption:Key`.

La même commande déplace une base de données vers SQLite, ou entre deux serveurs PostgreSQL.

**Démarrage rapide**, depuis la version 0.2 ou antérieure : sa base de données SQLite se trouve dans le volume `nelsar-axia_api-data`,
que le démarrage rapide ne monte plus. Pour conserver sa piste d'audit, avant le premier
`docker compose up` de la nouvelle version :

```bash
docker compose up -d --wait postgres
docker compose run --rm -v nelsar-axia_api-data:/old:ro api copy-database --from-provider Sqlite --from "Data Source=/old/nelsar-axia.db"
docker compose up -d
```

### Rétention du journal d'audit

Il n'y a pas de purge automatique. La table grossit d'une ligne par connexion et par modification. Pour l'épurer,
sur PostgreSQL :

```sql
DELETE FROM "AuditEvents" WHERE "Timestamp" < '2025-01-01';
```

Sur SQLite, où l'horodatage est du texte UTC :

```bash
sqlite3 /data/nelsar-axia.db "DELETE FROM AuditEvents WHERE Timestamp < '2025-01-01'; VACUUM;"
```

Exportez d'abord si vous devez conserver l'historique.

## Caches

Tout ce que l'API met en cache, et pour combien de temps. Une modification effectuée en dehors de l'API (directement dans la
base de données, ou dans l'annuaire) est visible au bout de ce délai au maximum.

| Élément | Durée de vie (TTL) |
| --- | --- |
| Permissions d'un appelant (issues de l'appartenance aux groupes et des mappages) | 30 s |
| Résolution d'annuaire (quel hôte de quel annuaire utiliser) | 30 s ; échecs 5 s |
| Paramètres de limitation de débit | 30 s |
| Recherches identifiant utilisateur → entrée | 30 min glissantes |

Il n'y a pas de cache des objets de l'annuaire : les listes et recherches interrogent toujours l'annuaire.

## Capacité

- Les listes à l'échelle de l'annuaire lisent tout l'annuaire (paginé selon `UserSearchPageSize`) et paginent le
  résultat pour le client. Avec des dizaines de milliers d'entrées, un listage prend plusieurs secondes ; chaque demande de
  page répète la lecture.
- Les traitements par lots s'exécutent un par un dans un processus d'arrière-plan, ligne par ligne.
- Une seule instance ; évoluez verticalement (*scale vertically*).

## Redémarrage

Le redémarrage est sans danger : les jetons restent valides (ils sont signés, non stockés), les paramètres sont dans la base de données.
**Les traitements par lots en file d'attente sont perdus** : leurs points de terminaison de statut répondent ensuite `404`. Laissez d'abord
les traitements en cours se terminer.
