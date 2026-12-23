---
title: "Définir un mot de passe Active Directory via LDAP : unicodePwd vs userPassword"
parent: Blog
grand_parent: Français
nav_order: 4
lang: fr
description: >-
  Définir un mot de passe Active Directory via LDAP : pourquoi userPassword stocke du texte en
  clair et ne modifie rien, comment fonctionne unicodePwd (entre guillemets, UTF-16LE, sur TLS) et
  ce que signifient unwillingToPerform et constraintViolation.
---

# Définir un mot de passe Active Directory via LDAP : unicodePwd vs userPassword

Vous avez écrit un nouveau mot de passe dans l'attribut `userPassword` d'un utilisateur via LDAP.
Le serveur a renvoyé un succès. L'utilisateur se connecte toujours avec son *ancien* mot de passe,
et le nouveau est stocké en clair dans l'annuaire. Ou alors vous avez essayé `unicodePwd` et obtenu
`unwillingToPerform`, ou `constraintViolation`, sans aucune explication.

C'est l'une des erreurs les plus courantes lors d'un changement de mot de passe LDAP contre Active
Directory. En bref : **AD ne définit pas les mots de passe via `userPassword`. Il utilise
`unicodePwd`, avec un encodage exact et uniquement sur une connexion chiffrée.** Voici le tableau
complet, y compris les erreurs et la raison de chacune.

## Pourquoi `userPassword` ne modifie pas un mot de passe AD

Dans OpenLDAP, `userPassword` est *l'*attribut de mot de passe, et (avec une politique de hachage)
son écriture définit le mot de passe du compte. L'habitude se transpose directement sur Active
Directory, où elle fait silencieusement ce qu'il ne faut pas.

Dans AD, `userPassword` est, par défaut, un **attribut de chaîne ordinaire**. À moins que
`dSHeuristics` du domaine n'active `fUserPwdSupport`, l'écrire :

- ne modifie **pas** le mot de passe avec lequel le compte s'authentifie, et
- stocke votre nouvelle valeur **en clair** sur l'objet, lisible par toute personne autorisée à
  lire l'attribut.

L'écriture « réussit » donc, la connexion reste inchangée et vous avez exposé un mot de passe dans
l'annuaire. C'est le pire des deux mondes, et aucune erreur ne vous avertit.

## La bonne méthode : `unicodePwd`

Active Directory définit les mots de passe via l'attribut **`unicodePwd`**, et il est exigeant sur
deux points : l'encodage et la connexion.

**L'encodage.** La valeur est le mot de passe **entouré de guillemets doubles**, puis encodé en
**UTF-16LE** (little-endian). En .NET, cela correspond à `Encoding.Unicode` :

```csharp
// Réinitialisation admin : un MODIFY qui effectue un REPLACE sur unicodePwd.
byte[] value = Encoding.Unicode.GetBytes($"\"{password}\"");
// p. ex. new DirectoryAttributeModification {
//   Name = "unicodePwd",
//   Operation = DirectoryAttributeOperation.Replace,
//   [ value ] }
```

Les guillemets font partie de la valeur, pas de la syntaxe — oubliez-les et AD la rejette.
L'encodage doit impérativement être UTF-16LE ; UTF-8 ne fonctionnera pas.

**La connexion.** AD n'accepte `unicodePwd` **que sur un canal chiffré** — LDAPS ou LDAP avec
StartTLS. Sur une connexion LDAP en clair, il répond `unwillingToPerform` et ne modifie rien. C'est
volontaire : le mot de passe transite sur le réseau à l'intérieur de la requête de modification, AD
refuse donc de le transporter en clair.

**Réinitialisation vs changement par l'utilisateur lui-même.** Il existe deux formes :

- **Un administrateur qui réinitialise le mot de passe de quelqu'un** envoie un unique `REPLACE` de
  `unicodePwd` avec la nouvelle valeur entre guillemets.
- **Un utilisateur qui change son propre mot de passe** envoie un seul MODIFY avec deux opérations :
  un `DELETE` de l'ancienne valeur entre guillemets et un `ADD` de la nouvelle. Cela prouve qu'il
  connaît le mot de passe actuel et respecte la durée de vie minimale du mot de passe, qu'une
  réinitialisation contourne.

## OpenLDAP procède autrement : l'opération étendue Password Modify

Si votre code communique à la fois avec AD et OpenLDAP, sachez que la méthode correcte pour
OpenLDAP n'est **pas du tout** une écriture d'attribut. C'est l'**opération étendue Password
Modify** (RFC 3062) : vous demandez au serveur de définir le mot de passe, et il le hache et le
stocke selon sa propre politique. Écrire directement `userPassword` sur OpenLDAP sans overlay de
hachage stocke le mot de passe non haché — le même piège du texte en clair, vu de l'autre côté.

« Définir un mot de passe LDAP » possède donc deux implémentations correctes, et vous choisissez en
fonction de l'annuaire.

## Comment savoir à quel annuaire vous vous adressez

Ne devinez pas à partir de la configuration — interrogez le serveur. Lisez le **root DSE** :

- Active Directory annonce l'OID de capacité **`1.2.840.113556.1.4.800`** dans
  `supportedCapabilities`. S'il est présent, utilisez `unicodePwd`.
- Les serveurs qui prennent en charge Password Modify listent **`1.3.6.1.4.1.4203.1.11.1`** dans
  `supportedExtension`. S'il est présent (et que la capacité AD ne l'est pas), utilisez l'opération
  étendue.

Si aucun des deux n'est présent, ne vous rabattez pas sur l'écriture de `userPassword` — vous
écririez en clair. Mieux vaut échouer explicitement que de stocker un mot de passe en clair.

## Les erreurs et leur signification

| Résultat LDAP | Code | Signification habituelle |
| --- | --- | --- |
| `unwillingToPerform` | 53 | Vous avez envoyé `unicodePwd` sur une connexion en clair. Utilisez LDAPS ou StartTLS. |
| `constraintViolation` | 19 | Le mot de passe enfreint la politique : trop court, pas assez complexe, présent dans l'historique ou inférieur à la durée de vie minimale. Affichez-le clairement comme « mot de passe refusé », et non comme « erreur d'annuaire ». |
| succès, mais connexion inchangée | — | Vous avez écrit `userPassword` sur AD. Passez à `unicodePwd`. |
| `insufficientAccessRights` | 50 | Le compte de liaison n'est peut-être pas autorisé à réinitialiser cet utilisateur. Lors d'une réinitialisation, il s'agit d'un problème d'ACL ou de délégation. |

Un outil bien conçu transforme `constraintViolation` en un message de type 400 « ce mot de passe
n'est pas autorisé » plutôt qu'en une erreur vague, car il s'agit d'une erreur utilisateur, et non
d'une panne.

## Le faire une fois pour toutes, correctement

C'est exactement le genre de détail qu'il vaut la peine d'écrire une seule fois, derrière une
interface, et plus jamais dans chaque appelant. [Nelsar.Axia](https://github.com/Nelsar/Axia) (le
projet auquel appartient ce blog) choisit entre `unicodePwd` et Password Modify à partir du root
DSE, envoie la valeur UTF-16LE entre guillemets sur une connexion chiffrée, refuse catégoriquement
d'écrire un mot de passe si aucune des deux capacités n'est présente et traduit
`constraintViolation` en un message clair « mot de passe refusé ». Le même flux de réinitialisation
fonctionne ainsi contre Windows AD, Samba AD et OpenLDAP sans que l'appelant ait besoin de savoir
à quel système il s'adresse — voir
[ce qu'Axia lit et écrit dans chaque annuaire](../directories.md).

---

Nelsar.Axia est une interface web open source (Apache-2.0) pour Active Directory, Samba AD et
OpenLDAP. Vous pouvez [l'essayer avec une seule commande Docker](../installation.md) et observer
une réinitialisation de mot de passe aller au bon endroit.
