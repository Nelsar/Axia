---
title: "adminCount y SDProp: por qué su administrador recién promovido no está protegido"
parent: Blog
grand_parent: Español
nav_order: 7
lang: es
description: >-
  Qué hacen realmente adminCount y SDProp, las tres formas en que depender de adminCount deja a los
  administradores sin protección (la brecha de una hora, los valores huérfanos y que Samba nunca lo
  establece), y cómo resolver los grupos protegidos por SID en su lugar.
---

# adminCount y SDProp: por qué su administrador recién promovido no está protegido

Si administra Active Directory, habrá visto el atributo `adminCount`: `1` en sus cuentas
privilegiadas y ausente en todas las demás. Es tentador tratarlo como *el* indicador de «esto es un
administrador, trátese con cuidado»: los scripts filtran por él y las herramientas lo usan para
decidir quién está protegido. Ese atajo tiene tres modos de fallo, y cada uno supone una brecha de
seguridad real. Esto es lo que significa realmente `adminCount`, en qué casos le engaña y qué debe
usar en su lugar.

## Qué establece adminCount

`adminCount` no es algo que usted configure. Lo marca **SDProp** (el *Security Descriptor
Propagator*), un proceso que se ejecuta en el controlador de dominio que posee el rol de emulador
de PDC. SDProp toma la ACL de un contenedor especial, **AdminSDHolder**, y la copia en cada miembro
de los **grupos protegidos**: Domain Admins, Enterprise Admins, Schema Admins, Administrators,
Account Operators, Backup Operators, Server Operators, Print Operators y algunos más. En cada una de
estas cuentas:

- deshabilita la herencia y sobrescribe la ACL con la de AdminSDHolder, y
- establece `adminCount = 1`.

Esto es lo que impide que un permiso delegado como «el soporte técnico puede restablecer contraseñas
en esta OU» se aplique a un miembro de Domain Admins: SDProp vuelve a aplicar constantemente una ACL
restringida a las cuentas privilegiadas. Resulta útil. El problema empieza cuando algún sistema
trata `adminCount` como una respuesta fiable y en tiempo real a la pregunta «¿es privilegiada esta
cuenta?».

## Fallo 1: la brecha de hasta una hora

SDProp no se ejecuta de forma continua. De forma predeterminada se ejecuta **cada 60 minutos**. Por
lo tanto, cuando añade a alguien a Domain Admins, esa cuenta *no* queda marcada hasta que pasa
hasta una hora. Durante esa ventana de tiempo:

- su atributo `adminCount` está ausente, y
- su ACL sigue conservando los permisos heredados y delegados que tenía antes.

Cualquier herramienta que decida «¿es este un administrador protegido?» leyendo `adminCount` tratará
a un miembro de Domain Admins recién añadido como a un usuario normal durante esa hora, y permitirá
que cualquiera con delegación de restablecimiento de contraseñas restablezca la suya. La cuenta más
peligrosa del dominio es la menos protegida, justo en el momento en que acaba de crearse.

## Fallo 2: adminCount es persistente, así que también miente en sentido contrario

SDProp establece `adminCount = 1`. Pero **no** lo borra. Si elimina a alguien de Domain Admins, su
`adminCount` permanece en `1` y su herencia sigue deshabilitada para siempre: un **adminCount
huérfano**.

Por eso el atributo produce tanto falsos positivos como falsos negativos:

- una cuenta marcada con `adminCount=1` puede que ya no sea administradora en absoluto, y
- su herencia rota provoca silenciosamente incidencias meses después del tipo «¿por qué este usuario
  no recibe los permisos que tienen todos los demás en la OU?».

Tratar `adminCount=1` como «actualmente privilegiado» es erróneo en ambos sentidos: pasa por alto a
los nuevos administradores y sigue contando a los antiguos.

## Fallo 3: Samba AD no lo establece nunca

Si utiliza **Samba AD**, esto empeora aún más. Samba no ejecuta SDProp y nunca marca `adminCount` en
un administrador creado después de aprovisionar el dominio
([error 13954 de Samba](https://bugzilla.samba.org/show_bug.cgi?id=13954)). Así que, en Samba, una
herramienta que base la protección en `adminCount` no protege a *casi nadie*: sus administradores
simplemente nunca quedan marcados. La brecha de una hora se vuelve permanente.

## La forma correcta: resolver los grupos protegidos por SID

La pregunta fiable no es «¿tiene esta cuenta `adminCount=1`?». Es «**¿es esta cuenta miembro de un
grupo protegido, en este preciso momento?**», respondida directamente por el directorio y no por un
atributo que puede haber marcado o no.

- Identifique los grupos protegidos por su **SID conocido** (*well-known SID*), no por su nombre
  (los nombres están localizados y pueden renombrarse): Administrators `S-1-5-32-544`, y los grupos
  del dominio por RID: Domain Admins `…-512`, Enterprise Admins `…-519`, Schema Admins `…-518`, etc.
- Resuelva la pertenencia a través de **toda la cadena que informa el directorio**: miembros
  directos, grupos anidados dentro de grupos protegidos y miembros por **grupo principal** (un
  usuario cuyo grupo principal es Domain Admins no tiene entrada `member`; esto se expresa mediante
  `primaryGroupID`).

Esa respuesta es en tiempo real, es correcta tras una eliminación y funciona de forma idéntica en
Windows AD y Samba AD, porque pregunta al directorio qué es cierto ahora en lugar de leer una caché
que SDProp puede no haber escrito.

## Compruebe su propio directorio

Encuentre todo lo que está marcado actualmente y los huérfanos entre ellos:

```powershell
# Cuentas marcadas por SDProp en algún momento
Get-ADObject -LDAPFilter "(adminCount=1)" -Properties adminCount, memberOf

# Huérfanas: adminCount=1 pero ya no pertenecen realmente a un grupo protegido
# (revíselas: su herencia está deshabilitada y puede que necesite corregirse)
```

Con LDAP directo:

```text
# Cuentas marcadas
(adminCount=1)

# Miembros de Domain Admins por SID, resueltos a través del anidamiento (coincidencia extensible de AD)
(memberOf:1.2.840.113556.1.4.1941:=<DN of the protected group>)
```

La regla de coincidencia `1.2.840.113556.1.4.1941` (LDAP_MATCHING_RULE_IN_CHAIN) es la forma que
tiene AD de recorrer la cadena de pertenencia anidada en una sola consulta: la respuesta en tiempo
real a la que `adminCount` solo se aproxima.

## Hacerlo una vez, y hacerlo bien

[Nelsar.Axia](https://github.com/Nelsar/Axia) (el proyecto al que pertenece este blog) no confía en
`adminCount`. Localiza los grupos protegidos por su SID conocido y resuelve sus miembros —anidados
y por grupo principal— consultando al directorio, de modo que un administrador recién promovido queda
protegido de inmediato, uno eliminado no genera un falso positivo y la misma lógica se mantiene en
Samba AD, donde `adminCount` nunca se establece. Eso es lo que le permite garantizar que un rol de
soporte técnico no pueda restablecer la contraseña de un administrador; consulte [cómo protege a los
administradores](../access-control.md) y [los detalles específicos de Samba](../directories.md#samba-ad).

---

Nelsar.Axia es una interfaz web de código abierto (Apache-2.0) para Active Directory, Samba AD y
OpenLDAP. Puede [probarla con un solo comando de Docker](../installation.md) y comprobar por sí
mismo la regla de protección de administradores.
