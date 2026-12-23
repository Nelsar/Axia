---
title: Programme d'installation Windows
parent: Français
nav_order: 3.5
lang: fr
description: >-
  Installation de Nelsar.Axia sous Windows à partir d'un MSI, en tant que service sans Docker :
  installations sans intervention, mises à niveau et déploiement via Intune, Configuration Manager
  ou une stratégie de groupe.
---

# Programme d'installation Windows

Nelsar.Axia en tant que service Windows, à partir d'un seul MSI : l'API et la console qu'elle sert,
sur un seul port, sans avoir à installer Docker, nginx ni le runtime .NET au préalable. Pour Windows
Server 2016 et versions ultérieures, ainsi que Windows 10 et 11.

Il s'installe comme l'attendent les catalogues de logiciels — de manière silencieuse, avec ses
paramètres passés en ligne de commande, et pouvant être mis à niveau sur place — afin de pouvoir
être déployé manuellement, par stratégie de groupe, Configuration Manager, Intune ou tout outil
exécutant `msiexec`.

## Téléchargement

Chaque [version](https://github.com/Nelsar/Axia/releases) contient deux paquets, compilés à partir
de son tag :

| Fichier | Pour |
| --- | --- |
| `Nelsar.Axia-x.y.z-x64.msi` | Intel et AMD 64 bits |
| `Nelsar.Axia-x.y.z-arm64.msi` | ARM 64 bits |

Les paquets ne sont pas encore signés ; SmartScreen affiche donc un avertissement lorsqu'un paquet
est ouvert depuis un navigateur, et une stratégie n'autorisant que les programmes d'installation
signés les refusera. En revanche, chacun embarque sa provenance de compilation (*build
provenance*) : une attestation, conservée par GitHub, certifiant que ce fichier a été compilé par
le workflow de ce dépôt à partir du tag de la version. Avec [GitHub CLI](https://cli.github.com/) :

```powershell
gh attestation verify Nelsar.Axia-x.y.z-x64.msi --repo Nelsar/Axia
```

### Via Chocolatey

[`deploy/chocolatey`](https://github.com/Nelsar/Axia/tree/main/deploy/chocolatey) contient un paquet
[Chocolatey](https://chocolatey.org/), `nelsar-axia`, pour Intel et AMD 64 bits. Il télécharge le
MSI x64 correspondant à sa version depuis la page des versions, le refuse si son empreinte SHA-256
ne correspond pas, et l'installe en mode [sans intervention](#sans-intervention). Les paramètres du
paquet correspondent aux propriétés du MSI :

| Paramètre | Propriété |
| --- | --- |
| `/Port:` | `PORT` |
| `/LdapServer:` | `LDAP_SERVER` |
| `/LdapBaseDn:` | `LDAP_BASEDN` |
| `/LdapUsername:` | `LDAP_USERNAME` |
| `/AdminGroup:` | `ADMIN_GROUP` |
| `/DatabaseProvider:` | `DATABASE_PROVIDER` |
| `/StartService` | `START_SERVICE=1` |

En attendant qu'il soit publié sur le dépôt communautaire Chocolatey, compilez-le depuis un clone du
dépôt, dans un terminal PowerShell avec élévation de privilèges :

```powershell
cd deploy\chocolatey
choco pack
choco install nelsar-axia --source . -y --params "'/LdapServer:dc01.corp.example.com /LdapBaseDn:DC=corp,DC=example,DC=com /StartService'"
```

Comme avec le MSI, le mot de passe de liaison n'est pas un paramètre :
[terminez la configuration](#terminer-la-configuration) ensuite. `choco upgrade` installe le nouveau
MSI par-dessus l'ancien, et `choco uninstall nelsar-axia` le supprime de la même façon qu'une
[désinstallation](#désinstallation).

## Emplacement des fichiers

| Emplacement | Contenu | Lors d'une mise à niveau | Lors d'une désinstallation |
| --- | --- | --- | --- |
| `%ProgramFiles%\Nelsar.Axia\` | L'API, le runtime .NET qu'elle embarque, la console dans `wwwroot\` | remplacé | supprimé |
| `%ProgramData%\Nelsar.Axia\appsettings.json` | Tous les paramètres, y compris les clés de signature et de chiffrement | conservé | **conservé** |
| `%ProgramData%\Nelsar.Axia\nelsar-axia.db` | La base de données SQLite, lorsque SQLite est utilisé | conservé | **conservé** |
| `%ProgramData%\Nelsar.Axia\logs\` | Journaux JSON rotatifs | conservé | **conservé** |
| Service `NelsarAxia` ("Nelsar.Axia") | Démarre automatiquement, redémarre en cas d'échec | remplacé | supprimé |

Le service s'exécute sous son propre compte virtuel, `NT SERVICE\NelsarAxia`, et non sous
`LocalSystem`. Il peut écrire dans `%ProgramData%\Nelsar.Axia\` et nulle part ailleurs. Ce dossier
est fermé à tout le monde sauf à SYSTEM, aux administrateurs et au service : `appsettings.json`
contient les clés qui signent chaque session et déchiffrent chaque mot de passe de liaison
enregistré.

Le service est démarré avec `--SettingsFile "%ProgramData%\Nelsar.Axia\appsettings.json"`. Les
variables d'environnement continuent de prévaloir sur le fichier, comme décrit dans
[Configuration](configuration.md#how-configuration-is-read).

## Installation

### Mode interactif

Exécutez le MSI et confirmez l'invite d'élévation de privilèges. Il n'y a pas d'assistant : il
s'installe, crée `appsettings.json` avec de nouvelles clés et laisse le service **arrêté**, car
aucun annuaire n'est encore configuré. [Terminez ensuite la configuration](#terminer-la-configuration).

### Sans intervention

```powershell
msiexec /i Nelsar.Axia-x.y.z-x64.msi /qn /l*v axia-install.log `
  LDAP_SERVER=dc01.corp.example.com `
  LDAP_BASEDN="DC=corp,DC=example,DC=com" `
  LDAP_USERNAME=svc-axia@corp.example.com `
  ADMIN_GROUP="CN=Axia-Admins,OU=Groups,DC=corp,DC=example,DC=com"
```

| Propriété | Écrit dans | Valeur par défaut |
| --- | --- | --- |
| `PORT` | `Urls` = `http://+:PORT` | `8080` |
| `LDAP_SERVER` | `Ldap:Server` | — |
| `LDAP_BASEDN` | `Ldap:BaseDn` | — |
| `LDAP_USERNAME` | `Ldap:AdminUsername` | — |
| `ADMIN_GROUP` | `RoleMappings:GroupDns:Admin` | — |
| `DATABASE_PROVIDER` | `Database:Provider` (`Sqlite` ou `PostgreSql`) | `Sqlite` |
| `START_SERVICE` | `1` démarre le service à la fin de l'installation | non démarré |

Une propriété qui n'est pas fournie ne modifie rien ; ainsi, exécuter de nouveau le même paquet, ou
un paquet plus récent, sans propriétés conserve les paramètres tels quels. Une propriété fournie
remplace le paramètre.

**Aucun secret ne doit figurer sur la ligne de commande.** msiexec écrit sa ligne de commande dans
son journal, et ce journal est lisible par davantage de personnes que le fichier de paramètres. Le
mot de passe de liaison, ainsi qu'une chaîne de connexion PostgreSQL, doivent être ajoutés ensuite
dans `appsettings.json` — voir la section suivante.

Les codes de sortie sont les codes standard : `0` succès, `3010` succès avec redémarrage nécessaire
(non attendu), `1603` échec — le journal `/l*v` en indique la raison.

### Terminer la configuration

Ouvrez `%ProgramData%\Nelsar.Axia\appsettings.json` dans un éditeur lancé en tant
qu'administrateur et ajoutez ce que les propriétés n'ont pas couvert — au minimum le mot de passe
de liaison :

```json
{
  "Ldap": {
    "Server": "dc01.corp.example.com",
    "BaseDn": "DC=corp,DC=example,DC=com",
    "AdminUsername": "svc-axia@corp.example.com",
    "AdminPassword": "…"
  }
}
```

Chaque paramètre de la [référence de configuration](configuration.md) peut figurer dans ce fichier.
Il est préférable de ne pas toucher aux clés écrites par le programme d'installation — `Jwt:Key`,
`Encryption:Key`, les chemins de la base de données et des journaux, `Urls` — voir
[Éléments à ne pas modifier](#éléments-à-ne-pas-modifier). Démarrez ensuite le service :

```powershell
Start-Service NelsarAxia
```

et ouvrez `http://<server>:8080/`. S'il ne répond pas, le fichier le plus récent dans
`%ProgramData%\Nelsar.Axia\logs\` en indique la raison ; la plupart des refus de démarrage sont
répertoriés dans [Configuration → Ce qui bloque le démarrage](configuration.md#what-stops-startup).

Le programme d'installation n'ouvre pas le Pare-feu Windows. Pour accéder à la console depuis
d'autres machines :

```powershell
New-NetFirewallRule -DisplayName "Nelsar.Axia" -Direction Inbound -Protocol TCP -LocalPort 8080 -Action Allow
```

### HTTPS

Le service communique en HTTP en clair. Placez-le derrière un proxy inverse assurant la terminaison
TLS — IIS avec Application Request Routing, nginx, un répartiteur de charge — et indiquez le proxy
dans `ReverseProxy:KnownProxies`, comme décrit dans [Déploiement en production](production.md). Ou
fournissez à Kestrel son propre certificat à l'aide d'une section `Kestrel:Endpoints` dans le
fichier de paramètres et définissez `Https:RedirectToHttps`.

## Mise à niveau

Installez le nouveau MSI par-dessus l'ancien, de la même manière. Le service est arrêté, les
binaires sont remplacés, `appsettings.json` est mis à jour — tout élément manquant est ajouté, rien
de ce qui est déjà présent n'est modifié — puis le service est redémarré. Les migrations de base de
données s'exécutent au démarrage.

Lisez d'abord le [journal des modifications](https://github.com/Nelsar/Axia/blob/main/CHANGELOG.md) :
avant la version 1.0, une version mineure peut nécessiter la modification d'un paramètre, et son
entrée indique lequel. L'installation d'une version plus ancienne par-dessus une version plus
récente est refusée.

## Désinstallation

Depuis *Applications* / *Programmes et fonctionnalités*, ou :

```powershell
msiexec /x Nelsar.Axia-x.y.z-x64.msi /qn
```

Le service et `%ProgramFiles%\Nelsar.Axia\` sont supprimés. **`%ProgramData%\Nelsar.Axia\` reste en
place** — les clés, la base de données et sa piste d'audit ne doivent pas être détruites par une
désinstallation. Une réinstallation les réutilise automatiquement. Pour les supprimer également,
effacez le dossier manuellement une fois que vous êtes sûr de votre choix.

## Déploiement via un catalogue de logiciels

| | |
| --- | --- |
| Commande d'installation | `msiexec /i Nelsar.Axia-x.y.z-x64.msi /qn` et les [propriétés](#sans-intervention) |
| Commande de désinstallation | `msiexec /x {ProductCode} /qn` |
| Détection | Le code produit du MSI, ou l'`UpgradeCode` `{79655DA3-9C1A-4CDE-B8EC-50CA96C5DEF3}` avec une version — le code produit change à chaque version, le code de mise à niveau ne change jamais |
| Contexte d'installation | Système (par machine) ; nécessite des droits d'administrateur |
| Redémarrage | Aucun |

**Stratégie de groupe** attribue un MSI sans propriétés. Le service est installé à l'état arrêté,
avec une configuration vide ; mettez en place `appsettings.json` à l'aide d'un élément de fichier
des Préférences de stratégie de groupe ou d'un script de démarrage et démarrez le service, ou
déployez via un outil qui transmet des propriétés.

**Intune** : ajoutez le MSI en tant qu'*Application métier*, avec les propriétés dans les arguments
de ligne de commande. Intune le détecte par son code produit.

**Configuration Manager** : un type de déploiement *Windows Installer (fichier \*.msi)*, avec la
commande d'installation ci-dessus.

## Éléments à ne pas modifier

- **`Encryption:Key`.** Elle déchiffre les mots de passe de liaison de chaque annuaire ajouté via
  la console. Si elle est modifiée ou perdue, chacun doit être saisi de nouveau. Sauvegardez-la
  avec la base de données.
- **`Jwt:Key`.** La modifier est sans gravité — tout le monde est déconnecté — mais il n'y a
  aucune raison de le faire.
- **Le compte de service.** Le dossier des paramètres est ouvert à `NT SERVICE\NelsarAxia` par son
  SID ; un service exécuté sous tout autre compte ne peut pas lire ses propres paramètres.

## Compilation du MSI

Voir [Développement → Le programme d'installation Windows](development.md#le-programme-dinstallation-windows).
