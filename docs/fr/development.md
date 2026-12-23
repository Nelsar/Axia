---
title: Développement
parent: Français
nav_order: 13
lang: fr
description: >-
  Architecture de Nelsar.Axia, compilation, tests et conventions imposées par les tests.
---

# Développement

Comment le code est organisé, comment le compiler et le tester, et quelles conventions chaque
modification doit respecter.
[CONTRIBUTING.md](https://github.com/Nelsar/Axia/blob/main/CONTRIBUTING.md) est la version courte
pour les pull requests.

## Mise en place

```bash
dotnet restore
npm --prefix frontend ci
cp Nelsar.Axia.Api/appsettings.json.example Nelsar.Axia.Api/appsettings.json
cp Nelsar.Axia.Api/appsettings.Development.json.example Nelsar.Axia.Api/appsettings.Development.json
docker compose -f deploy/dev/docker-compose.ldap.yml up -d --wait
```

Configurez ensuite l'API pour l'annuaire local comme indiqué dans
[Installation, option 3](installation.md#path-3-from-source-against-the-local-test-directory), puis
exécutez :

```bash
dotnet run --project Nelsar.Axia.Api --launch-profile http     # API sur :5063, Swagger sur /swagger
npm --prefix frontend run dev                                   # console sur :5500
```

`.claude/launch.json` décrit le serveur de développement de la console pour les outils qui le lisent.

## Architecture

```
Api ──► Application ──► Domain
 │           ▲
 └──► Infrastructure ──┘        (tous utilisent Contracts)
```

| Projet | Contient | Peut dépendre de |
| --- | --- | --- |
| `Nelsar.Axia.Domain` | Entités (`RoleMapping`, `Provider`, …), objets valeur (`DistinguishedName`, `Email`, `EncryptedSecret`), catalogue des permissions, services purs (`UserPatternGenerator`) | rien |
| `Nelsar.Axia.Contracts` | DTO, types requête/réponse, interfaces de modules (`IUsersModule`, …), exceptions traversant les couches | rien |
| `Nelsar.Axia.Application` | Cas d'utilisation sous forme de commandes et requêtes MediatR, validateurs, comportements de pipeline, résolution des permissions et des rôles, `PrivilegeGuard` | Domain, Contracts |
| `Nelsar.Axia.Infrastructure` | Fournisseurs LDAP, `DefaultLdapProviderFactory`, `AppDbContext` EF Core et `AxiaDatabase`, chiffrement AES-GCM, émission de JWT, worker de tâches en masse | Application, Domain, Contracts |
| `Nelsar.Axia.Migrations.PostgreSql`, `.Sqlite` | Migrations propres à chaque base de données ; voir [Migrations de base de données](#migrations-de-base-de-données) | Infrastructure |
| `Nelsar.Axia.Api` | Contrôleurs, middlewares (identifiant de corrélation, en-tête de fournisseur, gestionnaire d'exceptions), CORS, limitation de débit, configuration de Serilog, démarrage | tous |

`LayerBoundaryTests` veille au respect de ces règles.

### Parcours d'une requête

```
HTTP ─► CorrelationIdMiddleware ─► CORS ─► limiteur de débit ─► auth JWT ─► ProviderHeaderMiddleware
     ─► contrôleur ([Authorize(Policy = permission)]) ─► module (IUsersModule …) ─► MediatR
     ─► LoggingBehaviour ─► AuditBehaviour ─► AuthorizationBehaviour ─► ValidationBehaviour
     ─► gestionnaire ─► PrivilegeGuard (pour les écritures sur comptes/groupes) ─► ILdapService ─► fournisseur ─► annuaire
```

- **Autorisation** : vérifiée deux fois volontairement : via la politique du contrôleur, puis par
  `AuthorizationBehaviour` à partir de `IRequirePermission.RequiredPermission` de la requête. C'est
  la seconde vérification qui fait foi ; elle couvre également les requêtes qui ne passent pas par
  HTTP (tâches en masse mises en file d'attente, exécutées sous l'identité de la personne qui les a
  soumises).
- **Audit** : placé en dehors de l'autorisation, afin que les tentatives refusées soient
  enregistrées. Les commandes s'y inscrivent via `IAuditedCommand` ; un test exige que chaque
  commande le fasse.
- **Erreurs** : ce sont des exceptions de domaine (`DomainValidationException` → 400,
  `DomainNotFoundException` → 404, `DomainConflictException` → 409, `PermissionDeniedException` →
  403, `DirectoryUnavailableException` → 502, `FeatureNotImplementedException` → 501), converties
  de manière centralisée par `GlobalExceptionHandler`. Les contrôleurs n'interceptent pas les
  exceptions.

### Accès à l'annuaire

`ILdapService` (Application) → `ILdapProviderFactory` choisit le fournisseur pour la requête
(en-tête, session, cache) → `StandardLdapProvider` (Novell) ou `ActiveDirectoryProvider`
(System.DirectoryServices). Tout ce qui est spécifique à l'annuaire réside dans les fournisseurs :
filtres, échappement, noms d'attributs, mode d'écriture du mot de passe, pagination.

### Frontend

React 19 + TypeScript (strict) + Vite. Logique dans les hooks, balisage dans des composants
présentationnels, assemblage dans les conteneurs. Les DTO dans `src/api/dto.ts` reflètent
manuellement `Nelsar.Axia.Contracts`. Détails :
[frontend/README.md](https://github.com/Nelsar/Axia/blob/main/frontend/README.md).

## Compilation et tests

Ce qu'exécute la CI :

```bash
dotnet build Nelsar.Axia.sln -warnaserror
dotnet test
npm --prefix frontend run build      # vérification des types + build de production
```

La compilation doit être exempte d'avertissements. La CI exécute également le démarrage rapide Docker
de bout en bout, CodeQL, et échoue sur les dépendances présentant des avis de sécurité de gravité
élevée connus.

Les tests (xUnit, ~780) couvrent, au-delà des tests unitaires :

| Domaine | Exemples |
| --- | --- |
| Architecture | `LayerBoundaryTests` |
| Autorisation de chaque cas d'utilisation | `PermissionAuthorizationTests`, `UseCaseAuthorizationTests`, `BulkPermissionTests`, `PrivilegeGuardTests` |
| Isolation des annuaires | `MultiDomainIntegrationTests`, `SelectableProvidersTests`, `DefaultLdapProviderFactoryTests` |
| Paramètres de sécurité | `DeploymentHardeningTests`, `CorsPolicyTests`, `ReverseProxyOptionsTests`, `DirectoryTlsTests`, `JwtSettingsTests` |
| Ce qui atteint les journaux | `LogMaskingTests`, `ObservabilityTests`, `SecretAndFilterTests` |
| Comportement HTTP | `*ControllerIntegrationTests` (via `ApiTestFactory`, environnement `Testing`) |
| Traductions | `ResourceMessageTests` |
| Bases de données : paramètre du fournisseur, migrations de chacune, passage de l'une à l'autre | `DatabaseTests` (SQLite), `PostgreSqlTests` (un serveur réel ; ignoré sauf si `AXIA_TEST_POSTGRES` en désigne un, ce que fait la CI) |
| Active Directory face à un serveur réel : comptes et groupes créés comme ceux d'AD, connexion, politique de mot de passe, protection sans `adminCount` | `SambaAdTests` (le contrôleur de domaine Samba dans `deploy/dev/samba` ; ignoré sauf si `AXIA_TEST_SAMBA` le désigne, ce que fait la CI), `ProtectedSecurityIdentifiersTests` |

Pour exécuter les tests PostgreSQL en local, sur le serveur de `deploy/dev` ou tout autre serveur
sur lequel le compte peut créer des bases de données :

```bash
AXIA_TEST_POSTGRES="Host=localhost;Username=nelsar_axia;Password=nelsar-axia-dev;Database=nelsar_axia" dotnet test --filter PostgreSqlTests
```

Et les tests Samba, sur le contrôleur de domaine dans `deploy/dev` (voir
[Annuaire de test local](local-directory.md#samba-ad)), en utilisant `127.0.0.1` plutôt que
`localhost`, qui peut se résoudre en `::1` en premier :

```bash
AXIA_TEST_SAMBA=127.0.0.1:1636 AXIA_TEST_SAMBA_CA=samba-ca.crt dotnet test --filter SambaAdTests
```

Les tests d'intégration lisent `Nelsar.Axia.Api/appsettings.json` s'il est présent. Un test
s'attend à ce que `Ldap:Server` ne soit pas défini ; voir
[Dépannage → Tests](troubleshooting.md#tests).

Il n'y a pas de tests sur un annuaire réel ; LDAP est simulé à la frontière du fournisseur.
L'[annuaire de test local](local-directory.md) sert aux tests manuels et exploratoires.

### Le programme d'installation Windows

`deploy/windows` génère le MSI décrit dans
[Programme d'installation Windows](installation-windows.md), avec
[WiX 5](https://docs.firegiant.com/wix/), que `dotnet build` télécharge automatiquement. Uniquement
sous Windows, et hors de `Nelsar.Axia.sln`. Depuis la racine du dépôt, pour `x64` ou `arm64` :

```powershell
cd frontend; $env:VITE_API_SAME_ORIGIN = "true"; npm ci; npm run build; cd ..
dotnet publish Nelsar.Axia.Api -c Release -r win-x64 --self-contained -p:AxiaConsoleDist=../frontend/dist -o artifacts/publish/win-x64
dotnet build deploy/windows/Nelsar.Axia.Installer.wixproj -c Release -p:Platform=x64 -p:AxiaPublishDir=artifacts/publish/win-x64 -o artifacts/msi
```

`artifacts/msi/Nelsar.Axia-<version>-x64.msi` est le résultat produit, dont la version provient de
`Directory.Build.props`. La compilation s'arrête si la plateforme, la publication ou la console
incluse est manquante.

Ce que le paquet fait sur la machine est vérifié par `deploy/windows/test-install.ps1`, que le
workflow *Installers* exécute sur chaque pull request touchant l'API ou le programme d'installation :
installation avec paramètres, exécution du service en tant que `NT SERVICE\NelsarAxia`, réponse de
la console et de l'API, accès au fichier de configuration restreint à tout autre utilisateur, mise à
niveau conservant les clés, désinstallation conservant les données. Comme il installe un véritable
service, ne l'exécutez vous-même que sur une machine jetable.

Le fichier de configuration est écrit par l'API elle-même — `Nelsar.Axia.Api init-settings <path>
[Section:Key=value]…`, que le paquet exécute en tant qu'action personnalisée — si bien que ce qu'il
écrit est testé unitairement dans `SettingsFileTests` plutôt que dans WiX.

## Migrations de base de données

Le modèle — `AppDbContext` et les configurations sous `Persistence/Configurations` — est unique et
ignore sur quelle base de données il repose. Les migrations sont propres à chaque base de données,
car une migration est du SQL pour un moteur donné : `Nelsar.Axia.Migrations.PostgreSql/Migrations`
et `Nelsar.Axia.Migrations.Sqlite/Migrations`. `AxiaDatabase` sélectionne l'ensemble désigné par
`Database:Provider`, et l'API l'applique au démarrage.

Toute modification du modèle nécessite une migration **dans chacun des deux projets**, sous le même
nom. Chaque projet est son propre projet de démarrage, avec une `DesignTimeContextFactory` qui
connaît sa base de données, de sorte que rien n'a besoin d'être en cours d'exécution :

```bash
dotnet tool install -g dotnet-ef        # une seule fois
dotnet ef migrations add <Name> --project Nelsar.Axia.Migrations.PostgreSql --startup-project Nelsar.Axia.Migrations.PostgreSql
dotnet ef migrations add <Name> --project Nelsar.Axia.Migrations.Sqlite --startup-project Nelsar.Axia.Migrations.Sqlite
```

`EachDatabasesMigrations_DescribeTheModel` échoue lorsque l'un des deux ensembles est en retard sur
le modèle. Lisez ce qui a été généré : les deux diffèrent là où les moteurs diffèrent. Les
migrations de données écrites en SQL doivent être rédigées pour chacun.

Une migration qui modifie le comportement pour des bases de données existantes (comme l'ont fait
`RevokeAccidentalDefaultGrants` et `AddProviderSecurity`) nécessite une note de mise à niveau dans le
README.

### Ajouter une autre base de données

`DatabaseProvider` énumère les bases de données. Pour en ajouter une : son paquet de fournisseur
EF Core dans Infrastructure, une valeur dans l'énumération et un cas dans
`AxiaDatabase.UseAxiaDatabase`, un projet `Nelsar.Axia.Migrations.<Name>` créé comme les deux
autres avec sa propre `DesignTimeContextFactory`, référencé depuis l'API et copié dans le
`Dockerfile`, ainsi que sa migration initiale. Tout ce dont un moteur a besoin et qu'un autre ne
doit pas avoir va dans `AppDbContext.OnModelCreating`, derrière `Database.Is…()`, comme le font
l'horodatage d'audit SQLite et la conversion UTC de PostgreSQL. `copy-database` permet de migrer un
déploiement existant vers celle-ci.

## Ajouter des éléments

### Un point de terminaison

1. Un type requête/réponse dans `Contracts` s'il traverse la frontière.
2. Une commande ou une requête dans `Application/Features/<Area>`, `internal`, implémentant
   `IRequirePermission` (et `IAuditedCommand` pour une modification), avec un validateur
   FluentValidation.
3. Une méthode de module dans `Application/Modules`, et une action de contrôleur avec
   `[Authorize(Policy = Permissions.X)]`.
4. Des tests d'autorisation (refusé si non authentifié, refusé sans la permission, le refus ne la
   nomme pas), ainsi que des tests de comportement.
5. Le texte visible par l'utilisateur dans les ressources `.resx`, pour toutes les langues.
6. Le DTO dans `frontend/src/api/dto.ts` et une méthode dans `frontend/src/api/index.ts`.
7. Cette documentation : [api.md](api.md) et [features.md](features.md).

### Une permission

Ajoutez-la à `Domain/Authorization/Permissions.cs` (et à `All`), décidez de ses attributions par
défaut dans `DbInitializer.DefaultGrants`, et gardez à l'esprit que les bases de données existantes
ne reçoivent pas automatiquement les nouvelles attributions par défaut : cela nécessite une
migration ou une note de mise à niveau. Mettez à jour [access-control.md](access-control.md).

### Un paramètre de configuration

Une classe d'options avec un `SectionName`, une validation (`IValidateOptions`, `ValidateOnStart`)
qui nomme la clé et le correctif, le fichier `.example`, et [configuration.md](configuration.md).

### Une langue

Un fichier `frontend/src/lib/i18n/messages.<code>.ts` (typé par rapport à l'anglais, afin qu'une
clé manquante fasse échouer `tsc`) et trois fichiers `.resx` (`ApplicationMessages`, `ApiMessages`,
`DomainMessages`).

## Conventions

Celles qu'un test impose figurent dans
[CONTRIBUTING.md](https://github.com/Nelsar/Axia/blob/main/CONTRIBUTING.md#conventions-worth-knowing-before-you-write).
Les autres, en bref :

- Aucun texte destiné à l'utilisateur dans le code ; aucune logique qui compare du texte traduit.
- Commentaires et messages de commit en anglais ; les messages de commit expliquent pourquoi.
- Aucun vrai nom d'hôte, domaine, identifiant ou mot de passe où que ce soit dans le dépôt, les
  tests ou les commentaires. Utilisez `example.com` / `example.org`.
- CSS : propriétés logiques uniquement (`margin-inline-start`, et non `margin-left`), pour les
  langues s'écrivant de droite à gauche.
- Tout changement de comportement s'accompagne d'un test qui échoue sans lui.
