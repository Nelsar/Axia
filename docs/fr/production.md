---
title: Déploiement en production
parent: Français
nav_order: 5
lang: fr
description: >-
  Déployer Nelsar.Axia pour de vrais utilisateurs : image de conteneur, secrets, proxy inverse et TLS,
  compte de liaison, persistance, mises à niveau et liste de contrôle.
---

# Déploiement en production

Comment exécuter Nelsar.Axia pour de vrais utilisateurs. Lisez d'abord
[SECURITY.md](https://github.com/Nelsar/Axia/blob/main/SECURITY.md), en particulier les limitations
connues : cette instance détient des identifiants capables de modifier votre annuaire.

## Architecture d'un déploiement

```
            HTTPS                         HTTP (privé)                  LDAPS
 navigateur ──────► proxy inverse ──┬──► console (nginx, statique)
                    (TLS, :443)     └──► API (:8080) ──────────────────────────► annuaire
                                              │
                                              ├──► PostgreSQL (TLS)
                                              └──  /app/logs
```

- **Une seule instance de l'API.** Les tâches en masse, les compteurs de limitation de débit et les
  décomptes d'échecs de connexion sont conservés en mémoire dans le processus ; une seconde instance
  maintiendrait donc ses propres compteurs. Exécutez-en une seule, avec une politique de
  redémarrage plutôt que des réplicas. La base de données n'est plus ce qui empêche d'en exécuter
  davantage.
- **PostgreSQL** pour l'état propre de l'API. SQLite fonctionne toujours pour une petite instance
  unique ; voir [Configuration](configuration.md#database-and-connectionstrings).
- **Console et API sur une même origine** (`https://axia.example.com/` et `…/api/`), afin que le
  navigateur n'ait pas besoin de CORS. C'est ainsi que le nginx du démarrage rapide est construit,
  et c'est la configuration la plus simple à maîtriser.
- **TLS au niveau du proxy**, HTTP en clair à l'intérieur, le proxy étant déclaré dans
  `ReverseProxy:KnownProxies`.
- **LDAPS vers l'annuaire**, avec vérification de son certificat.

## Images

Chaque version publie les deux images sur GitHub Container Registry, pour `linux/amd64` et
`linux/arm64`, construites à partir du tag de la version. La version la plus récente se trouve sur
la [page des versions](https://github.com/Nelsar/Axia/releases).

```bash
docker pull ghcr.io/nelsar/axia-api:x.y.z
docker pull ghcr.io/nelsar/axia-console:x.y.z
```

Les mêmes images sont disponibles sur Docker Hub sous les noms `nelsar/axia-api` et
`nelsar/axia-console`, avec les mêmes tags ; l'un ou l'autre registre convient.

| Tag | Pointe vers |
| --- | --- |
| `x.y.z` | cette version précise, toujours. Épinglez celle-ci — ou le digest — en production. |
| `x.y` | la version corrective la plus récente de `x.y`. |
| `latest` | la version la plus récente. |

Une fois épinglée, une mise à niveau n'intervient que lorsque vous la décidez, après avoir lu le
[journal des modifications](https://github.com/Nelsar/Axia/blob/main/CHANGELOG.md) : avant la
version 1.0, une version mineure peut nécessiter une action lors de la mise à niveau, et son entrée
indique laquelle. Chaque image embarque sa provenance de build et un SBOM ;
`docker buildx imagetools inspect ghcr.io/nelsar/axia-api:x.y.z` permet de les consulter.

Pour les construire vous-même, à partir d'un commit que vous avez relu — les deux fichiers
Dockerfile se trouvent dans le dépôt :

```bash
docker build -t nelsar-axia-api:$(git rev-parse --short HEAD) .
docker build -t nelsar-axia-console:$(git rev-parse --short HEAD) frontend
```

| Image | Base | Port d'écoute | Notes |
| --- | --- | --- | --- |
| API | `mcr.microsoft.com/dotnet/aspnet:10.0` | `8080` | `ASPNETCORE_ENVIRONMENT` vaut Production par défaut. Aucun `appsettings.json` à l'intérieur ; configurez par variables d'environnement ou fichier monté. |
| Console | `nginxinc/nginx-unprivileged:1.27-alpine` | `8080` | Construite avec `VITE_API_SAME_ORIGIN=true` : elle appelle l'API sur sa propre origine. Son fichier [`nginx.conf`](https://github.com/Nelsar/Axia/blob/main/frontend/nginx.conf) relaie `/api/` vers `http://api:8080` — sur le réseau de la console, l'API doit donc répondre au nom `api`, sinon vous devez monter votre propre `nginx.conf` sur `/etc/nginx/conf.d/default.conf` — et envoie un en-tête `Content-Security-Policy` n'autorisant rien d'autre que sa propre origine (aucun script en ligne, ni script, style, police ou API provenant d'ailleurs), `X-Frame-Options: DENY`, `X-Content-Type-Options`, `Referrer-Policy`, `Cross-Origin-Opener-Policy`, `Permissions-Policy` et `Strict-Transport-Security` (effectif dès que TLS est terminé en amont). |

Si la console est servie depuis une origine différente de celle de l'API, construisez-la sans
`VITE_API_SAME_ORIGIN` (elle pointe alors par défaut vers `http://localhost:5063`, modifiable sur
l'écran de connexion) et listez son origine dans `Cors:AllowedOrigins`.

## Configuration

Un environnement de production minimal pour l'API :

```bash
ASPNETCORE_ENVIRONMENT=Production

# secrets : depuis votre gestionnaire de secrets, jamais depuis un fichier dans l'image
Jwt__Key=…                      # openssl rand -base64 48
Encryption__Key=…               # openssl rand -base64 32 ; conservez-la, voir ci-dessous
Ldap__AdminPassword=…
ConnectionStrings__DefaultConnection="Host=db.internal;Database=nelsar_axia;Username=nelsar_axia;Password=…;SSL Mode=VerifyFull"

Database__Provider=PostgreSql

Ldap__Server=dc01.corp.example.com
Ldap__BaseDn=DC=corp,DC=example,DC=com
Ldap__AdminUsername=svc-axia@corp.example.com
# Ldap__Security=Ldaps          (par défaut)
Ldap__TrustedCaCertificatePath=/run/secrets/corp-ca.pem   # si la CA n'est pas dans le magasin de confiance de l'image

RoleMappings__GroupDns__Admin=CN=Axia-Admins,OU=Groups,DC=corp,DC=example,DC=com
RoleMappings__GroupDns__UserEditor=CN=Axia-Helpdesk,OU=Groups,DC=corp,DC=example,DC=com

Observability__File__Path=/app/logs/axia-.json

ReverseProxy__KnownProxies__0=10.0.0.7
Jwt__Issuer=axia.example.com
Jwt__Audience=axia.example.com
```

Tout est détaillé dans la [référence de configuration](configuration.md).

### Secrets

| Secret | Notes |
| --- | --- |
| `Jwt:Key` | Quiconque la détient peut forger un jeton pour n'importe quel compte. La renouveler déconnecte tout le monde, ce qui est sans danger. |
| `Encryption:Key` | Chiffre les mots de passe de liaison des annuaires stockés en base de données. **La perdre ou la modifier rend illisible chaque mot de passe de liaison enregistré** ; il faut alors ressaisir le mot de passe de chaque annuaire. Sauvegardez-la avec la base de données. |
| `Ldap:AdminPassword` | Le compte de liaison. Voir ci-dessous. |
| Le mot de passe de la base de données, dans `ConnectionStrings:DefaultConnection` | Quiconque le détient peut réécrire les correspondances de rôles et les permissions, ainsi que le journal d'audit. |
| Mots de passe de liaison des autres annuaires | Saisis via l'API ou la console ; stockés chiffrés. |

Utilisez le mécanisme de gestion des secrets de votre plateforme (secrets Docker/Kubernetes, ou un
agent Vault écrivant des variables d'environnement). Le démarrage rapide montre une approche : un
conteneur `init` écrit les clés dans un volume, et le point d'entrée les charge juste avant le
démarrage, de sorte qu'elles n'apparaissent jamais dans `docker inspect`.

L'API refuse de démarrer si une clé est manquante, trop courte ou correspond à une valeur d'exemple.

### Persistance

| Emplacement | Contient | En cas de perte |
| --- | --- | --- |
| La base de données | annuaires, correspondances de rôles, permissions des rôles, limites de débit, journal d'audit | les paramètres reviennent aux valeurs par défaut de la configuration ; **le journal d'audit est perdu** |
| `/app/logs` dans le conteneur (via `Observability:File:Path`) | journaux JSON rotatifs | les journaux sont perdus (sauf s'ils sont collectés ailleurs) |

Sauvegardez la base de données comme décrit dans [Exploitation](operations.md#backup-and-restore).
Montez le répertoire des journaux en tant que volume ; l'image ne le déclare pas. Avec SQLite, le
fichier de base de données a également besoin d'un volume — `/data` est prévu à cet effet.

L'API s'exécute sous l'utilisateur non privilégié des images .NET, d'UID **1654**, et non en tant
que root. Un volume nommé sur l'un ou l'autre chemin lui appartient dès sa création. Un répertoire
hôte, ou un volume créé par une version qui s'exécutait en tant que root, doit d'abord lui être
attribué :

```bash
sudo chown -R 1654 /srv/nelsar-axia/data /srv/nelsar-axia/logs
```

Le conteneur `init` du démarrage rapide effectue cette opération pour ses propres volumes à chaque
démarrage.

## Proxy inverse et TLS

N'importe quel proxy convient. Les règles à respecter :

1. Terminez TLS au niveau du proxy ; laissez `Https:RedirectToHttps` désactivé.
2. Transmettez `X-Forwarded-For` et `X-Forwarded-Proto`, et listez l'adresse du proxy dans
   `ReverseProxy:KnownProxies` (ou son réseau dans `KnownNetworks`). Sinon, tous les utilisateurs
   partagent le même quota de limitation de débit et le journal d'audit enregistre l'adresse du
   proxy.
3. Relayez `/api/` vers l'API et tout le reste vers la console (ou servez directement les fichiers
   statiques de la console).

nginx devant les deux conteneurs :

```nginx
server {
    listen 443 ssl http2;
    server_name axia.example.com;
    ssl_certificate     /etc/ssl/axia.crt;
    ssl_certificate_key /etc/ssl/axia.key;

    location /api/ {
        proxy_pass http://axia-api:8080;
        proxy_set_header Host $host;
        proxy_set_header X-Forwarded-For $proxy_add_x_forwarded_for;
        proxy_set_header X-Forwarded-Proto $scheme;
    }
    location / {
        proxy_pass http://axia-console:8080;
    }
}
```

L'API envoie HSTS en dehors de l'environnement Development. Swagger est désactivé en dehors de
Development.

Si l'API doit elle-même porter le certificat (sans proxy), configurez Kestrel
(`ASPNETCORE_URLS=https://+:8443` et un certificat) et définissez `Https:RedirectToHttps=true`.

## Le compte de liaison

Chaque opération est exécutée avec `Ldap:AdminUsername`. Ses droits dans l'annuaire constituent le
plafond de ce que l'application peut faire, pour quiconque l'utilise ; ne lui accordez donc **que ce
dont l'instance a besoin**. Jamais Domain Admin, jamais le DN racine d'OpenLDAP.

### Active Directory

Un compte de service dédié (par ex. `svc-axia`), non interactif, doté d'un long mot de passe
aléatoire. Déléguez les droits sur les UO que l'application gère (*Délégation de contrôle* dans
ADUC, ou `dsacls`), en ne choisissant que ce que vous utilisez :

| Fonctionnalité | Délégation sur les UO gérées |
| --- | --- |
| Tout lire | la lecture par défaut de *Utilisateurs authentifiés* suffit |
| Modifier les utilisateurs | Écriture sur `displayName`, `mail` sur les objets utilisateur |
| Réinitialiser les mots de passe | *Réinitialiser le mot de passe* sur les objets utilisateur |
| Créer / supprimer des utilisateurs | Créer/Supprimer des objets *Utilisateur* (et *inetOrgPerson*) |
| Groupes | Écriture sur `member`, `description` ; Créer/Supprimer des objets *Groupe* |
| Unités d'organisation | Créer/Supprimer des objets *organizationalUnit* |
| Ordinateurs | Créer/Supprimer des objets *Ordinateur* ; Écriture sur `userAccountControl`, `description`, `dNSHostName` |
| Déplacement d'entrées | Supprimer dans l'UO source et Créer dans l'UO cible |

Les comptes protégés (`adminCount=1`) relèvent d'AdminSDHolder, qui outrepasse la délégation ;
l'application refuse d'y toucher sauf si l'appelant dispose de toutes les permissions ici, et même
dans ce cas le compte de liaison doit posséder des droits explicites sur eux.

Le compte doit pouvoir lire le root DSE (il le peut par défaut) : l'application le consulte pour
choisir comment définir les mots de passe.

### OpenLDAP

Une entrée dédiée, par ex. `cn=axia,ou=services,dc=example,dc=org`, et des ACL ne lui accordant un
accès en écriture que là où c'est nécessaire, par exemple :

```
olcAccess: to dn.subtree="ou=people,dc=example,dc=org"
  by dn.exact="cn=axia,ou=services,dc=example,dc=org" write
  by self read
  by users read
  by * none
olcAccess: to dn.subtree="ou=groups,dc=example,dc=org"
  by dn.exact="cn=axia,ou=services,dc=example,dc=org" write
  by users read
  by * none
```

Plus un accès `auth` sur `userPassword` pour les connexions anonymes (authentification) et
l'opération étendue Password Modify (activée par défaut). Tenez compte de la limite de taille du
serveur pour ce compte (`olcLimits: dn.exact="cn=axia,…" size.prtotal=unlimited`) si votre
annuaire contient plus d'entrées que la limite par défaut.

Ajoutez les groupes qui confèrent le statut d'administrateur à
`DirectoryProtection:ProtectedGroups`.

## Gérer plusieurs annuaires

Ajoutez des annuaires via la console (*Fournisseurs LDAP*) ou `POST /api/v1/providers`. Chacun
dispose de son propre compte de liaison et de son mot de passe (stocké chiffré), ainsi que de son
propre paramètre de sécurité. Utilisez LDAPS pour chacun d'eux. Les correspondances de rôles peuvent
être restreintes à un annuaire. Voir [Annuaires](directories.md#several-directories).

## Mise à niveau

1. Lisez les notes de mise à niveau dans le [README](https://github.com/Nelsar/Axia#readme) pour
   tout ce qui sépare votre version de la nouvelle. Certaines mises à niveau exigent un paramètre
   avant que la nouvelle version ne démarre (par exemple `RoleMappings:GroupDns:Admin`).
2. **Sauvegardez la base de données** (voir [Exploitation](operations.md#backup-and-restore)).
3. Déployez la nouvelle image. Les migrations sont appliquées automatiquement au démarrage, sous
   verrou, avant que l'API n'accepte des requêtes.
4. Surveillez les journaux de démarrage. Un refus indique le paramètre à modifier.

Il n'existe pas de retour arrière pour la base de données autre que la restauration de la
sauvegarde.

## Liste de contrôle

Avant d'ouvrir l'accès aux utilisateurs :

- [ ] Compilé à partir d'un commit relu ; `dotnet test` passe.
- [ ] `ASPNETCORE_ENVIRONMENT=Production` (pas de Swagger, HSTS activé).
- [ ] `Jwt:Key` et `Encryption:Key` générées, stockées en tant que secrets, `Encryption:Key` sauvegardée.
- [ ] `Jwt:Issuer`/`Audience` nomment ce déploiement ; `Jwt:ExpiresInMinutes` aussi court que tolérable.
- [ ] Chaque annuaire utilise `Ldaps` ou `StartTls`, avec des certificats vérifiables.
- [ ] Le compte de liaison est un compte dédié à moindre privilège, jamais un Domain Admin ni un DN racine.
- [ ] `RoleMappings:GroupDns:Admin` désigne un petit groupe réel, par DN.
- [ ] Sur OpenLDAP, `DirectoryProtection:ProtectedGroups` liste les groupes d'administrateurs.
- [ ] `Auth:AllowSelfRegistration` vaut `false`.
- [ ] `Cors` est vide (même origine) ou liste exactement l'origine de la console ; `AllowAnyOrigin` vaut `false`.
- [ ] TLS au niveau du proxy ; `ReverseProxy:KnownProxies` le mentionne.
- [ ] `Database:Provider` vaut `PostgreSql`, sur TLS (`SSL Mode=VerifyFull`) lorsque le serveur est sur un autre hôte ; sauvegardes de la base planifiées, `Encryption:Key` conservée avec elles.
- [ ] Le répertoire des journaux est un volume.
- [ ] Les journaux parviennent là où quelqu'un les consulte (fichier + collecteur).
- [ ] Limites de débit vérifiées (`/api/v1/rate-limit-settings`).
- [ ] La liste *hors périmètre* du README et les limitations connues de SECURITY.md lues et acceptées :
      pas de révocation de jeton, pas de vérification de révocation sur les certificats d'annuaire, instance unique.
