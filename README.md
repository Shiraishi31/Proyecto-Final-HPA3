# Proyecto Final HPA III - Sistema Financiero

**Estudiante:** Christian Arce y Johandry Gonzales
**Universidad Tecnológica de Panamá**
**Materia:** Herramientas de Programación Aplicada III

Este es mi proyecto final. Es un sistema financiero web hecho en C# con ASP.NET Core MVC y MySQL. Sirve para llevar el catálogo de cuentas y el Diario General de una empresa, y con esos datos saca el Estado de Resultados y el Balance General. Los informes se pueden descargar en PDF firmados digitalmente por el Gerente Financiero.

![Inicio del sistema](capturas/02-inicio.png)

## Requisitos del proyecto

Lo que pedía el proyecto y cómo lo resolví:

- **Login:** se entra con usuario o correo y contraseña. Si se equivoca 5 veces la cuenta se bloquea 15 minutos, y si pasa 30 minutos sin hacer nada la sesión se cierra sola.
- **CRUD de usuarios:** se pueden crear, ver, editar y desactivar usuarios. Un usuario que ya tiene actividad en el sistema no se puede borrar, solo desactivar.
- **Roles y permisos:** cada rol tiene permisos por módulo (ver, crear, editar y eliminar). Hay cuatro roles: Administrador, Gerente Financiero, Contador y Auditor.
- **Catálogo de cuentas:** cada cuenta tiene código, nombre, clase (1 a 7), naturaleza y cuenta superior. Se guarda quién la registró y cuándo.
- **Diario General:** los asientos se registran por partida doble, o sea que el debe tiene que ser igual al haber. Las transacciones no se borran, se anulan con un motivo.
- **Estado de Resultados:** usa solo las cuentas de las clases 4, 5, 6 y 7.
- **Balance General:** usa las clases 1, 2 y 3 y comprueba que Activo = Pasivo + Patrimonio.
- **Firma del Gerente Financiero:** el gerente autoriza los informes con su contraseña y el sistema los firma digitalmente. Si alguien cambia un dato después de la firma, el informe queda en "Falta por permiso" y el PDF sale con la marca FALTA FIRMA.
- **Informes en PDF/A:** los tres informes (Diario General, Estado de Resultados y Balance General) se generan en PDF/A con la firma digital incluida.
- **Bitácora de auditoría (audit trail):** se guarda quién hizo cada cambio, cuándo, desde qué IP y cómo estaba el dato antes y después.
- **Conexión mediante una clase:** `SistemaFinanciero/Core/Conexion.cs`
- **Clase para sanitizar y validar datos:** `SistemaFinanciero/Core/Validador.cs`
- **Control de errores:** `SistemaFinanciero/Core/ManejadorErrores.cs`
- **Interfaces para la parte de criptografía:** `SistemaFinanciero/Interfaces/IServicioCriptografico.cs`
- **Programación en capas:** controladores, servicios y modelos (se explica más abajo).

## Tecnologías

- C# con ASP.NET Core MVC (.NET 10)
- MySQL 8
- Visual Studio 2026
- Paquetes NuGet: MySqlConnector, BCrypt.Net-Next y System.Security.Cryptography.Pkcs

## Requisitos para instalarlo

- Windows 10 u 11 con al menos 4 GB de RAM (para programar en Visual Studio mejor 16 GB).
- Visual Studio 2026 con la carga de trabajo "Desarrollo de ASP.NET y web".
- MySQL Server 8 y MySQL Workbench.

## Cómo instalarlo

1. Descargar o clonar el repositorio:
   ```
   git clone https://github.com/Shiraishi31/Proyecto-Final-HPA3.git
   ```
2. Abrir MySQL Workbench, ir a **File > Open SQL Script**, abrir `SistemaFinanciero/database/sistema_financiero.sql` y ejecutarlo con el botón del rayo. Eso crea la base de datos con todo.
3. En `SistemaFinanciero/appsettings.json`, en la parte de `BaseDatos`, poner la contraseña de MySQL en `"Clave"`.
4. Abrir `SistemaFinanciero.sln` con Visual Studio y darle a F5. La primera vez se tarda un poco porque descarga los paquetes NuGet.
5. Se abre el navegador en `http://localhost:5080`.

Usuarios de prueba que crea el script:

- admin / Admin123* (Administrador)
- gerente / Gerente123* (Gerente Financiero)
- contador / Contador123* (Contador)
- auditor / Auditor123* (Auditor)

## Base de datos

El script está en [`SistemaFinanciero/database/sistema_financiero.sql`](SistemaFinanciero/database/sistema_financiero.sql). Crea la base `sistema_financiero` con 14 tablas, 5 triggers y datos de prueba (el catálogo de cuentas, los usuarios y 11 asientos de noviembre de 2026).

Las tablas están divididas así:

- **Seguridad:** usuarios, roles, modulos, rol_permisos y usuario_roles
- **Contabilidad:** clases_cuenta, cuentas, periodos, asientos y asiento_detalles
- **Cierre y firmas:** certificados, cierres y cierre_firmas
- **Auditoría:** audit_logs

Los triggers no dejan borrar asientos ni modificar la bitácora o las firmas, aunque se intente directamente en MySQL. También hay restricciones CHECK para que un asiento no se pueda guardar si no cuadra.

Diagrama entidad-relación:

![Diagrama entidad-relación](docs/diagramas/13_entidad_relacion.png)

## Programación en capas

El proyecto está separado en capas y cada una solo llama a la de abajo:

```
Controllers  ->  Servicios  ->  Modelos  ->  Core/Conexion.cs  ->  MySQL
```

- `Controllers` y `Views`: la capa de presentación. Los controladores reciben lo que hace el usuario y las vistas (.cshtml) tienen el HTML de cada pantalla.
- `Servicios`: la capa de negocio, donde están las reglas (partida doble, no borrar usuarios con actividad, anular asientos, firmar informes).
- `Modelos`: la capa de datos, que es la única que tiene consultas SQL.
- `Core`: clases que usan todas las capas, como la conexión, el validador, la auditoría y el manejo de errores.
- `Seguridad` e `Interfaces`: el hash de contraseñas, la firma digital y los certificados.
- `Informes`: la parte que genera los PDF.

## Capturas

**Inicio de sesión**

![Login](capturas/01-login.png)

**Usuarios y roles**

![Usuarios](capturas/03-usuarios.png)

![Permisos de un rol](capturas/04-roles-permisos.png)

**Catálogo de cuentas**

![Catálogo de cuentas](capturas/05-catalogo-cuentas.png)

**Registrar un asiento.** Si el debe y el haber no son iguales, el sistema avisa que no cuadra y no deja guardarlo.

![Nuevo asiento](capturas/06-nuevo-asiento.png)

![Asiento que no cuadra](capturas/07-asiento-no-cuadra.png)

**Diario General.** El asiento anulado se queda en la lista con su estado, no se borra.

![Diario General](capturas/08-diario-general.png)

**Informes financieros**

![Informes](capturas/09-informes.png)

![Estado de Resultados](capturas/10-estado-resultados.png)

![Balance General](capturas/11-balance-general.png)

**Cierre y firma del Gerente Financiero**

![Autorizar cierre](capturas/12-autorizar-cierre.png)

![Firmas válidas](capturas/13-firmas-validas.png)

**Cuando se cambia un dato después de la firma**, el informe queda en "Falta por permiso":

![Falta por permiso](capturas/14-falta-por-permiso.png)

**PDF firmado y PDF con FALTA FIRMA**

![PDF del Balance General firmado](capturas/15-pdf-balance-firmado.png)

![PDF con marca de agua FALTA FIRMA](capturas/16-pdf-falta-firma.png)

**Bitácora de auditoría**

![Bitácora](capturas/17-auditoria.png)

![Detalle de un cambio](capturas/18-auditoria-detalle.png)

## Documentación

La documentación UML completa (requisitos, casos de uso, diagramas y diccionario de datos) está en [`docs/Documentacion_UML_Sistema_Financiero.docx`](docs/Documentacion_UML_Sistema_Financiero.docx), y los diagramas en imagen están en [`docs/diagramas`](docs/diagramas).
