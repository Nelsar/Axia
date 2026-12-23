---
title: "Autenticación LDAP bien hecha: las trampas en las que se suele caer"
parent: Blog
grand_parent: Español
nav_order: 8
lang: es
description: >-
  Las trampas al autenticar usuarios contra Active Directory y LDAP — búsqueda y posterior bind
  (search-then-bind), la omisión de autenticación con contraseña vacía, TLS, autorización desde
  grupos, recomprobación de la sesión y límites contra fuerza bruta — y cuándo usar OIDC en su
  lugar.
---

# Autenticación LDAP bien hecha: las trampas en las que se suele caer

Autenticar usuarios contra Active Directory o LDAP parece un problema resuelto: hacer bind con su
nombre de usuario y contraseña, y listo. Lo está, y existen alrededor de media docena de formas de
hacerlo sutilmente mal, dos de las cuales permiten directamente omitir la autenticación. Esta es la
lista de trampas, extraída de construir el inicio de sesión de una consola de directorio que tiene
que acertar siempre.

## Trampa 1: construir el DN en lugar de buscarlo

El atajo tentador consiste en convertir directamente el identificador de inicio de sesión en un DN —
`uid=<login>,ou=people,dc=example,dc=org` — y hacer bind con él. Esto deja de funcionar en cuanto
los usuarios están repartidos en más de una OU y acopla su aplicación a la estructura del
directorio.

El patrón correcto es **search-then-bind** (buscar y luego hacer bind):

1. Haga bind con una **cuenta de servicio** con pocos privilegios y **busque** al usuario por su
   identificador de inicio de sesión con un filtro configurado como
   `(&(objectClass=person)(uid={0}))` (o `sAMAccountName` en AD).
2. Tome el **DN** del único resultado obtenido y **vuelva a hacer bind** como ese DN con la
   contraseña del usuario.

La búsqueda es lo que asigna un identificador escrito por una persona a la entrada real, esté donde
esté. Dos precauciones para el filtro: debe devolver **exactamente una** entrada (cero o varias →
rechazar) y el identificador que sustituya debe ir **escapado** (RFC 4515) para que un `*` o un `(`
no convierta el filtro en «coincidir con cualquiera».

## Trampa 2: la contraseña vacía que deja entrar a todo el mundo

Esta es una omisión directa de la autenticación, y resulta muy fácil desplegarla por descuido.

En LDAP, una petición bind con un DN pero con una **contraseña vacía** es un *unauthenticated bind*
(bind sin autenticar, RFC 4513). Muchos servidores la aceptan como una sesión **anónima**, que
tiene éxito. De modo que si su código hace «bind como el DN del usuario con lo que haya escrito» y
el usuario (o un atacante) envía una **contraseña vacía**, el bind puede **tener éxito**, y un código
ingenuo lo interpreta como «autenticado».

La solución es una línea que no debe omitir: **rechace cualquier contraseña vacía antes siquiera de
llamar a bind.** No confíe en que el directorio la rechace — algunos no lo hacen.

## Trampa 3: enviar la contraseña en texto plano

La contraseña del usuario viaja dentro de la petición bind. Sobre LDAP sin cifrar, cualquiera en el
trayecto puede leerla. **Exija LDAPS o StartTLS** para todo el intercambio —tanto la búsqueda con la
cuenta de servicio *como* el bind del usuario— y verifique el certificado del servidor. «Estamos en la
red interna» no es una respuesta válida; es precisamente en la red interna donde se capturan
credenciales.

## Trampa 4: autenticar sin autorizar

La autenticación indica *quién* es alguien. No indica qué puede hacer. El error habitual consiste en
tratar «el bind tuvo éxito» como «esta persona tiene permiso para entrar», cuando la verdadera
pregunta es «¿pertenece esta persona al grupo que concede el acceso?».

Así que resuelva la **pertenencia a grupos** tras la autenticación y compruébela. Y aquí aparece una
peculiaridad del directorio: en OpenLDAP, el atributo `memberOf` del usuario suele estar vacío, por
lo que comprobar la pertenencia contra él no deja pasar silenciosamente a *nadie* — o, peor aún, si
invierte la lógica, a todo el mundo. En su lugar, resuelva los grupos buscando desde el lado del
grupo; consulte [por qué memberOf está vacío en OpenLDAP](openldap-memberof-empty.md). Base la
autorización en la pertenencia a grupos que haya resuelto realmente, no en un atributo que puede no
mantenerse actualizado.

## Trampa 5: la sesión sobrevive al estado del directorio

Usted autentica una vez y emite un token — una cookie, un JWT — válido durante, digamos, 60 minutos.
Pero el estado del directorio cambia *durante* esa hora: se deshabilita a alguien o se le retira del
grupo que le permitía entrar. Si el token por sí solo decide el acceso, un empleado despedido sigue
trabajando hasta que caduca.

Por ello, **vuelva a comprobar contra el directorio en un intervalo corto** (una comprobación en
caché de 30 segundos es un buen equilibrio): ¿sigue habilitada la cuenta?, ¿sigue en los grupos
adecuados? Tenga en cuenta que «deshabilitado» se expresa de forma distinta en cada directorio — el
bit `ACCOUNTDISABLE` en `userAccountControl` o un `accountExpires` vencido en AD,
`pwdAccountLockedTime` con ppolicy de OpenLDAP, `loginDisabled` en eDirectory — así que compruebe el
que corresponda al directorio que esté utilizando.

## Trampa 6: fuerza bruta y la denegación de servicio por bloqueo

El inicio de sesión con contraseña invita a probar combinaciones, y cada una de las defensas obvias
tiene su trampa:

- Un límite de tasa **por IP** hace poco frente a intentos repartidos entre muchas direcciones, y cada
  intento que reenvía al directorio es un bind real que acerca la cuenta al bloqueo propio del
  directorio. Por tanto, añada un límite **por cuenta** *por debajo* del umbral de bloqueo del
  directorio (por ejemplo, 5 fallos en 15 minutos) y rechace nuevos intentos antes de que lleguen al
  directorio. Así, los intentos a través de su aplicación no podrán bloquear la cuenta en el propio
  directorio.
- Pero un límite por cuenta es en sí mismo una pequeña **denegación de servicio**: un atacante puede
  impedir que alguien inicie sesión agotando sus intentos. Manténgalo acotado (una ventana corta,
  solo en su aplicación, sin bloqueo en el directorio, sin tocar las sesiones activas) y devuelva la
  **misma respuesta** para una contraseña incorrecta y para un usuario inexistente, de modo que el
  límite no se convierta en una vía para enumerar qué cuentas existen.

## Cuándo no autenticar con contraseña en absoluto

El flujo de contraseñas más seguro es el que no se ejecuta. Si puede, delegue el inicio de sesión en
un proveedor de identidad mediante **OpenID Connect** — Entra ID, AD FS, Keycloak — y deje que se
encargue de la contraseña, el MFA y el acceso condicional. Su aplicación deja por completo de recibir
las contraseñas de los operadores y sigue obteniendo la **autorización** de los grupos del
directorio. Identifique al usuario mediante un identificador estable almacenado en el directorio
(`objectSid`, `objectGUID`, `LDAP_ID` de Keycloak), nunca por correo electrónico ni por nombre, que
pueden cambiar o reasignarse. Un directorio que utiliza SSO puede entonces desactivar por completo el
inicio de sesión con contraseña: un segundo factor que el formulario de contraseña rodea no protege
nada.

## Hacerlo una vez, correctamente

[Nelsar.Axia](https://github.com/Nelsar/Axia) (el proyecto al que pertenece este blog) autentica a
sus operadores de esta forma: search-then-bind con cuenta de servicio, rechazo de contraseñas vacías
antes del bind, TLS obligatorio, autorización a partir de grupos del directorio resueltos en lugar
de confiar en `memberOf`, recomprobación cada 30 segundos que cierra la sesión si la cuenta se
deshabilita, y un límite de inicio de sesión por cuenta por debajo del propio del directorio. El
inicio de sesión con OpenID Connect figura en la [hoja de ruta](https://github.com/Nelsar/Axia/blob/main/ROADMAP.md).
Consulte [su control de acceso](../access-control.md) para ver cómo los roles provienen de los grupos.

---

Nelsar.Axia es una interfaz web de código abierto (Apache-2.0) para Active Directory, Samba AD y
OpenLDAP. Puede [probarlo con un solo comando de Docker](../installation.md).
