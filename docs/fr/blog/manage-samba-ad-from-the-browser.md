---
title: Gérer Samba AD depuis le navigateur
parent: Blog
grand_parent: Français
nav_order: 3
lang: fr
description: >-
  Gérer un domaine Samba AD depuis une interface web — samba-tool, RSAT et outils LDAP — et les
  trois spécificités de Samba que chacun doit prendre en charge, notamment pourquoi les nouveaux
  administrateurs restent sans protection en l'absence de SDProp.
---

# Gérer Samba AD depuis le navigateur

Un contrôleur de domaine Samba Active Directory se comporte comme Active Directory vis-à-vis de
tout ce qui s'y connecte — même schéma, même Kerberos, même LDAP. C'est tout l'intérêt de Samba AD,
et c'est aussi la raison pour laquelle l'administrer depuis un navigateur est subtilement délicat :
les outils conçus pour *Windows* AD fonctionnent pour la plupart, ceux conçus pour *OpenLDAP* ne
fonctionnent généralement pas, et quelques particularités propres à Samba prennent tout le monde au
dépourvu.

Ce guide passe en revue les véritables façons de gérer un domaine Samba AD — utilisateurs, groupes,
réinitialisations de mots de passe — depuis une interface web, ainsi que les trois pièges qui frappent
quel que soit l'outil choisi.

## Les options intégrées ne sont pas des interfaces web

Les outils d'administration propres à Samba reposent sur la ligne de commande et Windows :

- **`samba-tool`** s'exécute directement sur le contrôleur de domaine. Il est complet et
  scriptable — `samba-tool user create`, `samba-tool group addmembers`,
  `samba-tool user setpassword` — et c'est précisément ce que vous ne voulez pas confier au support
  technique.
- **RSAT (Utilisateurs et ordinateurs Active Directory)** se connecte à un contrôleur de domaine
  Samba depuis une machine Windows jointe au domaine, car Samba AD parle les mêmes protocoles. La
  délégation se configure avec `samba-tool dsacl set` ou via ADUC, exactement comme sous Windows.
  Cela fonctionne bien — mais c'est une application de bureau Windows : le support technique a donc
  besoin d'un poste Windows joint au domaine, ce qui est souvent précisément ce qu'une infrastructure
  Samba sous Linux cherchait à éviter.

Aucun des deux n'est un navigateur. Pour disposer d'une interface web, on se tourne vers un outil LDAP
ou une application d'administration, et c'est là que les spécificités de Samba commencent à
compter.

## Les outils web LDAP face à Samba AD

Des outils web comme phpLDAPadmin ou LDAP Account Manager peuvent pointer vers un contrôleur de
domaine Samba via LDAP, mais Samba AD a la structure **d'AD, pas celle d'OpenLDAP** ; les valeurs
par défaut d'OpenLDAP ne s'appliquent donc pas. Trois points posent problème — et ce sont les mêmes
trois points que tout outil, y compris un outil que vous développez vous-même, doit gérer
correctement :

1. **Vous devez vous connecter via TLS.** Samba refuse par défaut une liaison simple sur LDAP en
   clair (`ldap server require strong auth = yes`). L'outil doit donc utiliser **LDAPS ou
   StartTLS**, et il doit faire confiance au certificat de Samba — qui, sur une installation neuve,
   est auto-signé, généré au premier démarrage et valide uniquement pour le nom du serveur
   lui-même. Connectez-vous avec ce nom exact et approuvez son `ca.pem`, ou fournissez à Samba un
   certificat issu de votre propre autorité de certification.
2. **Un mot de passe n'est pas un attribut ordinaire.** Comme sous Windows AD, vous définissez un mot
   de passe Samba AD en écrivant `unicodePwd` sur une connexion chiffrée — et non en écrivant
   `userPassword`. Un outil qui écrit `userPassword` (l'habitude sous OpenLDAP) semblera réussir
   sans rien modifier. Une réinitialisation n'invalide pas non plus l'ancien mot de passe
   immédiatement : Samba accepte encore le précédent pendant `old password allowed period` minutes,
   soit 60 par défaut.
3. **L'état du compte réside dans `userAccountControl`**, le champ de bits d'AD, et non dans un
   attribut `ppolicy` d'OpenLDAP. Désactiver ou activer un compte consiste à basculer un bit à cet
   endroit.

phpLDAPadmin vous affichera volontiers l'arborescence brute, pièges compris ; LAM prend en charge
Samba mais est surtout à l'aise avec OpenLDAP. Les deux peuvent fonctionner — vous faites simplement
vous-même le travail de suivi spécifique à AD.

## Le piège de protection des administrateurs propre à Samba

Celui-ci mérite sa propre section, car il s'agit d'une véritable faille de sécurité et presque rien
ne vous en avertit.

Sous Windows AD, un processus d'arrière-plan appelé **SDProp** appose `adminCount=1` sur les
membres de Domain Admins et des autres groupes protégés, environ une fois par heure. De nombreux
outils utilisent ce marqueur comme définition de « ceci est un administrateur protégé, ne laissez
pas le support technique y toucher ».

**Samba n'exécute jamais SDProp.** Un administrateur créé après le provisionnement du domaine n'est
jamais marqué ([bogue Samba 13954](https://bugzilla.samba.org/show_bug.cgi?id=13954)). Ainsi, tout
outil qui fonde sa protection sur `adminCount` traitera vos administrateurs fraîchement promus comme
des utilisateurs ordinaires — et toute personne autorisée à réinitialiser des mots de passe pourra
réinitialiser le leur.

La solution, qu'un outil doit mettre en œuvre pour vous, consiste à cesser de faire confiance à
`adminCount` pour plutôt résoudre les groupes protégés **par leur SID bien connu** et parcourir la
chaîne d'appartenance que l'annuaire lui-même renvoie. Si vous évaluez un outil web face à Samba AD,
testez exactement ceci : créez un nouvel administrateur, puis essayez de réinitialiser son mot de
passe depuis un compte de niveau support technique. S'il vous laisse faire, l'outil s'appuie sur un
marqueur que Samba n'a jamais apposé.

## Où se situe un outil web multi-annuaires

Si vous voulez une interface navigateur sans poste Windows, qui gère à votre place les trois pièges
ci-dessus et qui puisse administrer Samba AD *et* Windows AD *et* OpenLDAP avec un seul jeu de
rôles, c'est précisément le créneau d'une application d'administration telle que
[Nelsar.Axia](https://github.com/Nelsar/Axia) (le projet auquel appartient ce blog). Elle traite un
contrôleur de domaine Samba comme Active Directory, se connecte en LDAPS, écrit `unicodePwd` et
identifie les groupes protégés par SID plutôt que par `adminCount` — et son CI s'exécute contre un
véritable contrôleur de domaine Samba 4.22 à chaque modification, de sorte que ces hypothèses sont
effectivement testées.

Le compromis est le compromis habituel de cette catégorie d'outils : il s'authentifie avec un compte
de service et applique lui-même les permissions ; vous gagnez donc des rôles basés sur les groupes,
un journal d'audit et une API, mais la responsabilité de protéger vos administrateurs passe de
l'annuaire à l'application. Consultez [comment déléguer la réinitialisation des mots de passe en
toute sécurité](helpdesk-reset-ad-password-without-rsat.md) et [les options d'interface web pour
OpenLDAP](openldap-web-interface-options.md) pour avoir une vue d'ensemble.

## Comparatif côte à côte

| | Navigateur | Sans poste Windows | Gère unicodePwd / TLS pour vous | Protège les nouveaux administrateurs sans SDProp |
| --- | --- | --- | --- | --- |
| `samba-tool` | non (CLI sur le DC) | oui | N/A | à scripter soi-même |
| RSAT / ADUC | non (bureau Windows) | non | oui | oui (sous Windows), N/A pour les outils propres à Samba |
| phpLDAPadmin / LAM | oui | oui | vous le faites à la main | non, sauf si vous ajoutez la vérification |
| Outil multi-annuaires | oui | oui | oui | uniquement s'il résout les groupes par SID |

## Comment choisir

- **Scripts et automatisation sur le contrôleur de domaine :** `samba-tool`.
- **Vous disposez déjà de postes Windows joints au domaine et êtes à l'aise avec ADUC :** RSAT
  fonctionne tel quel avec Samba AD.
- **Vous voulez un navigateur, sans Windows, et surtout si vous exploitez aussi Windows AD ou
  OpenLDAP :** un outil web multi-annuaires — mais vérifiez l'écriture de `unicodePwd` et la
  protection des administrateurs par SID avant de lui confier les réinitialisations de mots de passe.

---

Nelsar.Axia est une interface web open source (Apache-2.0) pour Active Directory, Samba AD et
OpenLDAP. Vous pouvez [l'essayer avec une seule commande Docker](../installation.md), ou lire [ce
qu'il lit et écrit dans chaque annuaire](../directories.md), spécificités de Samba incluses.
