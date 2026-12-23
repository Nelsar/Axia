---
title: L'attaque par pass-back LDAP, et comment protéger une console web
parent: Blog
grand_parent: Français
nav_order: 6
lang: fr
description: "L'attaque par pass-back LDAP expliquée — comment amener une imprimante ou une console web à livrer son mot de passe de bind stocké — et la règle qui l'empêche : saisir à nouveau le mot de passe lorsque le point de terminaison ou le chiffrement change."
---

# L'attaque par pass-back LDAP, et comment protéger une console web

Tout système qui se connecte à un annuaire en votre nom — une imprimante multifonction, un NAS, une
console web — stocke un compte de bind : un identifiant et un mot de passe qu'il utilise pour
dialoguer avec LDAP. L'**attaque par pass-back LDAP** retourne cet identifiant stocké contre vous.
Vous ne volez pas le mot de passe ; vous amenez l'appareil à *vous* le remettre.

Elle est surtout connue sur les imprimantes de bureau, où elle est presque triviale. Elle
s'applique, à l'identique, à toute application web qui stocke une connexion à un annuaire — y
compris celles que vous développez. Voici comment elle fonctionne et l'unique règle qui permet de
la bloquer.

## Le cas classique : une imprimante avec un carnet d'adresses LDAP

Une imprimante réseau dotée de la fonction « scan vers e-mail » dispose généralement d'un carnet
d'adresses LDAP. Dans sa page d'administration, vous configurez un serveur LDAP, un DN de bind et un
mot de passe de bind afin qu'elle puisse rechercher des adresses. Le champ du mot de passe,
naturellement, n'affiche jamais la valeur stockée.

L'attaque : ouvrez cette page d'administration (les imprimantes sont souvent sans authentification
ou utilisent un mot de passe par défaut), remplacez l'**adresse du serveur LDAP** par une machine
que vous contrôlez, et ne touchez à rien d'autre. Déclenchez ensuite une recherche dans le carnet
d'adresses. L'imprimante se connecte à *votre* machine et effectue un **bind simple** — elle envoie
le DN et le mot de passe de bind stockés, en clair, à l'hôte que vous venez d'indiquer. Il suffit
d'exécuter un écouteur LDAP jetable pour lire les identifiants sur le réseau.

Le mot de passe auquel vous n'avez jamais eu accès vient tout simplement jusqu'à vous, parce que
l'appareil s'authentifie auprès de n'importe quel hôte qu'on lui indique, avec ce qu'il a en
mémoire.

## La même attaque sur une console web

Une console web qui gère AD ou OpenLDAP stocke la même chose : l'hôte de l'annuaire, le port, le
mode de chiffrement, le DN d'un compte de service et son mot de passe. Le mot de passe est chiffré
au repos et l'interface utilisateur ne le renvoie jamais. Cela semble sûr.

Ça ne l'est pas, si la console permet à quelqu'un de **changer l'hôte tout en conservant le mot de
passe stocké.** Pointez la connexion vers un serveur contrôlé par l'attaquant, laissez le mot de
passe inchangé, déclenchez n'importe quelle opération qui établit une connexion, et le serveur
effectue un bind simple vers la nouvelle adresse — envoyant le mot de passe du compte de service
exactement comme l'imprimante l'a fait.

« Mais seul un administrateur peut modifier les connexions. » C'est vrai, et cela reste important
pour deux raisons :

- **Une session volée ne doit pas devenir un accès permanent.** Le jeton d'un administrateur peut
  durer une heure ; le mot de passe du compte de service dure des années et dispose généralement de
  *plus* de droits que l'administrateur. Transformer un jeton d'une heure en un identifiant durable
  sur l'annuaire constitue une élévation de privilèges majeure.
- **Moindre privilège.** Tout administrateur de l'application ne devrait pas pouvoir exfiltrer le
  compte de bind qui donne accès à l'ensemble de l'annuaire.

## Les deux variantes à bloquer

Il existe deux manières de faire sortir le mot de passe, et une défense doit couvrir les deux :

1. **Un nouveau point de terminaison.** La connexion est sur le point de joindre un hôte (ou un port,
   principal ou de basculement) qu'elle n'a jamais joint auparavant. C'est l'attaque de
   l'imprimante.
2. **La désactivation du chiffrement.** L'hôte reste le même, mais TLS est désactivé. Dès lors, le
   bind suivant envoie le mot de passe en texte clair sur le réseau, lisible par quiconque peut
   écouter le trafic. Même résultat, par une autre porte.

## La règle qui l'empêche

Énonçons-la simplement : **si une connexion est sur le point d'aller là où elle n'est jamais allée,
ou de cesser d'être chiffrée, le mot de passe de bind doit être saisi à nouveau — et seule une
personne qui le connaît déjà peut le saisir.**

Autrement dit, conserver le mot de passe stocké n'est autorisé que lorsque la destination et la
protection sont inchangées. Dès que l'une des deux change, le secret stocké ne peut plus être
réutilisé ; la personne qui effectue la modification doit fournir le mot de passe, ce que ne possède
pas un attaquant qui redirige l'hôte. Dans le code, cela revient à deux vérifications avant
d'enregistrer une connexion :

```text
keepsStoredPassword = (no new password supplied) AND (a password is stored)

if keepsStoredPassword AND wouldReachNewEndpoint(host, port, failoverHosts):
    reject — "enter the bind password to point this at a new server"

if keepsStoredPassword AND wouldDropEncryption(security):
    reject — "enter the bind password to send it over an unencrypted connection"
```

Supprimer un hôte de basculement ou réordonner les hôtes ne nécessite aucun mot de passe — aucune
nouvelle destination n'est atteinte. Ajouter un hôte ou un port qui n'y figurait pas auparavant
l'exige.

## Protéger aussi les imprimantes

La règle de la console concerne les logiciels que vous concevez ou choisissez. Pour les appareils
déjà présents sur votre réseau :

- Attribuez à chaque appareil un **compte de bind dédié à moindre privilège** — en lecture seule,
  limité à ce dont il a besoin, jamais un administrateur de domaine. S'il fuite, le rayon d'impact
  reste faible.
- Exigez **LDAPS ou StartTLS** et désactivez le bind simple sur LDAP en clair, afin qu'une requête ne
  puisse pas être rétrogradée en texte non chiffré.
- **Verrouillez l'interface d'administration de l'appareil :** changez les mots de passe par défaut,
  placez l'administration sur un segment inaccessible aux utilisateurs et ne l'exposez pas.
- Privilégiez les annuaires qui prennent en charge le **channel binding et la signature** afin
  qu'un bind ne puisse pas être relayé aussi facilement.

Le fil conducteur : un identifiant de bind stocké n'est aussi sûr que votre capacité à empêcher ce
qui le détient de s'authentifier vers une nouvelle destination.

## Le faire une bonne fois pour toutes

[Nelsar.Axia](https://github.com/Nelsar/Axia) (le projet auquel appartient ce blog) applique
exactement la règle ci-dessus : une connexion d'annuaire qui s'apprête à joindre un nouvel hôte ou
port, ou à abandonner son chiffrement, ne peut pas conserver son mot de passe de bind stocké — vous
devez le saisir à nouveau, ce que seule une personne qui le connaît peut faire. Le mot de passe est
chiffré avec AES-GCM, n'est jamais renvoyé par l'API, et la modification est consignée dans le
journal d'audit. Consultez [comment Axia se connecte aux annuaires](../directories.md) et
[son contrôle d'accès](../access-control.md).

---

Nelsar.Axia est une interface web open source (Apache-2.0) pour Active Directory, Samba AD et
OpenLDAP. Vous pouvez [l'essayer avec une seule commande Docker](../installation.md).
