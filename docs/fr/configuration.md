---
title: Référence de configuration
parent: Français
nav_order: 6
lang: fr
description: >-
  Chaque paramètre de Nelsar.Axia, sa valeur par défaut et ce que l'API refuse au démarrage.
---

# Référence de configuration

Chaque paramètre lu par l'API, sa valeur par défaut et ce qu'elle refuse.

## Comment la configuration est lue

Configuration standard d'ASP.NET Core, dans cet ordre, les sources ultérieures l'emportant :

1. `Nelsar.Axia.Api/appsettings.json`
2. `Nelsar.Axia.Api/appsettings.{Environment}.json`, par exemple `appsettings.Development.json`
3. Le fichier désigné par `--SettingsFile <path>`, lorsque l'API est démarrée avec cette option
4. Variables d'environnement
5. Arguments de ligne de commande

Aucun des deux fichiers JSON n'est présent dans le dépôt ; copiez-les depuis les fichiers `.example` situés à côté. Les fichiers acceptent les commentaires `//`.

**`--SettingsFile`** conserve les paramètres en dehors du dossier des binaires, ce dont une copie installée a besoin : le [programme d'installation Windows](installation-windows.md) démarre son service avec `--SettingsFile "%ProgramData%\Nelsar.Axia\appsettings.json"`. Un fichier nommé mais introuvable arrête le démarrage. `Nelsar.Axia.Api init-settings <path> [Section:Key=value]…` en crée un — nouvelles clés `Jwt:Key` et `Encryption:Key`, SQLite, base de données et journaux à côté du fichier, port 8080 — ou met à jour un fichier existant : la commande ajoute ce qui manque, écrit les paramètres fournis et laisse tout le reste tel quel, en particulier les clés. Elle ne conserve pas les commentaires `//` lorsqu'elle réécrit un fichier. `copy-database` accepte aussi `--SettingsFile`.

**Les variables d'environnement** utilisent un double tiret bas pour chaque niveau d'imbrication, et un indice pour les éléments de tableau :

```bash
Ldap__Server=dc01.corp.example.com
RoleMappings__GroupDns__Admin="CN=Axia-Admins,OU=Groups,DC=corp,DC=example,DC=com"
Cors__AllowedOrigins__0=https://axia.example.com
DirectoryProtection__ProtectedGroups__0="cn=axia-admins,ou=groups,dc=example,dc=org"
```

**Le nom d'environnement** provient de `ASPNETCORE_ENVIRONMENT` (`Production` par défaut). Il détermine si `appsettings.Development.json` est lu, si Swagger est servi (en Development uniquement) et si l'en-tête HSTS est envoyé (partout sauf en Development).

**Une image de conteneur ne contient jamais `appsettings.json`.** `.dockerignore` l'exclut de l'image, tout comme la base de données et les journaux, afin que les secrets qu'ils contiennent ne puissent pas voyager avec elle. Configurez un conteneur via l'environnement ou un fichier monté.

**Les paramètres sont vérifiés au démarrage.** La plupart des erreurs arrêtent l'API avant qu'elle n'accepte une requête, avec une ligne de journal qui indique le paramètre et la correction. Voir [Ce qui empêche le démarrage](#ce-qui-empêche-le-démarrage).

## Index rapide

| Section | Obligatoire | Rôle |
| --- | --- | --- |
| [`Jwt`](#jwt) | **oui** (`Key`) | Signature des jetons |
| [`Encryption`](#encryption) | **oui** (`Key`) | Chiffrement des mots de passe de liaison stockés |
| [`Ldap`](#ldap) | **oui** en pratique | L'annuaire par défaut |
| [`RoleMappings`](#rolemappings) | **oui** (`GroupDns:Admin`) | Quels groupes reçoivent quel rôle |
| [`DirectoryProtection`](#directoryprotection) | sur OpenLDAP | Groupes que seul un Admin peut modifier |
| [`Database`](#database-et-connectionstrings) | **oui** (`Provider`) | Quelle base de données |
| [`ConnectionStrings`](#database-et-connectionstrings) | **oui** avec PostgreSQL | Où elle se trouve |
| [`Auth`](#auth) | non | Auto-inscription |
| [`Cors`](#cors) | lorsque la console n'est pas sur localhost | Quels sites web peuvent appeler l'API |
| [`ReverseProxy`](#reverseproxy) | derrière un proxy | À quels `X-Forwarded-*` faire confiance |
| [`Https`](#https) | lorsque l'API détient le certificat | Redirection HTTP → HTTPS |
| [`Console`](#console) | non | Servir la console depuis l'API elle-même |
| [`Observability`](#observability) | non | Destinations de journaux et identifiants de corrélation |
| [`Serilog`](#serilog) | non | Niveaux de journalisation |

## `Jwt`

| Clé | Par défaut | Description |
| --- | --- | --- |
| `Jwt:Key` | aucune, **obligatoire** | Clé de signature HMAC-SHA256 pour les jetons Bearer. Au moins 32 octets (UTF-8). Générez-la avec `openssl rand -base64 48`. |
| `Jwt:Issuer` | `Nelsar.Axia.Api` | Inscrit dans chaque jeton et exigé au retour. |
| `Jwt:Audience` | `Nelsar.Axia.Api` | Même chose, pour la revendication d'audience. |
| `Jwt:ExpiresInMinutes` | `60` | Durée de vie du jeton. Les jetons ne peuvent pas être révoqués ; c'est donc la durée pendant laquelle un jeton volé reste utilisable. Désactiver le compte dans l'annuaire met fin à sa session plus tôt, sous 30 secondes (voir [Contrôle d'accès](access-control.md#sessions-and-tokens)). |

Refusé au démarrage : clé manquante, clé contenant `CHANGE_ME` (le texte de remplacement publié), clé de moins de 32 octets, `Issuer` ou `Audience` vide, durée de vie inférieure à une minute.

Changer la clé déconnecte tout le monde : les jetons existants ne sont plus validés.

## `Encryption`

| Clé | Par défaut | Description |
| --- | --- | --- |
| `Encryption:Key` | aucune, **obligatoire** | Encodage Base64 d'une clé AES de 16, 24 ou 32 octets. Utilisée avec AES-GCM pour chiffrer les mots de passe de liaison des annuaires stockés dans la base de données. Générez-la avec `openssl rand -base64 32`. |

Refusé au démarrage : manquante, valeur de remplacement `CHANGE_ME`, base64 invalide ou mauvaise longueur.

Il n'existe pas de procédure de rotation. Avec une clé différente, chaque mot de passe de liaison stocké devient illisible ; les annuaires concernés le signalent (au lieu de planter) jusqu'à ce que chaque mot de passe soit saisi de nouveau.

## `Ldap`

L'annuaire par défaut, utilisé par toute requête qui n'en désigne pas un autre.

| Clé | Par défaut | Description |
| --- | --- | --- |
| `Ldap:Server` | vide | Nom d'hôte ou adresse. Pour LDAPS et StartTLS, il doit correspondre à un nom du certificat du serveur. Vide signifie qu'il n'y a pas d'annuaire par défaut (tous les annuaires proviennent de la base de données) ; une connexion sans préciser d'annuaire répond alors `502` « no server configured ». |
| `Ldap:Security` | `Ldaps` | `Ldaps` (TLS dès le premier octet), `StartTls` (connexion en clair mise à niveau ; échoue plutôt que de continuer sans chiffrement) ou `None` (LDAP en clair ; chaque mot de passe circule lisiblement sur le réseau ; journalisé en avertissement à chaque connexion). |
| `Ldap:Port` | `636` pour `Ldaps` ; `389` pour `StartTls`/`None` | Laissez vide pour le port standard. Un port qui contredit le mode arrête le démarrage (LDAPS sur 389, StartTLS/None sur 636). `3268`/`3269` (Global Catalog) sont acceptés mais **en lecture seule** : toute écriture est refusée. |
| `Ldap:TrustedCaCertificatePath` | vide | Fichier PEM ou DER contenant une autorité de certification (ou le propre certificat d'un serveur auto-signé) à approuver en plus du magasin du système d'exploitation. S'applique à chaque annuaire `StandardLdap`, y compris ceux en base de données. Le nom d'hôte reste vérifié ; la vérification ne peut pas être désactivée. Un fichier illisible arrête le démarrage. |
| `Ldap:BaseDn` | vide | Point de départ des recherches. Également l'emplacement où **les nouveaux comptes sont créés** (voir [Annuaires](directories.md#what-the-application-writes)). |
| `Ldap:AdminUsername` | vide | Le compte de liaison (*bind*) : un DN (`cn=admin,dc=example,dc=org`), ou pour AD un UPN (`svc-axia@corp.example.com`). Chaque opération est effectuée avec ce compte. Il ne peut jamais être modifié via l'application ; cette protection le reconnaît par son DN ou ses attributs de connexion, évitez donc la forme `DOMAIN\name`, qu'AD accepte mais que la protection ne peut pas faire correspondre. |
| `Ldap:AdminPassword` | vide | Son mot de passe. Évitez de le stocker dans des fichiers en production : `Ldap__AdminPassword`. |
| `Ldap:UserSearchFilter` | `(&(objectClass=person)(\|(uid={0})(sAMAccountName={0})(userPrincipalName={0})(mail={0})))` | Comment un identifiant saisi à la connexion est recherché, essayé en premier. `{0}` est remplacé par l'identifiant échappé. La valeur par défaut couvre OpenLDAP (`uid`), AD (`sAMAccountName`, `userPrincipalName`) et l'e-mail. S'il ne trouve rien, l'API essaie également `mail`, `userPrincipalName`, `sAMAccountName` et `uid` séparément (voir [Annuaires](directories.md#accounts)), donc restreindre ce filtre n'empêche pas à lui seul de se connecter avec ces attributs. |
| `Ldap:ProviderType` | `StandardLdap` | `StandardLdap` (tout OS, tout annuaire LDAP v3) ou `ActiveDirectory` (Windows uniquement ; refusé au démarrage ailleurs ; pas de gestion des groupes). |
| `Ldap:UserSearchPageSize` | `500` | Taille de page pour les listages à l'échelle de l'annuaire (résultats paginés RFC 2696). Gardez-la inférieure ou égale à la limite du serveur (AD : `MaxPageSize`, 1000 par défaut). |
| `Ldap:ConnectTimeoutSeconds` | `10` | Délai d'attente pour qu'un annuaire accepte une connexion, négociation TLS incluse. De 1 à 300 ; toute autre valeur arrête le démarrage. S'applique à chaque annuaire, y compris ceux en base de données ; une section `Ldap:Providers:{id}` peut définir le sien. |
| `Ldap:OperationTimeoutSeconds` | `30` | Délai d'attente pour qu'un annuaire réponde à une opération — liaison, page de recherche, écriture — et limite de temps transmise au serveur pour chaque recherche. De 1 à 300. Même portée que ci-dessus. Un annuaire qui ne répond pas à temps est signalé indisponible (`502`). |

### `Ldap:Providers:{id}`

Annuaires supplémentaires déclarés dans la configuration plutôt qu'en base de données, sélectionnés par `X-LDAP-Provider-Id: {id}`. Chacun accepte les mêmes clés que `Ldap`, plus :

| Clé | Description |
| --- | --- |
| `Ldap:Providers:{id}:Servers` | Hôtes séparés par des virgules, essayés dans l'ordre (basculement). Se replie sur `Server`. |

Ils ne sont vérifiés que lorsqu'une requête en désigne un ; un fournisseur défaillant est signalé à ce moment-là, et non au démarrage. Le sélecteur d'annuaire de la console ne liste que les annuaires enregistrés en base de données.

## `RoleMappings`

| Clé | Par défaut | Description |
| --- | --- | --- |
| `RoleMappings:GroupDns:{Role}` | aucun ; **`Admin` obligatoire** | DN complet du groupe d'annuaire dont les membres reçoivent `{Role}`. Rôles : `Admin`, `UserCreator`, `UserEditor`, `UserDeleter`. |
| `RoleMappings:AllowMappingsByName` | `false` | Indique si les anciens mappages qui désignent un groupe par son seul CN comptent. **Laissez désactivé** : un tel mappage correspond à n'importe quel groupe portant ce nom où qu'il soit dans l'annuaire. |

À chaque démarrage :

- **Base de données neuve** : un mappage global est créé pour chaque entrée dans `GroupDns`.
- **Base de données existante** : tout mappage global encore écrit par nom pour un rôle listé ici est converti vers le DN fourni, **une seule fois**, et enregistré. Modifier `GroupDns` par la suite ne déplace pas un mappage qui est déjà un DN ; modifiez-le sous *Correspondances de rôles* ou via l'API.
- Une erreur est journalisée pour chaque mappage encore écrit par nom, à chaque démarrage.
- **Le démarrage est refusé** si aucun mappage n'accorde Admin par DN (sauf si `AllowMappingsByName` est activé).

Refusé au démarrage : un nom de rôle inconnu, ou une valeur qui n'est pas un DN bien formé.

L'API vérifie que chaque valeur est un DN bien formé, pas que le groupe existe. Un mauvais DN démarre sans erreur et n'accorde le rôle à personne.

## `DirectoryProtection`

| Clé | Par défaut | Description |
| --- | --- | --- |
| `DirectoryProtection:ProtectedGroups` | `[]` | DN des groupes que seul un appelant détenant **toutes** les permissions peut modifier, ainsi que leurs membres. |

Active Directory, celui de Windows ou de Samba, n'a besoin de rien ici : l'application reconnaît ses groupes protégés par SID — Domain Admins, Enterprise Admins, Administrators et les autres — et les protège ainsi que leurs membres, quel que soit leur niveau d'imbrication. OpenLDAP ne marque rien ; listez donc les groupes qui font d'un compte un administrateur de l'annuaire, ainsi que le groupe associé à Admin.

## `Database` et `ConnectionStrings`

Là où l'API conserve ce qui ne se trouve pas dans l'annuaire : les annuaires auxquels elle se connecte, les mappages de rôles, les permissions des rôles, les limites de débit et le journal d'audit.

| Clé | Par défaut | Description |
| --- | --- | --- |
| `Database:Provider` | aucun, **obligatoire** | `PostgreSql` ou `Sqlite`, quelle que soit la casse. |
| `ConnectionStrings:DefaultConnection` | **obligatoire** avec `PostgreSql` ; `Data Source=nelsar-axia.db` avec `Sqlite` | La chaîne de connexion, sous la forme attendue par le pilote du fournisseur. |

**PostgreSQL** est la base de données pour un déploiement. Toute version prise en charge de PostgreSQL fonctionne ; le démarrage rapide et la CI utilisent la version 17. Le compte doit pouvoir créer des tables dans sa base de données au premier démarrage, et chaque fois qu'une mise à niveau apporte une migration :

```bash
Database__Provider=PostgreSql
ConnectionStrings__DefaultConnection="Host=db.internal;Database=nelsar_axia;Username=nelsar_axia;Password=…;SSL Mode=VerifyFull"
```

Utilisez `SSL Mode=VerifyFull` dès que le serveur se trouve sur un autre hôte. Le chiffrement GSS est désactivé sauf si la chaîne de connexion le mentionne (`GSS Encryption Mode=Prefer`) : l'image de l'API ne contient pas de bibliothèque Kerberos, et le pilote en chercherait autrement une à chaque nouvelle connexion.

**SQLite** conserve tout dans un seul fichier et ne nécessite aucun serveur. Les tests unitaires s'exécutent dessus, et cela reste un choix possible pour une petite instance unique ou pour exécuter l'API depuis les sources sans serveur de base de données. Les chemins relatifs sont relatifs au répertoire de travail :

```bash
Database__Provider=Sqlite
ConnectionStrings__DefaultConnection="Data Source=/data/nelsar-axia.db"
```

Il n'y a pas de fournisseur par défaut. Les versions antérieures à 0.3 utilisaient SQLite sans qu'on le leur indique ; une configuration écrite pour l'une d'elles désigne donc un fichier SQLite sans fournisseur. Plutôt que de deviner, l'API s'arrête et le signale : définissez `Sqlite` pour continuer avec ce fichier, ou copiez-le d'abord dans PostgreSQL — voir [Migration vers une autre base de données](operations.md#migration-vers-une-autre-base-de-données).

Les migrations sont appliquées automatiquement au démarrage, chaque base de données à partir de son propre jeu de migrations.

## `Auth`

| Clé | Par défaut | Description |
| --- | --- | --- |
| `Auth:AllowSelfRegistration` | `false` | Indique si `POST /api/v1/auth/register` crée un compte d'annuaire pour un appelant non authentifié. Désactivé, et il vaut mieux le laisser ainsi : seul le limiteur de débit se tient devant. Les administrateurs créent les comptes avec `POST /api/v1/users`. |

## `Cors`

Quels sites web peuvent appeler l'API depuis un navigateur.

| Clé | Par défaut | Description |
| --- | --- | --- |
| `Cors:AllowedOrigins` | `[]` | Origines simples : `https://host[:port]`, sans chemin, sans barre oblique finale, sans joker. **Vide signifie boucle locale uniquement** (`localhost`, `127.0.0.1`, tout port). Nommer une origine remplace la boucle locale par défaut ; listez les deux si vous avez besoin des deux. |
| `Cors:AllowAnyOrigin` | `false` | Autoriser tous les sites web. `*` dans la liste est refusé ; cet interrupteur est la seule façon de le faire, afin que ce soit un choix délibéré. |

Refusé au démarrage : une entrée avec un chemin, une barre oblique finale, un joker ou vide.

CORS décide quelles pages web peuvent lire une réponse dans un navigateur. Ce n'est pas un contrôle réseau et il n'a aucun effet sur les clients qui ne sont pas des navigateurs.

Lorsque la console est servie depuis la même origine que l'API, comme dans le nginx du démarrage rapide, CORS n'intervient pas du tout.

## `ReverseProxy`

| Clé | Par défaut | Description |
| --- | --- | --- |
| `ReverseProxy:KnownProxies` | `[]` | Adresses IP des proxys dont les en-têtes `X-Forwarded-For` et `X-Forwarded-Proto` sont jugés fiables. |
| `ReverseProxy:KnownNetworks` | `[]` | La même chose, sous forme de plages CIDR (`10.0.0.0/8`). |

Tant que le proxy n'est pas désigné, chaque requête semble provenir de l'adresse du proxy : un seul compartiment de limitation de débit partagé par tout le monde, et l'adresse du proxy dans le journal d'audit. Désigner une adresse qui n'est pas réellement votre proxy permet aux appelants de choisir leur propre compartiment de limitation de débit.

## `Https`

| Clé | Par défaut | Description |
| --- | --- | --- |
| `Https:RedirectToHttps` | `false` | Redirige HTTP en clair vers HTTPS. Laissez désactivé derrière un proxy effectuant la terminaison TLS, qui parle en HTTP à l'API et serait redirigé vers lui-même. Activez lorsque l'API détient le certificat. |

L'en-tête HSTS est envoyé hors de Development dans tous les cas.

L'API écoute là où ASP.NET Core en reçoit l'instruction : `ASPNETCORE_URLS` ou `ASPNETCORE_HTTP_PORTS` (l'image de conteneur utilise le port `8080` par défaut), ou le profil de lancement en développement (`5063`).

## `Console`

| Clé | Par défaut | Description |
| --- | --- | --- |
| `Console:Path` | non défini | Le dossier contenant la console compilée (`index.html` et `assets/`). Les chemins relatifs sont relatifs au dossier où se trouvent les binaires de l'API. |

Non défini, l'API sert la console lorsqu'un dossier `wwwroot` contenant un fichier `index.html` se trouve à côté de ses binaires, et l'API seule lorsqu'il n'y en a pas — l'image de conteneur et un dépôt de développement n'en ont pas, et rien ne change pour eux. Défini, le dossier doit contenir la console, sinon le démarrage s'arrête.

Servir la console depuis l'API réunit toute l'application en un seul processus sur un seul port, sans nginx — pour un paquet installé ou un service Windows. Les fichiers de la console reçoivent les en-têtes qu'envoie le nginx de l'image de la console (son `Content-Security-Policy`, `Cross-Origin-Opener-Policy`, `Permissions-Policy` et les autres) ; tout ce qui se trouve sous `/api/` conserve ceux de l'API. Les fichiers sous `/assets/` sont nommés d'après leur contenu et peuvent être mis en cache indéfiniment ; `index.html` est revalidé à chaque chargement, afin qu'une mise à niveau atteigne les navigateurs immédiatement.

La console doit être compilée pour appeler l'API sur sa propre origine, puis publiée avec l'API :

```bash
cd frontend && VITE_API_SAME_ORIGIN=true npm run build && cd ..
dotnet publish Nelsar.Axia.Api -c Release -o publish -p:AxiaConsoleDist=../frontend/dist
```

`publish/wwwroot` contient alors la console.

Démarrée en tant que service Windows ou unité systemd, l'API rend compte au gestionnaire de services. En tant que service Windows, son répertoire de travail est le dossier de ses binaires, de sorte que les chemins relatifs dans la configuration — `Observability:File:Path`, une base de données SQLite — sont résolus à partir de là, et non de `System32`.

## `Observability`

| Clé | Par défaut | Description |
| --- | --- | --- |
| `Observability:ApplicationName` | `Nelsar.Axia.Api` | Joint à chaque événement de journal. |
| `Observability:Console:Enabled` | `true` | Journaliser sur stdout. |
| `Observability:Console:Json` | `true` | JSON compact (pour les collecteurs). `false` donne des lignes lisibles, avec les caractères de contrôle dans les valeurs écrits sous forme d'échappements (`\n`, `\u001b`) afin qu'une valeur ne puisse pas commencer une ligne ; l'exemple Development utilise cela. |
| `Observability:File:Enabled` | `true` | Destination fichier rotative, JSON compact, un fichier par jour. |
| `Observability:File:Path` | `logs/axia-.json` | Modèle de nom de fichier ; la date se place avant l'extension. Montez-le dans un conteneur. |
| `Observability:File:RetainedFileCountLimit` | `14` | Nombre de jours de fichiers conservés. |
| `Observability:File:FileSizeLimitBytes` | `134217728` (128 Mo) | Plafond par fichier ; bascule vers un nouveau fichier une fois atteint. |
| `Observability:Logstash:Enabled` | `false` | Envoyer vers l'entrée HTTP de Logstash. |
| `Observability:Logstash:Uri` | aucune | Par ex. `http://logstash:8080`. |
| `Observability:Logstash:QueueLimitBytes` | `33554432` (32 Mo) | Tampon en mémoire ; les événements les plus anciens sont supprimés plutôt que de bloquer l'API. |
| `Observability:Logstash:BatchSizeLimitBytes` | `5242880` (5 Mo) | Par requête. |
| `Observability:Logstash:BatchPostingLimit` | `1000` | Événements par requête. |
| `Observability:Logstash:PeriodSeconds` | `2` | Intervalle de vidage (*flush*). |
| `Observability:Loki:Enabled` | `false` | Envoyer vers Grafana Loki. |
| `Observability:Loki:Uri` | aucune | URI de base, par ex. `http://loki:3100` ; `/loki/api/v1/push` est ajouté. |
| `Observability:Loki:Labels` | `{}` | Libellés statiques. Gardez-les peu nombreux et à faible cardinalité. |
| `Observability:Loki:Username` / `Password` / `Tenant` | aucun | Pour un Loki derrière une passerelle. Fournissez le mot de passe via l'environnement. |
| `Observability:Correlation:HeaderName` | `X-Correlation-ID` | En-tête de requête lu pour un identifiant de corrélation entrant, et en-tête de réponse dans lequel il est renvoyé. |

Plus d'une destination peut être activée. Garder la destination fichier active sous un expéditeur permet aux journaux de survivre à une panne de l'expéditeur.

## `Serilog`

Seuls les niveaux de journalisation sont lus ici ; les destinations sont choisies sous `Observability`.

```jsonc
"Serilog": {
  "MinimumLevel": {
    "Default": "Information",
    "Override": {
      "Microsoft.AspNetCore": "Warning",
      "Microsoft.EntityFrameworkCore.Database.Command": "Warning",
      "System.Net.Http.HttpClient": "Warning"
    }
  }
}
```

Les trois surcharges sont également les valeurs par défaut intégrées. Le SQL d'EF Core est maintenu à Warning car les DN de liaison des annuaires et la colonne des secrets chiffrés transitent dans ces requêtes.

## Clés inutilisées

`LdapBootstrap:EncryptedBindPasswordExample` dans l'exemple Development n'est lu par rien.
`AllowedHosts` correspond au filtrage d'hôtes d'ASP.NET Core (`*` par défaut).

## Paramètres stockés dans la base de données

Une partie de la configuration réside dans la base de données et se modifie via l'API ou la console, sans redémarrage :

| Élément | Où | Pris en compte |
| --- | --- | --- |
| Annuaires supplémentaires | `/api/v1/providers` | sous 30 s (cache de résolution) |
| Mappages de rôles | `/api/v1/role-mappings` | sous 30 s (cache des permissions) |
| Ce que chaque rôle peut faire | `/api/v1/roles` | sous 30 s |
| Limites de débit | `/api/v1/rate-limit-settings` | sous 30 s, au début des nouvelles fenêtres |

## Ce qui empêche le démarrage

| Message de journal (abrégé) | Correction |
| --- | --- |
| `Jwt:Key is not set` / `…still the placeholder…` / `…shorter than 32 bytes…` | Générez-en une : `openssl rand -base64 48`. |
| `Encryption:Key is not set` / `…not valid base64` / `…decodes to N bytes…` | Générez-en une : `openssl rand -base64 32`. |
| `Database:Provider is not set` | `PostgreSql` avec une chaîne de connexion, ou `Sqlite` pour conserver une base de données de la version 0.2 ou antérieure. Voir [Database](#database-et-connectionstrings). |
| `Database:Provider is PostgreSql, and ConnectionStrings:DefaultConnection is not set` | Indiquez le serveur. |
| `Ldap:Security is Ldaps … and Ldap:Port is 389…` | Utilisez 636, ou `Security: StartTls`, ou (en connaissance de cause) `None`. |
| `Ldap:ProviderType is ActiveDirectory, which cannot use StartTls` | Utilisez `Ldaps`, ou `StandardLdap`. |
| `ActiveDirectory … Windows` | Utilisez `StandardLdap` sous Linux/macOS. |
| `RoleMappings:GroupDns names the role 'X', which does not exist` | Les rôles sont `Admin`, `UserCreator`, `UserEditor`, `UserDeleter`. |
| `RoleMappings:GroupDns:X is '…', which is not a distinguished name` | Donnez le DN complet. |
| `No role mapping grants the Admin role by distinguished name…` | Définissez `RoleMappings:GroupDns:Admin`. |
| une entrée `Cors:AllowedOrigins` citée avec sa forme corrigée | Utilisez une origine simple. |
| un problème `TrustedCaCertificatePath` | Faites-le pointer vers un fichier PEM/DER lisible. |
| `Console:Path is '…', and '…' has no index.html` | Faites-le pointer vers la console compilée (`frontend/dist`), ou retirez-le pour servir l'API seule. |

[Dépannage](troubleshooting.md) en contient davantage, y compris les défaillances survenant après le démarrage.
