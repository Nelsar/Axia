---
title: Por qué memberOf está vacío en OpenLDAP y cómo solucionarlo
parent: Blog
grand_parent: Español
nav_order: 5
lang: es
description: >-
  Por qué memberOf está vacío en OpenLDAP: el overlay memberof, los tres casos en los que sigue
  fallando (relleno retroactivo, clase de objeto, anidamiento) y la búsqueda inversa de grupos que
  funciona sin él.
---

# Por qué memberOf está vacío en OpenLDAP y cómo solucionarlo

Consulta un usuario en OpenLDAP, espera ver sus grupos en `memberOf` y el atributo no está —o
aparece vacío, aunque el usuario pertenezca claramente a un grupo—. Un filtro como
`(memberOf=cn=admins,ou=groups,dc=example,dc=org)` no devuelve a nadie. En Active Directory esto
funciona sin más; en OpenLDAP no.

La razón es sencilla y toma por sorpresa a casi todo el mundo: **OpenLDAP no mantiene `memberOf` de
forma predeterminada.** La pertenencia se almacena en el *grupo* (`member` apunta al usuario), no en
el usuario. La referencia inversa en el usuario solo existe si usted la activa. A continuación
verá cómo hacerlo y —lo que es más importante— por qué probablemente no debería depender de ella de
todos modos.

## Por qué está vacío

En Active Directory, `memberOf` se calcula automáticamente y siempre está presente. En OpenLDAP, un
grupo es un `groupOfNames` cuyos atributos `member` enumeran a los usuarios. Nada escribe el enlace
inverso en cada usuario a menos que esté cargado el **overlay `memberof`** (`slapo-memberof`). Una
instalación predeterminada no lo carga, por lo que `memberOf` simplemente nunca se rellena.

## Solución 1: habilitar el overlay memberof

En una configuración moderna con `cn=config` (configuración dinámica), cargue el módulo y adjunte el
overlay a su base de datos. Ajuste `{1}mdb` a su base de datos real (compruébelo con
`ldapsearch -Y EXTERNAL -H ldapi:/// -b cn=config olcDatabase`):

```ldif
# Cargar el módulo (una vez por servidor)
dn: cn=module{0},cn=config
changetype: modify
add: olcModuleLoad
olcModuleLoad: memberof

# Adjuntar el overlay a la base de datos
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

Aplíquelo con `ldapmodify -Y EXTERNAL -H ldapi:/// -f memberof.ldif`.

Añada también el **overlay de integridad referencial (`refint`)**, para que `memberOf` (y `member`)
sigan siendo correctos cuando se renombra o elimina una entrada; sin él, eliminar un usuario deja
valores `member` colgados:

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

## Los tres problemas que el overlay sigue dejando sin resolver

Activarlo no es el final de la historia. Estos son exactamente los casos en los que `memberOf`
sigue devolviendo resultados incorrectos:

1. **No realiza relleno retroactivo.** El overlay solo mantiene `memberOf` para las pertenencias
   modificadas *después* de cargarlo. Los usuarios que ya estaban en grupos no reciben nada hasta que
   se vuelve a escribir su pertenencia. Para rellenar las entradas existentes, vuelva a añadir las
   pertenencias (elimine y vuelva a añadir cada `member`), o recargue la base de datos con
   `slapcat` / `slapadd`.
2. **Solo vigila una clase de objeto y un atributo.** De forma predeterminada, son `groupOfNames`
   con `member`. Si sus grupos son **`groupOfUniqueNames`** (con `uniqueMember`) o **`posixGroup`**
   de POSIX (con `memberUid`), el overlay los ignora y `memberOf` permanece vacío para esas
   pertenencias. Puede apuntar `olcMemberOfGroupOC` / `olcMemberOfMemberAD` a una alternativa, pero
   no a todas a la vez.
3. **No expande grupos anidados.** `memberOf` solo enumera los grupos de los que el usuario es
   miembro *directo*. Un usuario perteneciente a un grupo que a su vez es miembro de otro grupo no
   mostrará el grupo exterior.

En una configuración con replicación hay un cuarto detalle: ejecute el overlay donde se producen las
escrituras y deje que la replicación propague el `memberOf` resultante a las réplicas, en lugar de
añadirlo de forma independiente en cada una.

## Solución 2 (la más robusta): no depender de memberOf en absoluto

Si lo que realmente necesita saber es «¿en qué grupos está este usuario?» —para un inicio de
sesión, una comprobación de permisos o una aplicación—, la respuesta fiable es **buscar desde el
lado del grupo**, lo cual funciona esté o no cargado el overlay y sea cual sea la clase de objeto
que utilicen sus grupos. Pregunte al directorio por cada grupo que mencione a este usuario, en las
tres formas de pertenencia a la vez:

```text
(|(&(objectClass=groupOfNames)(member=<userDN>))
  (&(objectClass=groupOfUniqueNames)(uniqueMember=<userDN>))
  (&(objectClass=posixGroup)(memberUid=<uid>)))
```

Unas cuantas reglas hacen que esto sea seguro:

- **Escape el DN** que sustituya en el filtro. Un nombre puede contener paréntesis o un asterisco y,
  sin escapar, cierran el filtro antes de tiempo o lo amplían a grupos de otras personas (escape
  RFC 4515).
- Devuelve pertenencias **directas**, igual que el overlay; expanda el anidamiento por su cuenta
  solo si realmente lo necesita.
- Supone una consulta adicional por usuario, lo cual está bien para un inicio de sesión o una
  comprobación de permisos, aunque no para listar miles de usuarios a la vez.

Este es el enfoque preferible en código, porque no tiene requisitos previos en el servidor ni un modo
de fallo del tipo «¿alguien cargó el overlay?». Una aplicación que recibe en silencio una lista de
grupos vacía es peor que una que siempre hace la pregunta correcta.

## Cómo verificarlo

- ¿Está cargado el overlay? `ldapsearch -Y EXTERNAL -H ldapi:/// -b cn=config "(olcOverlay=memberof)"`.
- Los grupos de un usuario, de la forma fiable: ejecute el filtro anterior con su DN y su uid.
- Una pertenencia concreta: `ldapsearch -b dc=example,dc=org "(&(objectClass=groupOfNames)(member=<userDN>))" dn`.

Si la vía del overlay no muestra nada pero la búsqueda inversa sí, está topándose con uno de los
tres problemas anteriores: normalmente el relleno retroactivo o la clase de objeto equivocada.

## Hacerlo una vez, correctamente

[Nelsar.Axia](https://github.com/Nelsar/Axia) (el proyecto al que pertenece este blog) adopta el
enfoque inverso: busca los grupos que nombran la cuenta en las tres formas, los combina con
`memberOf` cuando el directorio sí lo proporciona y escapa el DN. Así, la pertenencia a grupos —y
los permisos que dependen de ella— es correcta tanto frente a un OpenLDAP predeterminado sin
overlay, como frente a uno configurado solo para `groupOfNames` y frente a Active Directory.

---

Nelsar.Axia es una interfaz web de código abierto (Apache-2.0) para Active Directory, Samba AD y
OpenLDAP. Puede [probarlo con un solo comando de Docker](../installation.md) contra un OpenLDAP de
demostración y ver cómo se resuelve la pertenencia a grupos sin el overlay.
