---
title: Cómo permitir que el soporte técnico restablezca contraseñas de Active Directory sin RSAT
parent: Blog
grand_parent: Español
nav_order: 1
lang: es
description: >-
  Cuatro formas de delegar el restablecimiento de contraseñas al soporte técnico —delegación de OU,
  un servidor de salto (jump host), PowerShell y una herramienta web— y la única regla de seguridad
  que todas deben cumplir.
---

# Cómo permitir que el soporte técnico restablezca contraseñas de Active Directory sin RSAT

Restablecer contraseñas es la tarea más habitual del soporte técnico y, al mismo tiempo, lo que menos
conviene conceder a la ligera. Quien puede restablecer una contraseña puede, en la práctica, iniciar
sesión con esa cuenta. Así que la verdadera pregunta no es «cómo permito que el soporte técnico
restablezca contraseñas», sino «cómo les permito restablecer contraseñas *ordinarias* sin que puedan
restablecer también la de un administrador».

Estas son cuatro formas de hacerlo, de la más integrada a la más independiente, y el compromiso que
conlleva cada una.

## Opción 1: Delegación de control en Active Directory

Active Directory lo trae integrado. Haga clic derecho en una unidad organizativa (OU), ejecute el
**Asistente para delegación de control**, elija un grupo como `Helpdesk` y conceda *Restablecer
contraseñas de usuario y forzar el cambio de contraseña en el siguiente inicio de sesión* en esa OU.

- **A favor:** el propio directorio lo aplica. Sin software adicional, ni una cuenta con permisos
  amplios en medio. La delegación se limita al ámbito de la OU, de modo que el soporte técnico puede
  tocar `ou=Staff`, pero no `ou=Admins`.
- **A favor:** los administradores quedan protegidos automáticamente. El mecanismo **AdminSDHolder /
  SDProp** de AD retira los permisos delegados de las cuentas privilegiadas (Domain Admins y el resto
  de los grupos protegidos) aproximadamente una vez por hora, por lo que una delegación de
  restablecimiento de contraseñas simplemente no se les aplica.
- **En contra:** sigue necesitando **RSAT** (Usuarios y equipos de Active Directory) en una máquina
  Windows unida al dominio, o una herramienta que utilice esa misma delegación. Quien trabaje desde
  un Mac, desde casa o desde una tableta queda fuera.
- **En contra:** las reglas residen en el árbol de OU, así que responder a «¿qué puede restablecer
  esta persona?» implica leer las ACL de varias OU.

Si solo usa AD y el soporte técnico ya dispone de RSAT en un equipo unido al dominio, esta suele ser
la respuesta correcta. Todo lo que sigue existe para los casos en los que ese supuesto no se cumple.

## Opción 2: RSAT en un servidor de salto (jump host)

Mantenga la delegación de la Opción 1, pero en lugar de instalar RSAT en cada equipo de soporte
técnico, instálelo en un único **servidor de salto (jump host)** —un servidor unido al dominio al
que el soporte técnico accede por RDP.

- **A favor:** una sola máquina que parchear y auditar; la delegación la sigue aplicando el directorio.
- **En contra:** una sesión RDP en un servidor unido al dominio tiene una superficie mayor que una
  página web y, además, hay que licenciar y mantener ese servidor.

## Opción 3: PowerShell detrás de un endpoint restringido

Envuelva `Set-ADAccountPassword` en un script y expóngalo mediante **endpoints restringidos de
PowerShell** (JEA — Just Enough Administration), de modo que el soporte técnico ejecute *solo* ese
comando, *solo* contra las OU permitidas, bajo una identidad de servicio.

- **A favor:** muy acotado; todo queda registrado; no se entregan permisos amplios a ninguna persona.
- **En contra:** pasa a desarrollar y mantener software. Las configuraciones de rol de JEA, la
  autoprotección («no permitas que esto restablezca a un administrador»), el registro de auditoría:
  todo corre por su cuenta escribirlo y probarlo. Es un proyecto real, no un cambio de configuración.

## Opción 4: Una herramienta web con su propio modelo de permisos

Una consola basada en navegador (ManageEngine ADManager Plus, Adaxes o herramientas de código abierto
como [Nelsar.Axia](https://github.com/Nelsar/Axia)) se conecta al directorio con una **cuenta de
servicio** y decide por sí misma quién puede hacer qué: los grupos del directorio se asignan a roles
y los roles a permisos.

- **A favor:** sin RSAT, sin máquina unida al dominio, funciona desde cualquier navegador. Un único
  lugar donde responder «¿qué puede hacer esta persona?». Por lo general funciona tanto en AD *como*
  en OpenLDAP.
- **A favor:** estas herramientas también cubren lo que las opciones 1–3 no ofrecen fácilmente:
  restablecimientos masivos, un generador de nombres de usuario, un registro de auditoría que también
  anota los intentos rechazados.
- **En contra, y es el punto importante:** el directorio deja de proteger a sus administradores,
  porque cada cambio llega como la cuenta de servicio, que puede modificar a cualquiera. **Esa
  protección debe reconstruirse ahora dentro de la herramienta.** AdminSDHolder deja de ayudarle aquí.

## La regla que todas las opciones deben cumplir

Elija lo que elija, hay una invariante que debe mantenerse: **quien puede restablecer contraseñas
no debe poder restablecer la contraseña de un administrador** e iniciar sesión como él.

- Las opciones 1 y 2 lo obtienen gratis gracias a AdminSDHolder.
- Las opciones 3 y 4 tienen que aplicarlo por sí mismas. La herramienta debe comprobar, en cada
  restablecimiento, que el destino no tenga más privilegios que quien llama —medido tanto en los
  propios roles de la herramienta *como* en los grupos protegidos del directorio.

Merece la pena probarlo directamente. En cualquier herramienta que evalúe, cree una cuenta de soporte
técnico que pueda restablecer contraseñas y luego intente restablecer con ella la contraseña de un
Domain Admin. Si se lo permite, la herramienta no le está protegiendo —y algunas lo hacen, sobre todo
con un administrador ascendido recientemente. Active Directory solo marca las cuentas protegidas
mediante SDProp aproximadamente una vez por hora, y Samba AD no las marca en absoluto a menos que la
herramienta resuelva los grupos protegidos por sí misma.

## Cuál elegir

| | Requiere RSAT | Protege a los administradores | Funciona desde cualquier navegador | Para AD + OpenLDAP |
| --- | --- | --- | --- | --- |
| Delegación de OU | sí | sí (AdminSDHolder) | no | solo AD |
| Servidor de salto (jump host) | sí (un equipo) | sí | por RDP | solo AD |
| PowerShell + JEA | no | lo construye usted | no | solo AD |
| Herramienta web | no | debe hacerlo la herramienta | sí | normalmente sí |

Si solo utiliza AD y ya tiene RSAT desplegado, use la delegación. Si el soporte técnico trabaja con
dispositivos mixtos, o usa OpenLDAP o Samba AD, o necesita operaciones masivas y un registro de
auditoría de los intentos rechazados, una herramienta web es la opción práctica —simplemente
verifique la regla de protección de administradores antes de confiar en ella.

---

Nelsar.Axia es una interfaz web de código abierto (Apache-2.0) para Active Directory y OpenLDAP, y de
ella procede la prueba de «intentar restablecer la contraseña de un administrador» mencionada arriba:
su entorno de demostración incluye una cuenta que puede hacer todo *excepto* tocar a un
administrador protegido. Puede [probarla con un único comando de Docker](../installation.md) contra
un directorio de demostración, o leer cómo [protege a los administradores y asigna roles desde los
grupos del directorio](../access-control.md).
