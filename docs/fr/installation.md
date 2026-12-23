---
title: Installation
parent: Français
nav_order: 3
lang: fr
description: >-
  Prérequis et dépendances de Nelsar.Axia, et les trois façons d'obtenir une instance
  fonctionnelle : démarrage rapide avec Docker, à partir des sources avec votre annuaire ou
  avec un annuaire de test local.
---

# Installation

Trois façons d'obtenir une instance fonctionnelle, de la plus rapide à la plus proche de la production :

1. [Option 1 : démarrage rapide avec Docker](#option-1--démarrage-rapide-avec-docker) : API, console et un OpenLDAP de démonstration, en une seule
   commande. Pour l'essayer.
2. [Option 2 : à partir des sources, avec votre annuaire](#option-2--à-partir-des-sources-avec-votre-annuaire) : l'API et la
   console s'exécutent depuis l'arborescence de travail, pointées vers un serveur AD ou LDAP dont vous disposez déjà.
3. [Option 3 : à partir des sources, avec l'annuaire de test local](#option-3--à-partir-des-sources-avec-lannuaire-de-test-local) :
   même principe, avec un OpenLDAP jetable structuré comme AD dans Docker. Pour le développement.

La production fait l'objet d'une page dédiée : [Déploiement en production](production.md). Sous Windows, il existe également
un MSI qui l'installe en tant que service, sans Docker : [Programme d'installation Windows](installation-windows.md).

## Prérequis

### Ce dont vous avez besoin, selon l'option

| | Démarrage rapide | À partir des sources | Annuaire de test local |
| --- | --- | --- | --- |
| Docker Engine avec Compose v2 | **oui** | — | **oui** |
| .NET SDK 10 | — | **oui** | **oui** |
| Node.js 22 (ou 20.19+) et npm | — | **oui** | **oui** |
| Un serveur LDAP / AD accessible | — | **oui** | — (fourni) |
| PostgreSQL | — (fourni) | **oui**, ou SQLite, ou celui dans `deploy/dev` | — (fourni) |
| Outils clients OpenLDAP (`ldapsearch`, `ldapadd`) | — | facultatif | facultatif, pour l'interroger manuellement |
| Python 3 | — | — | uniquement pour régénérer les données de test |
| `openssl` | — | pour générer les clés | pour générer les clés |

Versions avec lesquelles le projet est compilé et testé :

| Dépendance | Version | Remarques |
| --- | --- | --- |
| .NET SDK | 10.0 (10.0.112) | `global.json` n'est pas figé ; n'importe quel SDK 10.0 devrait convenir. |
| Runtime ASP.NET Core | 10.0 | Pour exécuter un build publié sans le SDK. |
| Node.js | 22 (20.19+ fonctionne) | Vite 8 nécessite 20.19 ou 22.12 et ultérieur. La CI et l'image Docker de la console compilent sur Node 22. |
| Docker / Compose | Compose v2 (`docker compose`, pas `docker-compose`) | |
| Image OpenLDAP (démarrage rapide, dev) | `osixia/openldap:1.5.0` | |
| PostgreSQL | 17 (`postgres:17-alpine` dans le démarrage rapide, en dev et en CI) | Toute version prise en charge devrait convenir. |
| Image nginx (conteneur de la console) | `nginxinc/nginx-unprivileged:1.27-alpine` | |

### Système d'exploitation

- **Linux, macOS, Windows** : conviennent tous pour l'API avec `ProviderType=StandardLdap`.
- **Windows uniquement** : `ProviderType=ActiveDirectory`. Sur tout autre système d'exploitation, l'API refuse de démarrer avec
  cette option. `StandardLdap` communique tout aussi bien avec Active Directory et constitue le choix recommandé.

### Bibliothèques dont dépend l'API

Restaurées automatiquement par `dotnet restore` ; listées afin que vous sachiez ce que vous exécutez.

| Paquet | Usage |
| --- | --- |
| `Novell.Directory.Ldap.NETStandard` 3.6 | LDAP pour le fournisseur `StandardLdap` |
| `System.DirectoryServices` (+ `.AccountManagement`) 10.0 | le fournisseur `ActiveDirectory` réservé à Windows |
| `Npgsql.EntityFrameworkCore.PostgreSQL` 10.0 | la base de données, sur PostgreSQL |
| `Microsoft.EntityFrameworkCore.Sqlite` 10.0 | la base de données, sur SQLite |
| `Microsoft.AspNetCore.Authentication.JwtBearer` 10.0 | jetons bearer |
| `MediatR` 12, `FluentValidation` 12 | pipeline de cas d'utilisation et validation |
| `Serilog.AspNetCore` 10, `Serilog.Sinks.Http`, `Serilog.Sinks.Grafana.Loki` | journalisation structurée et envoi des journaux |
| `Swashbuckle.AspNetCore` 6.6 | Swagger UI (Development uniquement) |

La console : React 19, TypeScript 7, Vite 8. Rien d'autre à l'exécution.

### Réseau

| De | Vers | Port | Raison |
| --- | --- | --- | --- |
| Navigateur | console | 5500 (dev) / 8080 (conteneur) | l'interface web |
| Navigateur | API | 5063 (dev) | la console appelle l'API directement en développement ; dans la configuration par conteneurs, nginx proxifie `/api/` à la place |
| API | annuaire | 636 (LDAPS, par défaut), 389 (StartTLS ou en clair), 3268/3269 (catalogue global, lecture seule) | toute opération |
| API | PostgreSQL | 5432 | son propre état ; absent avec SQLite |
| API | Logstash / Loki | selon la configuration | uniquement si l'envoi des journaux est activé |

L'API n'établit aucune autre connexion sortante.

## Option 1 : démarrage rapide avec Docker

Nécessite Docker avec Compose v2 et rien d'autre.

```bash
git clone https://github.com/Nelsar/Axia.git
cd Axia
docker compose up
```

Le premier démarrage télécharge les images publiées de l'API et de la console depuis GitHub Container
Registry, pour amd64 et arm64. `docker compose up --build` les compile à la place depuis la copie locale,
ce qui prend quelques minutes ; c'est également ce qui se produit lorsque la version nommée dans `docker-compose.yml` n'a
pas encore été publiée. Lorsque l'API affiche `Now listening on`, ouvrez <http://localhost:8080>.

Chaque mot de passe de démonstration est `Axia-Demo-1` :

| Identifiant | Rôle |
| --- | --- |
| `admin.demo` | Admin |
| `creator.demo` | UserCreator |
| `editor.demo` | UserEditor |
| `user.demo` | User |

Ce que `docker compose up` démarre (voir
[`docker-compose.yml`](https://github.com/Nelsar/Axia/blob/main/docker-compose.yml)) :

| Service | Ce qu'il fait |
| --- | --- |
| `init` | S'exécute avant les autres. Génère une autorité de certification et un certificat pour l'annuaire, `Jwt__Key` et `Encryption__Key` de l'API, ainsi que le mot de passe de la base de données, dans des volumes Docker. Ne crée que ce qui manque, afin qu'ils restent identiques d'un redémarrage à l'autre. |
| `openldap` | OpenLDAP avec le contenu de démonstration provenant de [`deploy/quickstart/bootstrap.ldif`](https://github.com/Nelsar/Axia/blob/main/deploy/quickstart/bootstrap.ldif), uniquement en LDAPS, non exposé sur l'hôte. |
| `postgres` | PostgreSQL 17, la base de données de l'API, dans le volume `db-data`. Non exposé sur l'hôte. |
| `api` | L'API : `ghcr.io/nelsar/axia-api`, ou l'arborescence de travail avec `--build`. Contacte l'annuaire en LDAPS et vérifie son certificat. |
| `console` | `ghcr.io/nelsar/axia-console` : nginx servant la console compilée sur `127.0.0.1:8080`, et proxifiant `/api/` vers l'API. Le seul service exposé. |

Le port peut être modifié avec `CONSOLE_PORT=9090 docker compose up`, et la version des images avec
`AXIA_VERSION=x.y.z docker compose up`.

`docker compose down` l'arrête ; `docker compose down -v` supprime également l'annuaire, ses
certificats, les clés et la base de données.

Un démarrage rapide installé avec la version 0.2 ou antérieure stockait sa base de données dans SQLite, dans le volume `api-data`, qui
n'est plus utilisé ; le nouveau démarre à vide. [Migration vers une autre base de données](operations.md#migration-vers-une-autre-base-de-données)
explique comment récupérer l'ancienne base.

L'annuaire du démarrage rapide n'est accessible qu'à l'intérieur de Docker. Pour exécuter l'API à partir des sources avec un
annuaire sur votre machine, utilisez l'option 3.

## Option 2 : à partir des sources, avec votre annuaire

### 1. Récupérer le code et restaurer les dépendances

```bash
git clone https://github.com/Nelsar/Axia.git
cd Axia
dotnet restore
npm --prefix frontend ci
```

### 2. Créer les fichiers de configuration

L'API lit `Nelsar.Axia.Api/appsettings.json` et, en mode Development,
`appsettings.Development.json` par-dessus. Aucun des deux ne figure dans le dépôt, car tous deux contiennent des
secrets. Partez des fichiers d'exemple :

```bash
cp Nelsar.Axia.Api/appsettings.json.example Nelsar.Axia.Api/appsettings.json
cp Nelsar.Axia.Api/appsettings.Development.json.example Nelsar.Axia.Api/appsettings.Development.json
```

### 3. Générer les deux clés

```bash
openssl rand -base64 48   # Jwt:Key : clé de signature des jetons, au moins 32 octets
openssl rand -base64 32   # Encryption:Key : clé AES pour les mots de passe de liaison stockés
```

Placez la première sous `Jwt:Key` et la seconde sous `Encryption:Key`. L'API refuse de démarrer
si l'une ou l'autre est manquante, trop courte, mal formée ou contient encore la valeur d'exemple du fichier modèle.

> Conservez `Encryption:Key` une fois en service. Les mots de passe de liaison des annuaires stockés dans la base de données
> sont chiffrés avec cette clé ; une autre clé rend chacun d'eux illisible tant qu'il n'est pas saisi
> à nouveau.

### 4. Lui fournir une base de données

L'exemple Development pointe vers le PostgreSQL de `deploy/dev`, qui ne nécessite que Docker :

```bash
docker compose -f deploy/dev/docker-compose.ldap.yml up -d --wait postgres
```

Pour utiliser votre propre serveur, définissez `ConnectionStrings:DefaultConnection` dans
`appsettings.Development.json` en conséquence. Pour fonctionner sans aucun serveur de base de données, utilisez SQLite :

```jsonc
"Database": { "Provider": "Sqlite" },
"ConnectionStrings": { "DefaultConnection": "Data Source=nelsar-axia-dev.db" }
```

L'API crée ses tables au premier démarrage. Voir
[Configuration](configuration.md#database-et-connectionstrings).

### 5. La pointer vers votre annuaire

Modifiez la section `Ldap`. Pour Active Directory en LDAPS :

```jsonc
"Ldap": {
  "Server": "dc01.corp.example.com",        // doit correspondre à un nom dans le certificat du DC
  "Security": "Ldaps",                       // valeur par défaut ; port 636
  "BaseDn": "DC=corp,DC=example,DC=com",
  "AdminUsername": "svc-axia@corp.example.com",
  "AdminPassword": "…",
  "ProviderType": "StandardLdap"
}
```

Pour OpenLDAP avec StartTLS sur le port 389 :

```jsonc
"Ldap": {
  "Server": "ldap.example.org",
  "Security": "StartTls",
  "BaseDn": "dc=example,dc=org",
  "AdminUsername": "cn=axia,ou=services,dc=example,dc=org",
  "AdminPassword": "…"
}
```

Si le certificat de l'annuaire est émis par une autorité de certification interne à laquelle la machine ne fait pas confiance, ajoutez
`"TrustedCaCertificatePath": "/path/to/ca.pem"`. La vérification du certificat ne peut pas être désactivée.

Chaque paramètre est décrit dans la [Référence de configuration](configuration.md#ldap). Les droits nécessaires pour le compte de
liaison sont détaillés dans [Déploiement en production → Le compte de liaison](production.md#le-compte-de-liaison).

### 6. Désigner les administrateurs

L'API ne démarrera pas tant qu'un groupe d'annuaire, désigné par son DN complet, n'est pas associé au rôle Admin :

```jsonc
"RoleMappings": {
  "GroupDns": {
    "Admin":       "CN=Axia-Admins,OU=Groups,DC=corp,DC=example,DC=com",
    "UserCreator": "CN=Axia-Creators,OU=Groups,DC=corp,DC=example,DC=com",
    "UserEditor":  "CN=Axia-Editors,OU=Groups,DC=corp,DC=example,DC=com",
    "UserDeleter": "CN=Axia-Deleters,OU=Groups,DC=corp,DC=example,DC=com"
  }
}
```

Seul `Admin` est requis. Utilisez le véritable DN du groupe ; l'API vérifie le format, mais pas l'existence du groupe.
Un DN erroné permet de démarrer sans erreur, mais ne laisse personne en mesure d'administrer l'application. Voir
[Dépannage](troubleshooting.md#aucun-mappage-de-rôle-naccorde-le-rôle-admin).

Sur OpenLDAP, listez également les groupes dont les membres administrent l'annuaire lui-même, afin que seul un
administrateur de l'application puisse les modifier (AD protège ces groupes automatiquement) :

```jsonc
"DirectoryProtection": { "ProtectedGroups": [ "cn=axia-admins,ou=groups,dc=example,dc=org" ] }
```

### 7. Démarrer l'API

```bash
dotnet run --project Nelsar.Axia.Api --launch-profile http
```

Le profil `http` définit `ASPNETCORE_ENVIRONMENT=Development` et écoute sur
<http://localhost:5063>. Au premier démarrage, l'API crée ses tables dans la base de données, applique les
migrations et insère les valeurs par défaut. Swagger UI est accessible à l'adresse <http://localhost:5063/swagger> en mode Development.

Le profil de lancement `https` s'exécute en mode **Production** : il ne charge pas `appsettings.Development.json`
et ne sert pas Swagger.

### 8. Démarrer la console

```bash
npm --prefix frontend run dev
```

Ouvrez <http://localhost:5500>. La console appelle l'API sur `http://localhost:5063` par défaut ; l'écran
de connexion dispose d'un champ **Adresse de l'API** pour le modifier. L'API accepte les navigateurs sur n'importe quel port
de boucle locale sans configuration. Ce champ n'existe que sur le serveur de développement : la console de l'image Docker
appelle toujours l'API sur sa propre origine.

### 9. Se connecter

Connectez-vous avec un compte de votre annuaire : un identifiant (`uid`, `sAMAccountName`), un
`userPrincipalName` ou une adresse e-mail, selon `Ldap:UserSearchFilter`. Les membres du
groupe associé à Admin obtiennent le rôle Admin. Tous les autres obtiennent `User` tant que d'autres mappages ne sont pas
ajoutés.

## Option 3 : à partir des sources, avec l'annuaire de test local

[`deploy/dev`](https://github.com/Nelsar/Axia/tree/main/deploy/dev) contient un OpenLDAP pour le
développement : exposé sur `127.0.0.1:389` en LDAP en clair, avec les comptes de démonstration du démarrage rapide ainsi qu'un
domaine structuré comme Active Directory d'environ 1 500 comptes, 2 000 ordinateurs et 110 groupes — et un
PostgreSQL sur `127.0.0.1:5432` pour l'état propre de l'API. [Annuaire de test local](local-directory.md)
décrit son contenu.

1. Étapes 1 à 3 de l'option 2 (code, fichiers de configuration, clés).
2. Démarrez l'annuaire et la base de données à côté :

   ```bash
   docker compose -f deploy/dev/docker-compose.ldap.yml up -d --wait
   ```

   Sous Linux, si votre utilisateur ne fait pas partie du groupe `docker`, préfixez la commande avec `sudo`. Le premier démarrage
   charge toutes les données et prend environ 40 secondes ; `--wait` rend la main une fois l'opération terminée.

3. Dans `appsettings.Development.json`, pointez l'API vers cet annuaire :

   ```jsonc
   "Ldap": {
     "Server": "localhost",
     "Port": 389,
     "Security": "None",
     "BaseDn": "dc=example,dc=org",
     "AdminUsername": "cn=admin,dc=example,dc=org",
     "AdminPassword": "adminpassword",
     "UserSearchFilter": "(&(objectClass=person)(|(uid={0})(sAMAccountName={0})(userPrincipalName={0})(mail={0})))",
     "ProviderType": "StandardLdap"
   },
   "RoleMappings": {
     "GroupDns": {
       "Admin":       "cn=axia-admins,ou=groups,dc=example,dc=org",
       "UserCreator": "cn=axia-creators,ou=groups,dc=example,dc=org",
       "UserEditor":  "cn=axia-editors,ou=groups,dc=example,dc=org",
       "UserDeleter": "cn=axia-deleters,ou=groups,dc=example,dc=org"
     }
   },
   "DirectoryProtection": {
     "ProtectedGroups": [ "cn=axia-admins,ou=groups,dc=example,dc=org" ]
   }
   ```

   `Security: None` correspond à du LDAP en clair. Ce réglage n'est acceptable ici que parce que l'annuaire se trouve sur la
   même machine ; l'API consigne un avertissement à ce sujet à chaque connexion.

4. Étapes 7 et 8 de l'option 2. Connectez-vous avec `admin.demo` / `Axia-Demo-1`.

## Vérifier que tout fonctionne

- `http://localhost:5063/swagger` se charge (Development uniquement).
- `POST /api/v1/auth/login` avec un compte d'annuaire répond `200` avec un jeton :

  ```bash
  curl -s -X POST http://localhost:5063/api/v1/auth/login \
       -H 'Content-Type: application/json' \
       -d '{"email":"admin.demo","password":"Axia-Demo-1"}'
  ```

  Le champ s'appelle `email`, mais il accepte tout identifiant reconnu par le filtre de recherche.
- Le tableau de bord de la console affiche le nom et le rôle de l'utilisateur connecté.

Si l'API s'arrête au démarrage, la dernière ligne du journal indique le paramètre en cause. Voir
[Dépannage](troubleshooting.md).
