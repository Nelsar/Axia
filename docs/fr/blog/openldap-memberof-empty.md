---
title: Pourquoi memberOf est vide dans OpenLDAP, et comment y remédier
parent: Blog
grand_parent: Français
nav_order: 5
lang: fr
description: >-
  Pourquoi memberOf est vide dans OpenLDAP : l'overlay memberof, les trois cas où il échoue
  encore (remplissage rétroactif, classe d'objet, imbrication) et la recherche inversée des
  groupes qui fonctionne sans lui.
---

# Pourquoi memberOf est vide dans OpenLDAP, et comment y remédier

Vous interrogez un utilisateur dans OpenLDAP, vous vous attendez à voir ses groupes dans `memberOf`, et
l'attribut est absent — ou vide, alors que l'utilisateur est clairement membre d'un groupe. Un filtre
tel que `(memberOf=cn=admins,ou=groups,dc=example,dc=org)` ne renvoie personne. Dans Active
Directory, cela fonctionne d'emblée ; dans OpenLDAP, non.

La raison est simple et piège presque tout le monde : **OpenLDAP ne maintient pas `memberOf` par
défaut.** L'appartenance est stockée sur le *groupe* (`member` pointe vers l'utilisateur), et non
sur l'utilisateur. Le lien retour sur l'utilisateur n'existe que si vous l'activez. Voici comment
procéder, et — plus important encore — pourquoi vous ne devriez probablement pas vous y fier de
toute façon.

## Pourquoi il est vide

Dans Active Directory, `memberOf` est calculé et toujours présent. Dans OpenLDAP, un groupe est un
`groupOfNames` dont les attributs `member` listent les utilisateurs. Rien n'écrit le lien inverse
sur chaque utilisateur à moins que l'**overlay `memberof`** (`slapo-memberof`) ne soit chargé. Une
installation par défaut ne le charge pas, si bien que `memberOf` n'est tout simplement jamais
renseigné.

## Solution 1 : activer l'overlay memberof

Dans une configuration moderne `cn=config` (configuration dynamique), chargez le module et attachez
l'overlay à votre base de données. Adaptez `{1}mdb` à votre base réelle (vérifiez-le avec
`ldapsearch -Y EXTERNAL -H ldapi:/// -b cn=config olcDatabase`) :

```ldif
# Charger le module (une fois par serveur)
dn: cn=module{0},cn=config
changetype: modify
add: olcModuleLoad
olcModuleLoad: memberof

# Attacher l'overlay à la base de données
dn: olcOverlay=memberof,olcDatabase={1}mdb,cn=config
changetype: add
objectClass: olcOverlayConfig
objectClass: olcMemberOf
olcOverlay: memberof
olcMemberOfRefInt: TRUE
olcMemberOfGroupOC: groupOfNames
olcMemberOfMemberAD: member
olcMemberOfMemberOfAD: memberOf
```

Appliquez-le avec `ldapmodify -Y EXTERNAL -H ldapi:/// -f memberof.ldif`.

Ajoutez également l'**overlay d'intégrité référentielle (`refint`)**, afin que `memberOf` (et
`member`) restent corrects lorsqu'une entrée est renommée ou supprimée — sans lui, la suppression
d'un utilisateur laisse des valeurs `member` orphelines :

```ldif
dn: cn=module{0},cn=config
changetype: modify
add: olcModuleLoad
olcModuleLoad: refint

dn: olcOverlay=refint,olcDatabase={1}mdb,cn=config
changetype: add
objectClass: olcOverlayConfig
objectClass: olcRefintConfig
olcOverlay: refint
olcRefintAttribute: memberof member manager owner
```

## Les trois pièges que laisse subsister l'overlay

L'activer ne règle pas tout. Voici exactement les cas où `memberOf` continue de renvoyer des
résultats erronés :

1. **Il ne fait pas de remplissage rétroactif.** L'overlay ne maintient `memberOf` que pour les
   appartenances modifiées *après* son chargement. Les utilisateurs qui étaient déjà dans des groupes
   n'obtiennent rien tant que leur appartenance n'est pas réécrite. Pour renseigner les entrées
   existantes, rajoutez les appartenances (retirez puis rajoutez chaque `member`), ou rechargez la
   base de données avec `slapcat` / `slapadd`.
2. **Il ne surveille qu'une seule classe d'objet et un seul attribut.** Par défaut, il s'agit de
   `groupOfNames` avec `member`. Si vos groupes sont de type **`groupOfUniqueNames`** (avec
   `uniqueMember`) ou POSIX **`posixGroup`** (avec `memberUid`), l'overlay les ignore et `memberOf`
   reste vide pour ces appartenances. Vous pouvez pointer `olcMemberOfGroupOC` /
   `olcMemberOfMemberAD` vers une autre option, mais pas vers toutes à la fois.
3. **Il ne développe pas les groupes imbriqués.** `memberOf` ne liste que les groupes dont
   l'utilisateur est membre *direct*. Un utilisateur appartenant à un groupe lui-même membre d'un
   autre groupe ne verra pas le groupe englobant.

Dans une architecture répliquée, il existe un quatrième point : exécutez l'overlay là où les
écritures ont lieu et laissez la réplication propager le `memberOf` résultant vers les réplicas,
plutôt que de l'ajouter indépendamment sur chacun.

## Solution 2 (la plus robuste) : ne pas dépendre du tout de memberOf

Si ce dont vous avez réellement besoin est de savoir « dans quels groupes se trouve cet
utilisateur ? » — pour une connexion, une vérification de permissions ou une application — la
réponse fiable consiste à **rechercher depuis le côté groupe**, ce qui fonctionne que l'overlay soit
chargé ou non et quelle que soit la classe d'objet utilisée par vos groupes. Demandez à l'annuaire
tous les groupes qui nomment cet utilisateur, sous les trois formes d'appartenance à la fois :

```text
(|(&(objectClass=groupOfNames)(member=<userDN>))
  (&(objectClass=groupOfUniqueNames)(uniqueMember=<userDN>))
  (&(objectClass=posixGroup)(memberUid=<uid>)))
```

Quelques règles rendent cette approche sûre :

- **Échappez le DN** que vous insérez. Un nom peut contenir des parenthèses ou un astérisque, et
  sans échappement ils terminent le filtre prématurément ou l'élargissent aux groupes d'autres
  personnes (échappement RFC 4515).
- Elle renvoie les appartenances **directes**, tout comme l'overlay ; ne développez l'imbrication
  vous-même que si vous en avez réellement besoin.
- Cela représente une requête supplémentaire par utilisateur, ce qui convient parfaitement pour une
  connexion ou une vérification de permissions, mais pas pour lister des milliers d'utilisateurs d'un
  coup.

C'est l'approche à privilégier dans le code, car elle ne comporte aucun prérequis côté serveur et
aucun mode de défaillance du type « quelqu'un a-t-il chargé l'overlay ? ». Une application qui
reçoit silencieusement une liste de groupes vide est pire qu'une application qui pose toujours la
bonne question.

## Comment vérifier

- Overlay chargé ? `ldapsearch -Y EXTERNAL -H ldapi:/// -b cn=config "(olcOverlay=memberof)"`.
- Les groupes d'un utilisateur, de façon fiable : exécutez le filtre ci-dessus avec son DN et son
  uid.
- Une appartenance spécifique :
  `ldapsearch -b dc=example,dc=org "(&(objectClass=groupOfNames)(member=<userDN>))" dn`.

Si l'approche par overlay ne renvoie rien mais que la recherche inversée fonctionne, vous êtes
confronté à l'un des trois pièges ci-dessus — le plus souvent le remplissage rétroactif, ou la
mauvaise classe d'objet.

## Le faire une bonne fois pour toutes, correctement

[Nelsar.Axia](https://github.com/Nelsar/Axia) (le projet auquel appartient ce blog) adopte
l'approche inversée : il recherche les groupes qui nomment le compte sous les trois formes, fusionne
ces résultats avec `memberOf` lorsque l'annuaire le fournit, et échappe le DN. Ainsi,
l'appartenance aux groupes — et les permissions qui en découlent — sont exactes aussi bien face à
un OpenLDAP par défaut sans overlay, que face à un OpenLDAP configuré uniquement pour
`groupOfNames`, ou face à Active Directory.

---

Nelsar.Axia est une interface web open source (Apache-2.0) pour Active Directory, Samba AD et
OpenLDAP. Vous pouvez [l'essayer avec une seule commande Docker](../installation.md) sur un OpenLDAP
de démonstration et voir la résolution d'appartenance aux groupes fonctionner sans l'overlay.
