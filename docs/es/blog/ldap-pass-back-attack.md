---
title: El ataque LDAP pass-back y cómo defender una consola web
parent: Blog
grand_parent: Español
nav_order: 6
lang: es
description: >-
  El ataque LDAP pass-back explicado: cómo hacer que una impresora o consola web entregue su
  contraseña de bind almacenada y la regla que lo detiene: volver a introducir la contraseña
  cuando cambia el endpoint o el cifrado.
---

# El ataque LDAP pass-back y cómo defender una consola web

Cualquier cosa que se conecte a un directorio en tu nombre —una impresora multifunción, un NAS, una
consola web— almacena una cuenta de bind: un nombre de usuario y una contraseña que usa para
comunicarse con LDAP. El **ataque LDAP pass-back** vuelve esa credencial almacenada en tu contra. No
robas la contraseña; haces que el dispositivo te la entregue a *ti*.

Es más conocido en impresoras de oficina, donde resulta casi trivial. Se aplica, sin cambios, a
cualquier aplicación web que almacene una conexión a un directorio, incluidas las que tú construyes.
Así es como funciona y la única regla que lo detiene.

## El clásico: una impresora con libreta de direcciones LDAP

Una impresora en red con «escanear a correo electrónico» suele tener una libreta de direcciones LDAP.
En su página de administración configuras un servidor LDAP, un bind DN y una contraseña de bind para
que pueda buscar direcciones. El campo de contraseña, como es natural, nunca muestra el valor
almacenado.

El ataque: abre esa página de administración (las impresoras suelen estar sin autenticación o usar
una contraseña predeterminada), cambia la **dirección del servidor LDAP** por una máquina que tú
controlas y deja todo lo demás igual. Luego provoca una búsqueda en la libreta de direcciones. La
impresora se conecta a *tu* máquina y realiza un **simple bind**: envía el bind DN y la contraseña
almacenados, en texto claro, al host que acabas de indicar. Ejecutas un listener LDAP desechable y
lees las credenciales directamente de la red.

La contraseña a la que nunca tuviste acceso acaba de venir hacia ti, porque el dispositivo hará
bind contra cualquier host que se le indique, con lo que tenga almacenado.

## El mismo ataque en una consola web

Una consola web que administra AD u OpenLDAP almacena lo mismo: host del directorio, puerto, modo de
cifrado, el DN de una cuenta de servicio y su contraseña. La contraseña se almacena cifrada en
reposo y la interfaz nunca la devuelve. Parece seguro.

No lo es si la consola permite que alguien **cambie el host manteniendo la contraseña almacenada**.
Apunta la conexión a un servidor controlado por el atacante, deja la contraseña intacta, dispara
cualquier operación que se conecte y el servidor realizará un simple bind a la nueva dirección,
enviando la contraseña de la cuenta de servicio exactamente igual que hizo la impresora.

«Pero solo un administrador puede editar las conexiones». Es cierto, y aun así importa, por dos
razones:

- **Una sesión robada no debería convertirse en acceso permanente.** El token de un administrador puede
  durar una hora; la contraseña de la cuenta de servicio dura años y suele tener *más* permisos que el
  administrador. Convertir un token de una hora en la credencial de larga duración del directorio es
  una gran escalada de privilegios.
- **Mínimo privilegio.** No todos los administradores de la aplicación deberían poder exfiltrar la
  cuenta de bind que alcanza a todo el directorio.

## Las dos variantes que hay que cerrar

Hay dos formas de hacer que la contraseña salga, y una defensa tiene que cubrir ambas:

1. **Un nuevo endpoint.** La conexión está a punto de alcanzar un host (o puerto, principal o de
   conmutación por error) al que nunca antes había llegado. Ese es el ataque de la impresora.
2. **Quitar el cifrado.** El host sigue siendo el mismo, pero se desactiva TLS. Ahora el siguiente
   bind envía la contraseña en texto plano por la red, legible por cualquiera que pueda observarla.
   Mismo resultado, distinta puerta.

## La regla que lo detiene

Dicho sin rodeos: **si una conexión está a punto de ir a algún lugar donde nunca ha estado, o de
dejar de estar cifrada, la contraseña de bind debe introducirse de nuevo —y solo alguien que ya la
conozca puede introducirla.**

En otras palabras, mantener la contraseña almacenada solo está permitido cuando el destino y la
protección no cambian. En cuanto cualquiera de los dos cambia, el secreto almacenado no puede
reutilizarse; quien realiza el cambio tiene que proporcionar la contraseña, que un atacante que
redirige el host no tiene. En código son dos comprobaciones antes de guardar una conexión:

```text
keepsStoredPassword = (no new password supplied) AND (a password is stored)

if keepsStoredPassword AND wouldReachNewEndpoint(host, port, failoverHosts):
    reject — "enter the bind password to point this at a new server"

if keepsStoredPassword AND wouldDropEncryption(security):
    reject — "enter the bind password to send it over an unencrypted connection"
```

Quitar un host de conmutación por error o reordenar los hosts no requiere contraseña: no se alcanza
nada nuevo. Añadir cualquier host o puerto que no estuviera antes, sí.

## Defender también las impresoras

La regla de la consola es para el software que construyes o eliges. Para los dispositivos que ya
están en tu red:

- Dale a cada dispositivo una **cuenta de bind dedicada y con mínimos privilegios**: de solo lectura,
  limitada a lo que necesita y nunca administrador de dominio. Si se filtra, el radio de impacto es
  pequeño.
- Exige **LDAPS o StartTLS** y deshabilita simple bind sobre LDAP sin cifrar, para que una búsqueda
  no pueda degradarse a texto claro.
- **Bloquea la interfaz de administración del dispositivo:** cambia las contraseñas
  predeterminadas, coloca la gestión en un segmento al que los usuarios no puedan llegar y no la
  expongas.
- Prioriza directorios que admitan **channel binding y firma** para que un bind no pueda
  retransmitirse con tanta facilidad.

La idea central: una credencial de bind almacenada es tan segura como tu capacidad para impedir que
quien la guarda haga bind hacia un lugar nuevo.

## Hacerlo una vez, correctamente

[Nelsar.Axia](https://github.com/Nelsar/Axia) (el proyecto al que pertenece este blog) aplica
exactamente la regla anterior: una conexión de directorio que vaya a alcanzar un nuevo host o puerto,
o a la que se le quite el cifrado, no puede conservar su contraseña de bind almacenada; tienes que volver a
introducirla, lo que solo puede hacer alguien que la conozca. La contraseña se almacena con
AES-GCM, la API nunca la devuelve y el cambio queda registrado en el registro de auditoría. Consulta
[cómo se conecta Axia a los directorios](../directories.md) y
[su control de acceso](../access-control.md).

---

Nelsar.Axia es una interfaz web de código abierto (Apache-2.0) para Active Directory, Samba AD y
OpenLDAP. Puedes [probarlo con un solo comando de Docker](../installation.md).
