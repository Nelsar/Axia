---
title: Annuaire de test local
parent: Français
nav_order: 4
lang: fr
description: "Un OpenLDAP de développement structuré comme un domaine Active Directory, avec ~1 500 comptes, ~2 000 ordinateurs et ~110 groupes, pour essayer Nelsar.Axia sur votre machine."
---

# Annuaire de test local

[`deploy/dev`](https://github.com/Nelsar/Axia/tree/main/deploy/dev) est un OpenLDAP pour le
développement et les tests manuels. Il contient suffisamment de données pour que les listes, la
pagination et la recherche se comportent comme face à un vrai domaine, et sa structure imite celle
d'Active Directory là où cela importe pour l'application.

Ce n'est **pas** l'annuaire du démarrage rapide. Le démarrage rapide exécute tout dans Docker et
accède à son annuaire en LDAPS à l'intérieur du réseau Docker. Celui-ci est publié sur votre
machine afin qu'une API exécutée depuis l'IDE ou via `dotnet run` puisse l'atteindre.

## Démarrer, arrêter, réinitialiser

```bash
docker compose -f deploy/dev/docker-compose.ldap.yml up -d --wait     # démarrer (le premier démarrage charge les données, ~40 s)
docker compose -f deploy/dev/docker-compose.ldap.yml down             # arrêter, conserver les données
docker compose -f deploy/dev/docker-compose.ldap.yml down -v          # arrêter et tout supprimer
```

Sous Linux, si vous n'êtes pas membre du groupe `docker`, préfixez chaque commande avec `sudo`.

Les données ne sont chargées qu'au **premier démarrage d'un annuaire vide**. Pour prendre en compte
une modification de l'un des fichiers LDIF, exécutez `down -v` puis redémarrez.

| | |
| --- | --- |
| Adresse | `ldap://127.0.0.1:389`, LDAP en clair, sans TLS |
| DN de base | `dc=example,dc=org` |
| Administrateur d'annuaire | `cn=admin,dc=example,dc=org` / `adminpassword` |
| Administrateur de configuration (`cn=config`) | `cn=admin,cn=config` / `config` (valeur par défaut de l'image) |
| Mot de passe de chaque compte | `Axia-Demo-1` |

TLS est désactivé volontairement. Le certificat du démarrage rapide nomme l'hôte `openldap`, nom
sous lequel un processus hors Docker ne l'atteint pas, et la vérification de certificat dans l'API
ne peut pas être assouplie. Configurez l'API avec `Ldap:Security=None` pour cet annuaire ; voir
[Installation, option 3](installation.md#path-3-from-source-against-the-local-test-directory).

Le même fichier démarre un PostgreSQL pour l'état propre de l'API, vers lequel la configuration
d'exemple Development pointe déjà :

| | |
| --- | --- |
| Adresse | `127.0.0.1:5432` |
| Base de données, utilisateur | `nelsar_axia` / `nelsar_axia` |
| Mot de passe | `nelsar-axia-dev` |

`up -d --wait postgres` le démarre seul, pour une API pointant vers un annuaire qui vous est propre.
`down -v` supprime ses données en même temps que celles de l'annuaire.

## Contenu de l'annuaire

Les fichiers sont chargés par ordre alphabétique de nom :

| Fichier | Chargé sous | Contenu |
| --- | --- | --- |
| [`ad-schema.ldif`](https://github.com/Nelsar/Axia/blob/main/deploy/dev/ad-schema.ldif) | `40-ad-schema` | Classes `user`, `computer` et `group` d'AD et les attributs utilisés par l'API (`sAMAccountName`, `userPrincipalName`, `userAccountControl`, `dNSHostName`, `operatingSystem`, `operatingSystemVersion`, `groupType`, `managedBy`, `adminCount`, `lastLogonTimestamp`, …), avec les propres OID d'AD. |
| [`ad-memberof.ldif`](https://github.com/Nelsar/Axia/blob/main/deploy/dev/ad-memberof.ldif) | `45-ad-memberof` | Pointe l'overlay `memberOf` sur `group`/`member`, comme AD le maintient. |
| [`../quickstart/bootstrap.ldif`](https://github.com/Nelsar/Axia/blob/main/deploy/quickstart/bootstrap.ldif) | `50-demo` | Les comptes de démonstration et groupes de rôles du démarrage rapide. |
| [`test-data.ldif`](https://github.com/Nelsar/Axia/blob/main/deploy/dev/test-data.ldif) | `60-test` | Un compte et un groupe UserDeleter, davantage d'unités et les formes de groupes lues par l'API : `groupOfNames`, `groupOfUniqueNames`, `posixGroup`, un groupe imbriqué. |
| [`bulk-users.ldif`](https://github.com/Nelsar/Axia/blob/main/deploy/dev/bulk-users.ldif) | `70-bulk` | 300 comptes de style OpenLDAP (`inetOrgPerson`) dans `ou=staff`, avec un groupe par service. |
| [`ad-data.ldif`](https://github.com/Nelsar/Axia/blob/main/deploy/dev/ad-data.ldif) | `80-ad-data` | Un domaine structuré comme AD sous `ou=Corp`. Voir ci-dessous. |

Totaux après un démarrage vierge : environ 1 525 comptes, 2 056 comptes d'ordinateur, 20 imprimantes,
110 groupes et 74 unités d'organisation.

### Comptes qui se connectent avec un rôle

| Identifiant | Rôle | Groupe |
| --- | --- | --- |
| `admin.demo` | Admin | `cn=axia-admins,ou=groups,dc=example,dc=org` (protégé) |
| `creator.demo` | UserCreator | `cn=axia-creators,ou=groups,…` (`groupOfUniqueNames`) |
| `editor.demo` | UserEditor | `cn=axia-editors,ou=groups,…` |
| `deleter.demo` | UserDeleter | `cn=axia-deleters,ou=groups,…` |
| `user.demo` | User | aucun |

Tous les autres comptes se connectent en tant que `User`.

### Le domaine structuré comme AD (`ou=Corp`)

```
ou=Corp,dc=example,dc=org
├── ou=Users
│   └── ou=Almaty | Astana | Shymkent | Karaganda
│       └── ou=IT | Finance | Sales | HR | Marketing | Support | Logistics | Legal | Management
├── ou=Disabled Users          anciens employés, userAccountControl 514
├── ou=Service Accounts        comptes adm.* (adminCount=1) et svc.*
├── ou=Computers
│   ├── ou=Workstations
│   │   └── ou=Almaty | Astana | Shymkent | Karaganda     ALA-WS-00001, ALA-NB-00002, …
│   ├── ou=Servers
│   │   └── ou=Domain Controllers | File | Database | Web | Application | Remote Desktop
│   └── ou=Printers            entrées device (RFC 4519), pas des ordinateurs AD
└── ou=Groups
    ├── ou=Security            DL-VPN-Users, DL-Share-*-RW/RO, GG-Workstations-*, GG-Servers, …
    ├── ou=Distribution        All Staff, Managers, Sales Team, … (avec mail)
    ├── ou=Departments         GG-<dept>-<office>, GG-<dept> (imbriqué), GG-Office-*
    ├── cn=Domain Admins       adminCount=1
    ├── cn=Enterprise Admins   adminCount=1
    ├── cn=Server Operators    adminCount=1
    ├── cn=Domain Users        tous les comptes activés
    └── cn=Domain Computers    tous les comptes d'ordinateur
```

**Les comptes** portent `cn` comme nom d'affichage (comme dans AD), `sAMAccountName`
(`first.last`, 20 caractères maximum), `userPrincipalName` et `mail` (`first.last@example.org`),
`title`, `department`, `company`, `employeeID`, `l`, `telephoneNumber`, `mobile`, `manager` et
`lastLogonTimestamp`. Environ 4 % sont désactivés (`userAccountControl` 514) et se trouvent dans
`ou=Disabled Users`.

**Les ordinateurs** portent `sAMAccountName` suivi d'un `$` final, `dNSHostName`,
`operatingSystem` et `operatingSystemVersion` (Windows 10/11, Windows Server 2019/2022, Ubuntu,
RHEL, macOS), `userAccountControl` (4096 poste de travail, 8192 contrôleur de domaine, +2
lorsqu'il est désactivé, environ 6 % le sont), `managedBy` (le propriétaire), `location` et
`lastLogonTimestamp`.

**Les groupes** sont des objets AD `group` avec `sAMAccountName` et `groupType` (global, local de
domaine ou universel ; sécurité ou distribution), certains avec `managedBy` ou `mail`. Ils
incluent des groupes imbriqués (`GG-<dept>` contient les groupes de bureau ; `All Staff` contient
les groupes de service) et un groupe vide, `DL-Empty-Legacy`.

N'importe lequel de ces comptes peut se connecter par `sAMAccountName`, `userPrincipalName` ou
`mail`, à condition que `Ldap:UserSearchFilter` inclue ces attributs (le filtre par défaut le fait).

### Différences par rapport à un véritable Active Directory

L'objectif est de faire travailler l'application, pas d'émuler AD. Points qui se comportent
différemment :

- **`userAccountControl` n'est pas appliqué par l'annuaire.** OpenLDAP stocke l'indicateur mais
  n'agit pas dessus, de sorte qu'un compte désactivé parvient toujours à s'authentifier (*bind*).
  L'application lit l'indicateur elle-même, donc le compte est tout de même refusé (`401`) et perd
  toute session ouverte ; Active Directory refuse l'authentification (*bind*) en amont.
- **Les ordinateurs portent `sn`.** La classe `person` d'OpenLDAP l'exige, celle d'AD non. Pour
  cette raison, **la création d'un ordinateur via l'API échoue face à cet annuaire** (`502`, « The
  directory rejected the creation of the entry ») : l'API écrit le jeu d'attributs d'AD, qui ne
  comporte pas `sn`. Le listage, la modification, l'activation, la désactivation, le déplacement et
  la suppression d'ordinateurs fonctionnent tous.
- **`memberOf` ne suit que `group`/`member`.** L'overlay ne peut suivre qu'une seule classe.
  `memberOf` est donc absent pour les groupes `groupOfUniqueNames` (`axia-creators`, `it-staff`).
  L'API lit également l'appartenance depuis les groupes eux-mêmes, les rôles ne sont donc pas
  affectés.
- **Les mots de passe sont stockés dans `userPassword`**, définis via l'opération LDAP Password
  Modify. AD utilise `unicodePwd`.
- **Pas de `objectGUID` / `objectSid`**, pas de `whenCreated`, pas de Global Catalog.
- **Les limites de taille ne s'appliquent pas** : l'API se connecte avec le DN racine de la base de
  données, qu'OpenLDAP exempte de ces limites.

## Régénérer les données

Les deux générateurs utilisent une graine fixe, ils produisent donc le même fichier à chaque fois
sauf indication contraire.

```bash
python3 deploy/dev/generate-ad-data.py                                  # 1 200 utilisateurs, 2 000 ordinateurs
python3 deploy/dev/generate-ad-data.py --users 5000 --computers 10000   # plus volumineux
python3 deploy/dev/generate-bulk-users.py --count 500                   # les comptes ou=staff
```

Exécutez ensuite `down -v` et `up` pour les charger. Pour ajouter plutôt un fichier généré à un
annuaire en cours d'exécution :

```bash
ldapadd -x -H ldap://127.0.0.1 -D cn=admin,dc=example,dc=org -w adminpassword -c -f deploy/dev/ad-data.ldif
```

Le test de santé (*healthcheck*) Compose attend `cn=Domain Computers,ou=Groups,ou=Corp,dc=example,dc=org`,
la dernière entrée écrite par le générateur, de sorte que `--wait` ne rend la main qu'une fois tout
chargé.

## Requêtes utiles

```bash
# tout ce qui est désactivé, utilisateurs et ordinateurs (la règle ET bit à bit d'AD fonctionne aussi dans OpenLDAP)
ldapsearch -x -LLL -H ldap://127.0.0.1 -D cn=admin,dc=example,dc=org -w adminpassword \
  -b ou=Corp,dc=example,dc=org -E pr=500/noprompt '(userAccountControl:1.2.840.113556.1.4.803:=2)' dn

# groupes d'un compte
ldapsearch -x -LLL -H ldap://127.0.0.1 -D cn=admin,dc=example,dc=org -w adminpassword \
  -b dc=example,dc=org '(sAMAccountName=alexei.rakhimov)' memberOf

# compter les ordinateurs (paginé, afin de ne pas être tronqué à la limite de taille du serveur)
ldapsearch -x -LLL -H ldap://127.0.0.1 -D cn=admin,dc=example,dc=org -w adminpassword \
  -b dc=example,dc=org -E pr=500/noprompt '(objectClass=computer)' dn | grep -c '^dn:'
```

## Samba AD

Pour ce que seul un véritable Active Directory révèle — comptes créés en tant que `user` d'AD,
groupes de sécurité, `unicodePwd`, politique de mot de passe, groupes protégés identifiés par leur
SID — le même fichier contient un contrôleur de domaine Samba, placé derrière un profil afin qu'il
ne démarre que sur demande :

```bash
docker compose -f deploy/dev/docker-compose.ldap.yml --profile samba up -d samba
docker compose -f deploy/dev/docker-compose.ldap.yml cp samba:/export/ca.crt samba-ca.crt
```

Le premier démarrage provisionne le domaine et prend environ une minute
(`docker compose … logs -f samba` affiche `Provisioned AXIA.TEST.`).

| | |
| --- | --- |
| Adresse | `ldaps://127.0.0.1:1636`, avec un certificat pour `127.0.0.1` et `localhost` issu de l'autorité de certification copiée ci-dessus |
| Domaine, DN de base | `AXIA.TEST`, `DC=axia,DC=test` |
| Administrateur | `Administrator@axia.test` / `Axia-Admin-1` |
| Comptes | `admin.demo`, `creator.demo`, `editor.demo`, `user.demo` dans `axia-admins`, `axia-creators`, `axia-editors` ; `it.admin` dans Domain Admins sans `adminCount`, car Samba laisse ainsi tout administrateur créé après le provisionnement ; `disabled.demo`, désactivé. Mot de passe de chaque compte : `Axia-Demo-1`. |

Pour faire pointer l'API dessus, dans `appsettings.Development.json` :

```jsonc
"Ldap": {
  "Server": "127.0.0.1",
  "Port": 1636,
  "Security": "Ldaps",
  "TrustedCaCertificatePath": "samba-ca.crt",
  "BaseDn": "DC=axia,DC=test",
  "AdminUsername": "Administrator@axia.test",
  "AdminPassword": "Axia-Admin-1",
  "ProviderType": "StandardLdap"
},
"RoleMappings": {
  "GroupDns": { "Admin": "CN=axia-admins,CN=Users,DC=axia,DC=test" }
}
```

Le compte de liaison utilisé ici est l'Administrator du domaine, ce qu'un déploiement réel ne doit
jamais faire ; voir [Production → Le compte de liaison](production.md#le-compte-de-liaison).
