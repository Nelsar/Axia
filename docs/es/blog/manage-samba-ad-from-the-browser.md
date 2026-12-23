---
title: Administrar Samba AD desde el navegador
parent: Blog
grand_parent: Español
nav_order: 3
lang: es
description: >-
  Administrar un dominio Samba AD desde una interfaz web — samba-tool, RSAT y herramientas LDAP —
  y las tres particularidades de Samba que todas deben gestionar, incluido por qué los nuevos
  administradores quedan desprotegidos sin SDProp.
---

# Administrar Samba AD desde el navegador

Un controlador de dominio de Samba Active Directory se comporta como Active Directory ante
cualquier cosa que se conecte a él: mismo esquema, mismo Kerberos, mismo LDAP. Ese es precisamente
el propósito de Samba AD, y también la razón por la que administrarlo desde un navegador resulta
discretamente incómodo: las herramientas que asumen *Windows* AD funcionan en su mayoría, las que
asumen *OpenLDAP* en su mayoría no, y unos pocos detalles propios de Samba toman a todos por
sorpresa.

Esta guía recorre las formas reales de administrar un dominio Samba AD —usuarios, grupos,
restablecimientos de contraseña— desde una interfaz web, y los tres escollos que aparecen sin
importar cuál elija.

## Las opciones integradas no son web

La administración propia de Samba es por línea de comandos y Windows:

- **`samba-tool`** se ejecuta en el propio controlador de dominio. Es completa y automatizable
  mediante scripts —`samba-tool user create`, `samba-tool group addmembers`, `samba-tool user
  setpassword`— y es exactamente lo que no quiere entregarle al equipo de soporte técnico.
- **RSAT (Active Directory Users and Computers)** se conecta a un DC de Samba desde una máquina
  Windows unida al dominio, porque Samba AD habla los mismos protocolos. La delegación se
  configura con `samba-tool dsacl set` o mediante ADUC, igual que en Windows. Funciona bien, pero
  es una herramienta de escritorio para Windows, por lo que el equipo de soporte necesita un equipo
  Windows unido al dominio, que suele ser precisamente lo que un entorno Samba sobre Linux intentaba
  evitar.

Ninguna de las dos es un navegador. Para tener una interfaz web se recurre a una herramienta LDAP o
a una aplicación de gestión, y ahí es donde empiezan a importar las particularidades de Samba.

## Herramientas web LDAP frente a Samba AD

Las herramientas web como phpLDAPadmin o LDAP Account Manager pueden apuntar a un DC de Samba por
LDAP, pero Samba AD tiene **forma de AD, no de OpenLDAP**, así que los valores predeterminados de
OpenLDAP no sirven. Hay tres cosas que hacen tropezar a la gente —y son las mismas tres que
cualquier herramienta, incluida una que usted desarrolle, tiene que hacer bien:

1. **Debe conectarse sobre TLS.** Samba rechaza por defecto un enlace simple sobre LDAP sin cifrar
   (`ldap server require strong auth = yes`). Por tanto, la herramienta tiene que usar **LDAPS o
   StartTLS**, y debe confiar en el certificado de Samba —que en una instalación limpia es
   autofirmado, generado en el primer arranque y válido únicamente para el propio nombre del
   servidor. Conéctese usando ese nombre exacto y confíe en su `ca.pem`, o proporcione a Samba un
   certificado de su propia CA.
2. **Una contraseña no es un atributo normal.** Como en Windows AD, una contraseña de Samba AD se
   establece escribiendo `unicodePwd` sobre una conexión cifrada, no escribiendo `userPassword`. Una
   herramienta que escriba `userPassword` (la costumbre de OpenLDAP) parecerá tener éxito y no
   cambiará nada. Además, un restablecimiento no invalida la contraseña anterior de inmediato: Samba
   acepta la anterior durante `old password allowed period` minutos, 60 por defecto.
3. **El estado de la cuenta vive en `userAccountControl`**, el campo de bits de AD, no en un
   atributo `ppolicy` de OpenLDAP. Deshabilitar o habilitar una cuenta significa cambiar un bit allí.

phpLDAPadmin le mostrará encantado el árbol en bruto, con sus trampas y todo; LAM tiene soporte
para Samba, pero se siente más cómodo con OpenLDAP. Ambos pueden funcionar: simplemente estará
haciendo usted mismo la contabilidad específica de AD.

## La trampa de protección de administradores exclusiva de Samba

Esta merece su propia sección, porque es un agujero de seguridad real y casi nada advierte sobre
él.

En Windows AD, un proceso en segundo plano llamado **SDProp** marca `adminCount=1` en los miembros
de Domain Admins y los demás grupos protegidos, aproximadamente una vez por hora. Muchas
herramientas usan esa marca como su definición de «este es un administrador protegido, no deje que
soporte técnico lo toque».

**Samba nunca ejecuta SDProp.** Un administrador creado después de aprovisionar el dominio nunca
queda marcado ([bug 13954 de Samba](https://bugzilla.samba.org/show_bug.cgi?id=13954)). Por eso,
cualquier herramienta que base su protección en `adminCount` tratará a sus administradores recién
ascendidos como usuarios ordinarios, y cualquiera con permiso para restablecer contraseñas podrá
restablecer la de ellos.

La solución, que la herramienta debe hacer por usted, es dejar de confiar en `adminCount` y en su
lugar resolver los grupos protegidos **por su SID bien conocido** y recorrer la cadena de
pertenencia que informa el propio directorio. Si está evaluando cualquier herramienta web frente a
Samba AD, pruebe exactamente esto: cree un nuevo administrador e intente luego restablecer su
contraseña desde una cuenta de nivel de soporte técnico. Si se lo permite, la herramienta depende de
una marca que Samba nunca aplicó.

## Dónde encaja una herramienta web multidirectorio

Si quiere una interfaz web de navegador sin ningún equipo Windows, que gestione por usted los tres
escollos anteriores y que pueda administrar Samba AD *y* Windows AD *y* OpenLDAP con un mismo
conjunto de roles, ese es el nicho de una aplicación de gestión como
[Nelsar.Axia](https://github.com/Nelsar/Axia) (el proyecto al que pertenece este blog). Trata a un
DC de Samba como Active Directory, se conecta por LDAPS, escribe `unicodePwd` y busca los grupos
protegidos por SID en lugar de por `adminCount`; además, su CI se ejecuta contra un controlador de
dominio Samba 4.22 real en cada cambio, de modo que esas suposiciones se prueban realmente.

La contrapartida es la habitual en esta clase de herramientas: se enlaza con una cuenta de servicio y
aplica los permisos ella misma, así que gana roles basados en grupos, un registro de auditoría y una
API, pero la tarea de proteger a sus administradores pasa del directorio a la aplicación. Consulte
[cómo delegar restablecimientos de contraseña de forma segura](helpdesk-reset-ad-password-without-rsat.md)
y [las opciones de interfaz web para OpenLDAP](openldap-web-interface-options.md) para ver el
panorama completo.

## Cara a cara

| | Navegador | Sin equipo Windows | Gestiona unicodePwd / TLS por usted | Protege nuevos admins sin SDProp |
| --- | --- | --- | --- | --- |
| `samba-tool` | no (CLI en el DC) | sí | n/a | lo automatiza con scripts |
| RSAT / ADUC | no (escritorio Windows) | no | sí | sí (en Windows), n/a para el propio de Samba |
| phpLDAPadmin / LAM | sí | sí | lo hace a mano | no, salvo que implemente la comprobación |
| Herramienta multidirectorio | sí | sí | sí | solo si resuelve los grupos por SID |

## Cómo elegir

- **Scripting y automatización en el DC:** `samba-tool`.
- **Ya usa equipos Windows unidos al dominio y está cómodo en ADUC:** RSAT funciona contra Samba AD
  sin cambios.
- **Quiere un navegador, sin Windows, y especialmente si también administra Windows AD u OpenLDAP:**
  una herramienta web multidirectorio —pero verifique la escritura de `unicodePwd` y la protección de
  administradores por SID antes de confiarle los restablecimientos de contraseña.

---

Nelsar.Axia es una interfaz web de código abierto (Apache-2.0) para Active Directory, Samba AD y
OpenLDAP. Puede [probarlo con un solo comando de Docker](../installation.md) o leer [qué lee y
escribe en cada directorio](../directories.md), incluidas las particularidades de Samba.
