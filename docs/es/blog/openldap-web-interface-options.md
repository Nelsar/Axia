---
title: "Una interfaz web para OpenLDAP: comparativa de opciones"
parent: Blog
grand_parent: Español
nav_order: 2
lang: es
description: >-
  Comparativa de las interfaces web para OpenLDAP — phpLDAPadmin, LDAP Account Manager y
  herramientas con cuenta de servicio — agrupadas según quién inicia sesión y quién aplica los
  permisos.
---

# Una interfaz web para OpenLDAP: comparativa de opciones

OpenLDAP incluye `ldapsearch`, `ldapmodify` y un archivo de configuración. Eso es suficiente para
poner en marcha un directorio y demasiado complejo para entregárselo a quien restablece contraseñas
un martes cualquiera. Por eso, la mayoría de los equipos opta por una interfaz web. Hay varias, y no
son simples variantes de una misma idea; se diferencian en lo que más importa: **con qué identidad
inicia sesión la herramienta y, por lo tanto, quién aplica los permisos.**

Esa única decisión determina lo segura que es la herramienta y hasta dónde puede llegar. Esta guía
recorre las opciones reales para administrar OpenLDAP desde un navegador, agrupadas según esa
distinción.

## Primero, qué puede significar «interfaz web para OpenLDAP»

Bajo esa misma expresión se esconden tres tareas distintas:

1. **Un editor de árbol** — explorar y editar entradas y atributos LDAP sin procesar, a bajo nivel.
2. **Un gestor de cuentas** — usuarios, grupos y el ciclo de vida diario, con LDAP oculto detrás de
   formularios.
3. **Un portal de autoservicio** — permitir que las personas restablezcan su propia contraseña o
   actualicen sus propios datos.

Elija las herramientas según la tarea, no según el logotipo. Y una opción muy popular ni siquiera es
web: **Apache Directory Studio** es una excelente aplicación de escritorio basada en Eclipse, no una
herramienta de navegador; conviene saberlo para no ponerse a buscar una versión web que no existe.

## Herramientas que inician sesión como el usuario

Con estas herramientas, cada persona se autentica en el directorio con su *propio* DN, y las propias
reglas de acceso de OpenLDAP (`olcAccess`) deciden qué puede ver y modificar. La herramienta no
mantiene privilegios permanentes. Este es el modelo más seguro: no hay ninguna cuenta intermedia
que, en caso de verse comprometida, entregue el control del directorio.

- **phpLDAPadmin** — el clásico editor de árbol sin procesar. Muestra el directorio tal cual es,
  atributo por atributo, y resulta imbatible para inspeccionar el esquema o corregir una entrada
  puntual. También acusa el paso del tiempo, y su edición libre facilita cometer errores. Es una
  herramienta para usuarios avanzados, no algo para entregar al equipo de soporte.
- **LDAP Account Manager (LAM)** — centrado en cuentas: usuarios, grupos y equipos, con formularios
  adaptados al esquema en lugar de atributos en bruto. La edición gratuita cubre la administración
  diaria; la edición de pago Pro añade autoservicio y otras funciones. Si utiliza OpenLDAP puro y se
  maneja con soltura escribiendo reglas `olcAccess`, LAM le ofrece una interfaz web limpia **sin
  ningún intermediario con privilegios**, lo que es estrictamente más seguro que cualquier opción de
  la sección siguiente.
- **LDAP User Manager / FusionDirectory** — respectivamente, una herramienta ligera de autoservicio
  y cuentas, y una suite de identidades más pesada basada en complementos. Merece la pena revisar
  ambas si lo que busca es autoservicio o una plataforma IAM completa.

El coste de este modelo es la otra cara de su seguridad: los permisos viven en reglas `olcAccess`
sobre el árbol del directorio. Son potentes pero difíciles de leer, un error en su orden concede en
silencio más acceso del previsto y responder a «¿qué puede hacer esta persona?» obliga a
reconstruirlo a partir de varias reglas.

## Herramientas que inician sesión con una cuenta de servicio

Aquí la herramienta se enlaza al directorio una vez, mediante una única cuenta de servicio con
permisos amplios, y decide *por sí misma* quién puede hacer qué. Las personas inician sesión en la
herramienta, no directamente en el directorio.

- **[Nelsar.Axia](https://github.com/Nelsar/Axia)** (el proyecto al que pertenece este blog) forma
  parte de este grupo, al igual que productos comerciales como Adaxes y ManageEngine ADManager Plus.
  Los grupos del directorio se asignan a roles, los roles a un conjunto de permisos, y los permisos
  se comprueban en cada petición.

¿Por qué elegir este modelo si, por defecto, ofrece menos seguridad?

- **Abarca varios directorios.** Una misma instancia puede administrar OpenLDAP *y* Active Directory
  (y Samba AD) con los mismos roles y la misma interfaz. Una herramienta que inicia sesión como el
  usuario queda atada a la autenticación de un único directorio.
- **Los permisos giran en torno a las personas, no al árbol.** «Los miembros de este grupo obtienen
  este rol» es más fácil de razonar que unas ACL repartidas por distintas OU.
- **Puede hacer cosas que un cliente ligero no puede:** aprovisionamiento masivo, un generador de
  nombres de usuario y un registro de auditoría que guarda los intentos *denegados*, no solo los
  cambios.
- **Una API.** Los scripts de alta y baja llaman a un endpoint REST documentado en lugar de tener
  que automatizar LDAP directamente.

Y la contrapartida, dicha sin rodeos: en cuanto una cuenta de servicio con privilegios se interpone
entre las personas y el directorio, **el directorio deja de protegerle frente a una escalada de
privilegios, y es la herramienta quien debe reconstruir esa protección.** La regla más importante —
quien puede restablecer contraseñas no debe poder restablecer la de un administrador — pasa a ser
responsabilidad de la aplicación, no de OpenLDAP. Conviene comprobarlo antes de confiar en cualquier
herramienta de este tipo; consulte [cómo delegar los restablecimientos de contraseña de forma
segura](helpdesk-reset-ad-password-without-rsat.md).

## Comparativa directa

| | Inicia sesión como | Ideal para | También AD | Registro de auditoría | API REST |
| --- | --- | --- | --- | --- | --- |
| phpLDAPadmin | el usuario | edición directa del árbol, trabajo con el esquema | vía LDAP | no | no |
| LDAP Account Manager | el usuario | gestión de cuentas en OpenLDAP | limitado | no | no |
| FusionDirectory | un DN gestor | IAM completo, muchos complementos | parcial | básico | no |
| Apache Directory Studio | el usuario (aplicación de escritorio) | desarrolladores, inspección en profundidad | sí | no | no |
| Nelsar.Axia | una cuenta de servicio | AD + OpenLDAP, delegación basada en roles | sí | sí (incluidos rechazos) | sí |

## Cómo elegir

- **Ejecuta OpenLDAP puro y redacta reglas `olcAccess` con soltura.** Utilice **LAM**. El
  directorio sigue siendo el único punto de aplicación de permisos y no hay ningún intermediario con
  privilegios que proteger.
- **Necesita inspeccionar entradas sin procesar y el esquema.** **phpLDAPadmin**, o **Apache
  Directory Studio** en el escritorio.
- **Administra tanto AD como OpenLDAP, quiere delegar por grupos en lugar de por ACL y necesita un
  registro de auditoría de rechazos y una API.** Una herramienta con cuenta de servicio como
  **Nelsar.Axia** se gana su sitio, siempre que verifique su protección de administradores antes de
  pasar a producción.

No existe una única respuesta válida, y esa es la conclusión honesta: la herramienta adecuada depende
de si quiere que sea el directorio o la aplicación quien haga cumplir sus permisos.

---

Nelsar.Axia es una interfaz web de código abierto (Apache-2.0) para Active Directory y OpenLDAP.
Puede [probarlo con un solo comando de Docker](../installation.md) contra un OpenLDAP de
demostración, o leer cómo [asigna roles a partir de los grupos del directorio y protege a los
administradores](../access-control.md).
