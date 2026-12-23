---
title: Comment permettre au support technique de réinitialiser les mots de passe Active Directory sans RSAT
parent: Blog
grand_parent: Français
nav_order: 1
lang: fr
description: Quatre façons de déléguer la réinitialisation des mots de passe au support technique — délégation d'UO, serveur rebond, PowerShell et outil web — et l'unique règle de sécurité que chacune doit respecter.
---

# Comment permettre au support technique de réinitialiser les mots de passe Active Directory sans RSAT

La réinitialisation des mots de passe est l'opération la plus courante du support technique, et
celle que l'on souhaite le moins confier à la légère. La personne qui peut réinitialiser un mot de
passe peut, de fait, se connecter avec ce compte. La vraie question n'est donc pas « comment
permettre au support technique de réinitialiser des mots de passe », mais « comment lui permettre
de réinitialiser des mots de passe *ordinaires* sans qu'il puisse aussi réinitialiser celui d'un
administrateur ».

Voici quatre façons de procéder, de la plus intégrée à la plus autonome, avec le compromis que
chacune implique.

## Option 1 : Délégation de contrôle dans Active Directory

Active Directory intègre cette fonctionnalité nativement. Faites un clic droit sur une unité
d'organisation (UO), lancez l'**Assistant Délégation de contrôle**, choisissez un groupe comme
`Helpdesk` et accordez l'autorisation *Réinitialiser les mots de passe des utilisateurs et forcer
le changement de mot de passe à la prochaine ouverture de session* sur cette UO.

- **Avantage :** l'annuaire lui-même applique la règle. Aucun logiciel supplémentaire, aucun compte
  disposant de droits étendus en intermédiaire. La délégation est limitée à l'UO : le support
  technique peut ainsi intervenir sur `ou=Staff`, mais pas sur `ou=Admins`.
- **Avantage :** les administrateurs sont protégés automatiquement. Le mécanisme **AdminSDHolder /
  SDProp** d'AD retire environ une fois par heure les permissions déléguées aux comptes privilégiés
  (Domain Admins et les autres groupes protégés), de sorte qu'une délégation de réinitialisation de
  mot de passe ne s'applique tout simplement pas à eux.
- **Inconvénient :** cela nécessite toujours **RSAT** (Utilisateurs et ordinateurs Active
  Directory) sur un poste Windows joint au domaine, ou un outil qui exploite la même délégation.
  Le support technique sur Mac, en télétravail ou sur tablette en est exclu.
- **Inconvénient :** les règles résident dans l'arborescence des UO ; répondre à la question
  « que peut réinitialiser cette personne ? » implique donc de lire les ACL de plusieurs UO.

Si vous utilisez uniquement AD et que le support technique dispose déjà de RSAT sur un poste joint
au domaine, c'est généralement la bonne solution. Tout ce qui suit répond aux cas où cette
hypothèse ne tient plus.

## Option 2 : RSAT sur un serveur rebond

Conservez la délégation de l'option 1, mais au lieu d'installer RSAT sur chaque poste du support
technique, installez-le sur un unique **serveur rebond** — un serveur joint au domaine auquel le
support technique accède en RDP.

- **Avantage :** une seule machine à corriger et à auditer ; la délégation reste appliquée par
  l'annuaire.
- **Inconvénient :** une session RDP vers un serveur joint au domaine représente une surface
  d'exposition plus importante qu'une page web, et vous devez gérer les licences et la maintenance
  de cet hôte.

## Option 3 : PowerShell derrière un point de terminaison contraint

Encapsulez `Set-ADAccountPassword` dans un script et exposez-le via des **points de terminaison
contraints PowerShell** (JEA — Just Enough Administration), afin que le support technique n'exécute
*que* cette commande, *uniquement* sur les UO que vous autorisez, sous une identité de service.

- **Avantage :** contrôle très strict ; tout est journalisé ; aucun droit étendu n'est accordé à
  une personne.
- **Inconvénient :** vous développez et maintenez désormais un logiciel. Les configurations de rôles
  JEA, l'autoprotection (« empêcher la réinitialisation d'un administrateur »), la piste d'audit —
  tout cela doit être écrit et testé par vos soins. C'est un véritable projet, pas un simple
  changement de configuration.

## Option 4 : Un outil web doté de son propre modèle de permissions

Une console accessible depuis un navigateur (ManageEngine ADManager Plus, Adaxes, ou des outils
open source comme [Nelsar.Axia](https://github.com/Nelsar/Axia)) se connecte à l'annuaire avec un
unique **compte de service** et décide elle-même qui peut faire quoi : les groupes de l'annuaire
sont associés à des rôles, et les rôles à des permissions.

- **Avantage :** pas de RSAT, pas de poste joint au domaine, fonctionne depuis n'importe quel
  navigateur. Un seul endroit pour répondre à la question « que peut faire cette personne ? ».
  Fonctionne généralement aussi bien avec AD *qu'avec* OpenLDAP.
- **Avantage :** ces outils couvrent aussi ce que les options 1 à 3 gèrent difficilement :
  réinitialisations en masse, générateur d'identifiants, journal d'audit enregistrant également les
  tentatives refusées.
- **Inconvénient, et il est de taille :** l'annuaire ne protège plus vos administrateurs, car
  chaque modification lui parvient via le compte de service, qui peut modifier n'importe qui.
  **Cette protection doit donc être reconstruite dans l'outil.** AdminSDHolder cesse ici de vous
  aider.

## La règle que chaque option doit respecter

Quel que soit votre choix, un invariant doit toujours être respecté : **quelqu'un qui peut
réinitialiser des mots de passe ne doit pas pouvoir réinitialiser celui d'un administrateur** et se
connecter à sa place.

- Les options 1 et 2 bénéficient gratuitement de cette garantie grâce à AdminSDHolder.
- Les options 3 et 4 doivent l'appliquer elles-mêmes. L'outil doit vérifier, à chaque
  réinitialisation, que la cible ne dispose pas de plus de privilèges que l'appelant — évalués à la
  fois selon les rôles propres à l'outil *et* selon les groupes protégés de l'annuaire.

Cela mérite d'être testé directement. Dans tout outil que vous évaluez, créez un compte de support
technique autorisé à réinitialiser les mots de passe, puis essayez de réinitialiser le mot de passe
d'un Domain Admin avec ce compte. S'il vous laisse faire, l'outil ne vous protège pas — et certains
le permettent, en particulier pour un administrateur promu récemment. Active Directory ne marque
les comptes protégés via SDProp qu'environ une fois par heure, et Samba AD ne les marque pas du tout
à moins que l'outil ne résolve lui-même les groupes protégés.

## Quelle option choisir

| | RSAT requis | Protège les administrateurs | Fonctionne depuis tout navigateur | Sur AD + OpenLDAP |
| --- | --- | --- | --- | --- |
| Délégation d'UO | oui | oui (AdminSDHolder) | non | AD uniquement |
| Serveur rebond | oui (un hôte) | oui | via RDP | AD uniquement |
| PowerShell + JEA | non | à développer soi-même | non | AD uniquement |
| Outil web | non | l'outil doit le faire | oui | généralement oui |

Si vous utilisez uniquement AD avec RSAT déjà en place, optez pour la délégation. Si le support
technique travaille sur des appareils hétérogènes, si vous exploitez OpenLDAP ou Samba AD, ou si
vous souhaitez des opérations en masse et un journal d'audit des tentatives refusées, un outil web
est le choix pratique — vérifiez simplement la règle de protection des administrateurs avant de lui
faire confiance.

---

Nelsar.Axia est une interface web open source (Apache-2.0) pour Active Directory et OpenLDAP, et
c'est de là que vient le test « essayer de réinitialiser le mot de passe d'un administrateur »
ci-dessus : sa démonstration inclut un compte qui peut tout faire *sauf* toucher à un
administrateur protégé. Vous pouvez [l'essayer avec une seule commande Docker](../installation.md)
sur un annuaire de démonstration, ou découvrir comment il [protège les administrateurs et associe
les rôles à partir des groupes de l'annuaire](../access-control.md).
