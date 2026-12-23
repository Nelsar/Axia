---
title: "Establecer una contraseña de Active Directory por LDAP: unicodePwd frente a userPassword"
parent: Blog
grand_parent: Español
nav_order: 4
lang: es
description: >-
  Establecer una contraseña de Active Directory por LDAP: por qué userPassword guarda texto plano
  y no cambia nada, cómo funciona unicodePwd (entrecomillado, UTF-16LE, sobre TLS) y qué
  significan unwillingToPerform y constraintViolation.
---

# Establecer una contraseña de Active Directory por LDAP: unicodePwd frente a userPassword

Escribió una nueva contraseña en el atributo `userPassword` de un usuario por LDAP. El servidor
devolvió éxito. El usuario sigue iniciando sesión con su contraseña *anterior* y la nueva queda
almacenada en el directorio en texto plano. O bien probó con `unicodePwd` y obtuvo
`unwillingToPerform` o `constraintViolation`, sin ninguna explicación.

Esta es una de las formas más habituales de fallar al cambiar contraseñas por LDAP en Active
Directory. La versión corta: **AD no establece contraseñas a través de `userPassword`. Utiliza
`unicodePwd`, con una codificación exacta y únicamente sobre una conexión cifrada.** Aquí tiene el
panorama completo, incluidos los errores y por qué ocurre cada uno.

## Por qué `userPassword` no cambia una contraseña de AD

En OpenLDAP, `userPassword` es *el* atributo de contraseña y (con una política de hashing)
escribir en él establece la contraseña de la cuenta. Ese hábito se traslada directamente a Active
Directory, donde silenciosamente hace lo incorrecto.

En AD, `userPassword` es, de forma predeterminada, un **atributo de cadena ordinario**. A menos
que `dSHeuristics` del dominio active `fUserPwdSupport`, escribir en él:

- **no** cambia la contraseña con la que inicia sesión la cuenta, y
- almacena el nuevo valor como **texto plano** en el objeto, legible por cualquiera que pueda leer
  el atributo.

Así que la escritura «tiene éxito», el inicio de sesión no cambia y ha filtrado una contraseña en el
directorio. Es lo peor de ambos mundos y ningún error le avisa.

## La forma correcta: `unicodePwd`

Active Directory establece las contraseñas mediante el atributo **`unicodePwd`**, y es estricto
en dos aspectos: la codificación y la conexión.

**La codificación.** El valor es la contraseña **entrecomillada con comillas dobles** y luego
codificada en **UTF-16LE** (little-endian). En .NET esto es `Encoding.Unicode`:

```csharp
// Restablecimiento de administrador: un MODIFY que hace REPLACE de unicodePwd.
byte[] value = Encoding.Unicode.GetBytes($"\"{password}\"");
// p. ej., new DirectoryAttributeModification {
//   Name = "unicodePwd",
//   Operation = DirectoryAttributeOperation.Replace,
//   [ value ] }
```

Las comillas forman parte del valor, no de la sintaxis: si las olvida, AD lo rechaza. La
codificación es específicamente UTF-16LE; UTF-8 no sirve.

**La conexión.** AD acepta `unicodePwd` **únicamente a través de un canal cifrado** — LDAPS o LDAP
con StartTLS. Sobre una conexión LDAP sin cifrar responde `unwillingToPerform` y no cambia nada.
Esto es deliberado: la contraseña viaja por la red dentro de la petición de modificación, por lo que
AD se niega a transportarla en claro.

**Restablecimiento frente a cambio de autoservicio.** Existen dos modalidades:

- **Un administrador que restablece la contraseña de alguien** envía un único `REPLACE` de
  `unicodePwd` con el nuevo valor entrecomillado.
- **Un usuario que cambia su propia contraseña** envía un MODIFY con dos operaciones: un `DELETE` del
  valor entrecomillado anterior y un `ADD` del nuevo. Esto demuestra que conoce la contraseña actual
  y respeta la antigüedad mínima de la contraseña, que un restablecimiento omite.

## OpenLDAP lo hace distinto: la operación extendida Password Modify

Si su código se comunica tanto con AD como con OpenLDAP, tenga en cuenta que la vía correcta en
OpenLDAP **no** es en absoluto escribir un atributo. Es la **operación extendida Password Modify**
(RFC 3062): se le solicita al servidor que establezca la contraseña, y este calcula su hash y la
almacena según su propia política. Escribir `userPassword` directamente en OpenLDAP sin un overlay
de hashing almacena la contraseña sin cifrar: la misma trampa del texto plano, desde el otro lado.

Así que «establecer una contraseña LDAP» tiene dos implementaciones correctas, y se elige según el
directorio.

## Cómo saber con qué directorio se está comunicando

No lo adivine a partir de la configuración: pregúntele al servidor. Lea el **root DSE**:

- Active Directory anuncia el OID de capacidad **`1.2.840.113556.1.4.800`** en
  `supportedCapabilities`. Si está presente, utilice `unicodePwd`.
- Los servidores compatibles con Password Modify incluyen **`1.3.6.1.4.1.4203.1.11.1`** en
  `supportedExtension`. Si aparece ahí (y la capacidad de AD no está), utilice la operación
  extendida.

Si ninguno está presente, no recurra a escribir `userPassword`: estaría escribiendo texto plano.
Es mejor fallar de forma explícita que almacenar una contraseña en claro.

## Los errores y qué significan

| Resultado LDAP | Código | Qué suele significar |
| --- | --- | --- |
| `unwillingToPerform` | 53 | Envió `unicodePwd` por una conexión sin cifrar. Use LDAPS o StartTLS. |
| `constraintViolation` | 19 | La contraseña infringió la política: demasiado corta, sin complejidad suficiente, en el historial o por debajo de la antigüedad mínima. Muéstrelo claramente como «contraseña rechazada», no como «error del directorio». |
| éxito, pero el inicio de sesión no cambia | — | Escribió `userPassword` en AD. Cambie a `unicodePwd`. |
| `insufficientAccessRights` | 50 | Es posible que la cuenta de enlace (bind) no pueda restablecer a este usuario. En un restablecimiento, es un problema de ACL/delegación. |

Una herramienta que valga la pena convierte `constraintViolation` en un mensaje tipo 400 («esa
contraseña no está permitida») en lugar de un fallo impreciso, porque es un error del usuario, no
una caída del servicio.

## Hacerlo una vez, correctamente

Este es exactamente el tipo de detalle que merece escribirse una sola vez, detrás de una interfaz,
y nunca más en cada punto de llamada. [Nelsar.Axia](https://github.com/Nelsar/Axia) (el proyecto al
que pertenece este blog) decide entre `unicodePwd` y Password Modify a partir del root DSE, envía el
valor entrecomillado en UTF-16LE sobre una conexión cifrada, se niega a escribir contraseña alguna si
ninguna capacidad está presente y traduce `constraintViolation` en un claro «contraseña rechazada».
El mismo flujo de restablecimiento funciona entonces contra Windows AD, Samba AD y OpenLDAP sin que
el invocador sepa con cuál está hablando; consulte
[qué lee y escribe Axia en cada directorio](../directories.md).

---

Nelsar.Axia es una interfaz web de código abierto (Apache-2.0) para Active Directory, Samba AD y
OpenLDAP. Puede [probarlo con un solo comando de Docker](../installation.md) y ver cómo un
restablecimiento de contraseña llega al lugar correcto.
