-- =====================================================================
--  SISTEMA FINANCIERO - Diario General, Catálogo de Cuentas e Informes
--  Universidad Tecnológica de Panamá - Herramienta de Programación Aplicada III
--
--  Script de creación de la base de datos (MySQL 8 / MariaDB 10.4+)
--  Se ejecuta completo en MySQL Workbench (File > Open SQL Script y luego
--  el botón del rayo). La aplicación en C# (ASP.NET Core) se conecta a esta base.
--
--  Contenido:
--    1. Base de datos
--    2. Seguridad: usuarios, roles, módulos, permisos
--    3. Contabilidad: clases, catálogo de cuentas, períodos, asientos
--    4. Cierre y firmas digitales: certificados, cierres, firmas
--    5. Trazabilidad: audit_logs (bitácora inmutable)
--    6. Triggers de protección
--    7. Datos iniciales (roles, usuarios, catálogo)
--    8. Datos de demostración (asientos de noviembre 2026)
-- =====================================================================

DROP DATABASE IF EXISTS sistema_financiero;
CREATE DATABASE sistema_financiero
  CHARACTER SET utf8mb4
  COLLATE utf8mb4_unicode_ci;
USE sistema_financiero;

SET NAMES utf8mb4;
SET time_zone = '-05:00';

-- =====================================================================
-- 2. SEGURIDAD
-- =====================================================================

CREATE TABLE usuarios (
  id                INT UNSIGNED NOT NULL AUTO_INCREMENT,
  nombre            VARCHAR(80)  NOT NULL COMMENT 'Nombre(s) del usuario',
  apellido          VARCHAR(80)  NOT NULL COMMENT 'Apellido(s) del usuario',
  usuario           VARCHAR(30)  NOT NULL COMMENT 'Nombre de inicio de sesión (único)',
  email             VARCHAR(120) NOT NULL COMMENT 'Correo electrónico (único)',
  password_hash     VARCHAR(255) NOT NULL COMMENT 'Hash bcrypt de la contraseña',
  activo            TINYINT(1)   NOT NULL DEFAULT 1 COMMENT '1 = puede iniciar sesión, 0 = desactivado (borrado lógico)',
  intentos_fallidos TINYINT UNSIGNED NOT NULL DEFAULT 0 COMMENT 'Intentos de login fallidos consecutivos',
  bloqueado_hasta   DATETIME     NULL COMMENT 'Bloqueo temporal por intentos fallidos',
  ultimo_acceso     DATETIME     NULL COMMENT 'Fecha y hora del último inicio de sesión',
  created_by        INT UNSIGNED NULL COMMENT 'Usuario que lo registró',
  created_at        DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
  updated_by        INT UNSIGNED NULL COMMENT 'Último usuario que lo modificó',
  updated_at        DATETIME     NULL DEFAULT NULL ON UPDATE CURRENT_TIMESTAMP,
  PRIMARY KEY (id),
  UNIQUE KEY uq_usuarios_usuario (usuario),
  UNIQUE KEY uq_usuarios_email (email),
  CONSTRAINT fk_usuarios_created_by FOREIGN KEY (created_by) REFERENCES usuarios (id),
  CONSTRAINT fk_usuarios_updated_by FOREIGN KEY (updated_by) REFERENCES usuarios (id)
) ENGINE=InnoDB COMMENT='Usuarios administrativos del sistema';

CREATE TABLE roles (
  id          INT UNSIGNED NOT NULL AUTO_INCREMENT,
  nombre      VARCHAR(60)  NOT NULL COMMENT 'Nombre del rol (único)',
  descripcion VARCHAR(255) NULL,
  es_sistema  TINYINT(1)   NOT NULL DEFAULT 0 COMMENT '1 = rol protegido, no se puede eliminar',
  created_by  INT UNSIGNED NULL,
  created_at  DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
  updated_by  INT UNSIGNED NULL,
  updated_at  DATETIME     NULL DEFAULT NULL ON UPDATE CURRENT_TIMESTAMP,
  PRIMARY KEY (id),
  UNIQUE KEY uq_roles_nombre (nombre),
  CONSTRAINT fk_roles_created_by FOREIGN KEY (created_by) REFERENCES usuarios (id),
  CONSTRAINT fk_roles_updated_by FOREIGN KEY (updated_by) REFERENCES usuarios (id)
) ENGINE=InnoDB COMMENT='Roles: agrupan permisos sobre los módulos';

CREATE TABLE modulos (
  id          INT UNSIGNED NOT NULL AUTO_INCREMENT,
  clave       VARCHAR(30)  NOT NULL COMMENT 'Identificador usado en el código (ej. diario)',
  nombre      VARCHAR(60)  NOT NULL,
  descripcion VARCHAR(255) NULL,
  orden       TINYINT UNSIGNED NOT NULL DEFAULT 0 COMMENT 'Orden en el menú',
  PRIMARY KEY (id),
  UNIQUE KEY uq_modulos_clave (clave)
) ENGINE=InnoDB COMMENT='Módulos del sistema sobre los que se otorgan permisos';

CREATE TABLE rol_permisos (
  rol_id         INT UNSIGNED NOT NULL,
  modulo_id      INT UNSIGNED NOT NULL,
  puede_ver      TINYINT(1) NOT NULL DEFAULT 0,
  puede_crear    TINYINT(1) NOT NULL DEFAULT 0,
  puede_editar   TINYINT(1) NOT NULL DEFAULT 0,
  puede_eliminar TINYINT(1) NOT NULL DEFAULT 0 COMMENT 'En el diario significa ANULAR',
  PRIMARY KEY (rol_id, modulo_id),
  CONSTRAINT fk_rp_rol    FOREIGN KEY (rol_id)    REFERENCES roles (id),
  CONSTRAINT fk_rp_modulo FOREIGN KEY (modulo_id) REFERENCES modulos (id)
) ENGINE=InnoDB COMMENT='Alcance de cada rol: qué puede hacer en cada módulo';

CREATE TABLE usuario_roles (
  usuario_id   INT UNSIGNED NOT NULL,
  rol_id       INT UNSIGNED NOT NULL,
  asignado_por INT UNSIGNED NULL,
  asignado_at  DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  PRIMARY KEY (usuario_id, rol_id),
  CONSTRAINT fk_ur_usuario FOREIGN KEY (usuario_id)   REFERENCES usuarios (id),
  CONSTRAINT fk_ur_rol     FOREIGN KEY (rol_id)       REFERENCES roles (id),
  CONSTRAINT fk_ur_asig    FOREIGN KEY (asignado_por) REFERENCES usuarios (id)
) ENGINE=InnoDB COMMENT='Un usuario puede tener varios roles';

-- =====================================================================
-- 3. CONTABILIDAD
-- =====================================================================

CREATE TABLE clases_cuenta (
  id                  TINYINT UNSIGNED NOT NULL COMMENT 'Número de clase (1 a 7)',
  nombre              VARCHAR(60) NOT NULL,
  estado_financiero   ENUM('BALANCE','RESULTADOS') NOT NULL COMMENT 'Informe en el que se presenta',
  naturaleza          ENUM('DEUDORA','ACREEDORA') NOT NULL COMMENT 'Naturaleza normal de la clase',
  PRIMARY KEY (id)
) ENGINE=InnoDB COMMENT='Clases del catálogo: 1-3 Balance General, 4-7 Estado de Resultados';

CREATE TABLE cuentas (
  id                 INT UNSIGNED NOT NULL AUTO_INCREMENT,
  codigo             VARCHAR(20)  NOT NULL COMMENT 'Código contable; el primer dígito es la clase',
  nombre             VARCHAR(120) NOT NULL,
  clase_id           TINYINT UNSIGNED NOT NULL,
  naturaleza         ENUM('DEUDORA','ACREEDORA') NOT NULL,
  padre_id           INT UNSIGNED NULL COMMENT 'Cuenta de agrupación superior',
  acepta_movimientos TINYINT(1)   NOT NULL DEFAULT 1 COMMENT '0 = cuenta de grupo (no recibe asientos)',
  descripcion        VARCHAR(255) NULL,
  activo             TINYINT(1)   NOT NULL DEFAULT 1,
  created_by         INT UNSIGNED NOT NULL COMMENT 'Usuario que registró la cuenta',
  created_at         DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP COMMENT 'Fecha en que se registró',
  updated_by         INT UNSIGNED NULL,
  updated_at         DATETIME     NULL DEFAULT NULL ON UPDATE CURRENT_TIMESTAMP,
  PRIMARY KEY (id),
  UNIQUE KEY uq_cuentas_codigo (codigo),
  KEY ix_cuentas_clase (clase_id),
  CONSTRAINT fk_cuentas_clase   FOREIGN KEY (clase_id)   REFERENCES clases_cuenta (id),
  CONSTRAINT fk_cuentas_padre   FOREIGN KEY (padre_id)   REFERENCES cuentas (id),
  CONSTRAINT fk_cuentas_created FOREIGN KEY (created_by) REFERENCES usuarios (id),
  CONSTRAINT fk_cuentas_updated FOREIGN KEY (updated_by) REFERENCES usuarios (id)
) ENGINE=InnoDB COMMENT='Catálogo de cuentas';

CREATE TABLE periodos (
  id           INT UNSIGNED NOT NULL AUTO_INCREMENT,
  nombre       VARCHAR(60) NOT NULL COMMENT 'Ej. Noviembre 2026',
  fecha_inicio DATE NOT NULL,
  fecha_fin    DATE NOT NULL,
  estado       ENUM('ABIERTO','AUTORIZADO') NOT NULL DEFAULT 'ABIERTO',
  created_by   INT UNSIGNED NOT NULL,
  created_at   DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  PRIMARY KEY (id),
  UNIQUE KEY uq_periodos_rango (fecha_inicio, fecha_fin),
  CONSTRAINT ck_periodos_fechas CHECK (fecha_fin >= fecha_inicio),
  CONSTRAINT fk_periodos_created FOREIGN KEY (created_by) REFERENCES usuarios (id)
) ENGINE=InnoDB COMMENT='Períodos contables que el Gerente Financiero autoriza';

CREATE TABLE asientos (
  id               INT UNSIGNED NOT NULL AUTO_INCREMENT,
  numero           INT UNSIGNED NOT NULL COMMENT 'Número correlativo del asiento',
  fecha            DATE         NOT NULL,
  concepto         VARCHAR(255) NOT NULL,
  referencia       VARCHAR(60)  NULL COMMENT 'Factura, cheque, depósito, etc.',
  total_debe       DECIMAL(15,2) NOT NULL DEFAULT 0.00,
  total_haber      DECIMAL(15,2) NOT NULL DEFAULT 0.00,
  estado           ENUM('REGISTRADO','ANULADO') NOT NULL DEFAULT 'REGISTRADO',
  motivo_anulacion VARCHAR(255) NULL,
  anulado_por      INT UNSIGNED NULL,
  anulado_at       DATETIME     NULL,
  created_by       INT UNSIGNED NOT NULL COMMENT 'Usuario que registró la transacción',
  created_at       DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
  updated_by       INT UNSIGNED NULL,
  updated_at       DATETIME     NULL DEFAULT NULL ON UPDATE CURRENT_TIMESTAMP,
  PRIMARY KEY (id),
  UNIQUE KEY uq_asientos_numero (numero),
  KEY ix_asientos_fecha (fecha),
  CONSTRAINT ck_asientos_cuadre CHECK (total_debe = total_haber),
  CONSTRAINT fk_asientos_created FOREIGN KEY (created_by)  REFERENCES usuarios (id),
  CONSTRAINT fk_asientos_updated FOREIGN KEY (updated_by)  REFERENCES usuarios (id),
  CONSTRAINT fk_asientos_anulado FOREIGN KEY (anulado_por) REFERENCES usuarios (id)
) ENGINE=InnoDB COMMENT='Diario General: encabezado de cada transacción (no se eliminan, se anulan)';

CREATE TABLE asiento_detalles (
  id          INT UNSIGNED NOT NULL AUTO_INCREMENT,
  asiento_id  INT UNSIGNED NOT NULL,
  linea       SMALLINT UNSIGNED NOT NULL COMMENT 'Orden de la línea dentro del asiento',
  cuenta_id   INT UNSIGNED NOT NULL,
  descripcion VARCHAR(255) NULL,
  debe        DECIMAL(15,2) NOT NULL DEFAULT 0.00,
  haber       DECIMAL(15,2) NOT NULL DEFAULT 0.00,
  PRIMARY KEY (id),
  KEY ix_detalles_cuenta (cuenta_id),
  CONSTRAINT ck_detalles_positivos CHECK (debe >= 0 AND haber >= 0),
  CONSTRAINT ck_detalles_un_lado   CHECK ((debe > 0 AND haber = 0) OR (haber > 0 AND debe = 0)),
  CONSTRAINT fk_detalles_asiento FOREIGN KEY (asiento_id) REFERENCES asientos (id),
  CONSTRAINT fk_detalles_cuenta  FOREIGN KEY (cuenta_id)  REFERENCES cuentas (id)
) ENGINE=InnoDB COMMENT='Líneas (debe / haber) de cada asiento';

-- =====================================================================
-- 4. CIERRE Y FIRMAS DIGITALES
-- =====================================================================

CREATE TABLE certificados (
  id             INT UNSIGNED NOT NULL AUTO_INCREMENT,
  tipo           ENUM('SISTEMA','USUARIO') NOT NULL,
  usuario_id     INT UNSIGNED NULL COMMENT 'Titular del certificado (NULL = sistema)',
  sujeto         VARCHAR(255) NOT NULL COMMENT 'Nombre distinguido (CN, O, OU...)',
  certificado_pem TEXT        NOT NULL COMMENT 'Certificado X.509 público en formato PEM',
  huella_sha256  CHAR(64)     NOT NULL COMMENT 'Huella digital del certificado',
  valido_desde   DATETIME     NOT NULL,
  valido_hasta   DATETIME     NOT NULL,
  activo         TINYINT(1)   NOT NULL DEFAULT 1,
  created_at     DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
  PRIMARY KEY (id),
  UNIQUE KEY uq_certificados_huella (huella_sha256),
  CONSTRAINT fk_certificados_usuario FOREIGN KEY (usuario_id) REFERENCES usuarios (id)
) ENGINE=InnoDB COMMENT='Certificados X.509 (OpenSSL). La llave privada se guarda cifrada en storage/certs';

CREATE TABLE cierres (
  id                 INT UNSIGNED NOT NULL AUTO_INCREMENT,
  periodo_id         INT UNSIGNED NOT NULL,
  autorizado_por     INT UNSIGNED NOT NULL COMMENT 'Gerente Financiero que firmó',
  certificado_id     INT UNSIGNED NOT NULL,
  fecha_autorizacion DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
  declaracion        VARCHAR(255) NOT NULL COMMENT 'Texto aceptado al autorizar',
  ip_address         VARCHAR(45)  NULL,
  vigente            TINYINT(1)   NOT NULL DEFAULT 1 COMMENT '0 = reemplazado por una nueva autorización',
  PRIMARY KEY (id),
  KEY ix_cierres_periodo (periodo_id, vigente),
  CONSTRAINT fk_cierres_periodo FOREIGN KEY (periodo_id)     REFERENCES periodos (id),
  CONSTRAINT fk_cierres_usuario FOREIGN KEY (autorizado_por) REFERENCES usuarios (id),
  CONSTRAINT fk_cierres_cert    FOREIGN KEY (certificado_id) REFERENCES certificados (id)
) ENGINE=InnoDB COMMENT='Evento de cierre: el Gerente Financiero autoriza los informes como veraces';

CREATE TABLE cierre_firmas (
  id          INT UNSIGNED NOT NULL AUTO_INCREMENT,
  cierre_id   INT UNSIGNED NOT NULL,
  informe     ENUM('DIARIO_GENERAL','ESTADO_RESULTADOS','BALANCE_GENERAL') NOT NULL,
  hash_sha256 CHAR(64)     NOT NULL COMMENT 'Hash de los datos del informe al momento de firmar',
  firma       TEXT         NOT NULL COMMENT 'Firma RSA-SHA256 en Base64',
  datos_json  LONGTEXT     NOT NULL COMMENT 'Copia de los datos firmados (permite ver qué cambió)',
  PRIMARY KEY (id),
  UNIQUE KEY uq_cierre_informe (cierre_id, informe),
  CONSTRAINT fk_firmas_cierre FOREIGN KEY (cierre_id) REFERENCES cierres (id)
) ENGINE=InnoDB COMMENT='Una firma digital por cada uno de los tres informes';

-- =====================================================================
-- 5. TRAZABILIDAD (AUDIT TRAIL)
-- =====================================================================

CREATE TABLE audit_logs (
  id          BIGINT UNSIGNED NOT NULL AUTO_INCREMENT COMMENT 'Identificador único',
  table_name  VARCHAR(64)  NOT NULL COMMENT 'Tabla afectada (ej. asientos, cuentas)',
  record_id   VARCHAR(64)  NULL COMMENT 'ID del registro afectado',
  action      VARCHAR(20)  NOT NULL COMMENT 'INSERT, UPDATE, DELETE, AUTHORIZE, ANULAR, LOGIN, LOGOUT, LOGIN_FALLIDO, EXPORTAR',
  old_values  JSON         NULL COMMENT 'Estado anterior del registro',
  new_values  JSON         NULL COMMENT 'Estado posterior del registro',
  user_id     INT UNSIGNED NULL COMMENT 'Usuario que realizó la acción',
  ip_address  VARCHAR(45)  NULL COMMENT 'Dirección IP de origen',
  user_agent  VARCHAR(255) NULL COMMENT 'Navegador utilizado',
  created_at  DATETIME(3)  NOT NULL DEFAULT CURRENT_TIMESTAMP(3) COMMENT 'Fecha y hora exacta',
  PRIMARY KEY (id),
  KEY ix_audit_tabla (table_name, record_id),
  KEY ix_audit_usuario (user_id),
  KEY ix_audit_fecha (created_at),
  CONSTRAINT fk_audit_usuario FOREIGN KEY (user_id) REFERENCES usuarios (id)
) ENGINE=InnoDB COMMENT='Bitácora de auditoría independiente e inmutable';

-- =====================================================================
-- 6. TRIGGERS DE PROTECCIÓN (reglas que ni siquiera un SQL directo puede saltar)
-- =====================================================================

DELIMITER $$

CREATE TRIGGER trg_audit_logs_no_update
BEFORE UPDATE ON audit_logs FOR EACH ROW
BEGIN
  SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'La bitácora de auditoría es inmutable: no se permite modificar registros.';
END$$

CREATE TRIGGER trg_audit_logs_no_delete
BEFORE DELETE ON audit_logs FOR EACH ROW
BEGIN
  SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'La bitácora de auditoría es inmutable: no se permite eliminar registros.';
END$$

CREATE TRIGGER trg_asientos_no_delete
BEFORE DELETE ON asientos FOR EACH ROW
BEGIN
  SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Las transacciones del Diario General no se eliminan; deben anularse.';
END$$

CREATE TRIGGER trg_cierre_firmas_no_update
BEFORE UPDATE ON cierre_firmas FOR EACH ROW
BEGIN
  SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Las firmas digitales no se pueden modificar.';
END$$

CREATE TRIGGER trg_cierre_firmas_no_delete
BEFORE DELETE ON cierre_firmas FOR EACH ROW
BEGIN
  SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Las firmas digitales no se pueden eliminar.';
END$$

DELIMITER ;

-- =====================================================================
-- 7. DATOS INICIALES
-- =====================================================================

-- Contraseñas iniciales (cámbielas después de instalar):
--   admin    / Admin123*
--   gerente  / Gerente123*
--   contador / Contador123*
--   auditor  / Auditor123*
INSERT INTO usuarios (id, nombre, apellido, usuario, email, password_hash, created_by, created_at) VALUES
 (1, 'Administrador', 'del Sistema', 'admin',    'admin@empresademo.com',    '$2y$10$lheK7EqA0gdRYkMF8wj4ReH5yuOpm4NTH/c8yMZ.2Lqy/GpBzpYo6', NULL, '2026-10-25 08:00:00'),
 (2, 'Gabriela',      'Ríos',        'gerente',  'gerente@empresademo.com',  '$2y$10$zejMZh89VBL7TnC5IpW94edXeBa3JbQHPo7IUZ6jUwy7xf.C7CPTu', 1,    '2026-10-25 08:05:00'),
 (3, 'Carlos',        'Pérez',       'contador', 'contador@empresademo.com', '$2y$10$ntYxgSXFeRbA.7YhuG/g7.mdV3xBUZGZwFHkO4LAXwrdtpA.i3K3e', 1,    '2026-10-25 08:10:00'),
 (4, 'Ana',           'Torres',      'auditor',  'auditor@empresademo.com',  '$2y$10$KSoQqYGizLZxT77Lh0DtmOmuMHWaUGZiTTPQMYMPF3GlfQkbQomc6', 1,    '2026-10-25 08:15:00');

INSERT INTO modulos (id, clave, nombre, descripcion, orden) VALUES
 (1, 'usuarios',  'Usuarios',            'Altas, actualizaciones y consultas de usuarios', 1),
 (2, 'roles',     'Roles y permisos',    'Definición del alcance de cada rol', 2),
 (3, 'cuentas',   'Catálogo de cuentas', 'Cuentas contables', 3),
 (4, 'diario',    'Diario General',      'Registro y anulación de transacciones', 4),
 (5, 'informes',  'Informes',            'Diario General, Estado de Resultados y Balance General en PDF', 5),
 (6, 'cierre',    'Cierre y firma',      'Períodos y autorización firmada de los informes', 6),
 (7, 'auditoria', 'Auditoría',           'Consulta de la bitácora de trazabilidad', 7);

INSERT INTO roles (id, nombre, descripcion, es_sistema, created_by) VALUES
 (1, 'Administrador',      'Control total del sistema', 1, 1),
 (2, 'Gerente Financiero', 'Revisa los informes y autoriza el cierre con su firma digital', 1, 1),
 (3, 'Contador',           'Mantiene el catálogo y registra transacciones en el Diario General', 0, 1),
 (4, 'Auditor',            'Consulta informes y la bitácora de auditoría (solo lectura)', 0, 1);

-- rol_id, modulo_id, ver, crear, editar, eliminar
INSERT INTO rol_permisos VALUES
 -- Administrador: control total
 (1,1,1,1,1,1),(1,2,1,1,1,1),(1,3,1,1,1,1),(1,4,1,1,1,1),(1,5,1,1,1,1),(1,6,1,1,1,1),(1,7,1,1,1,1),
 -- Gerente Financiero
 (2,3,1,0,0,0),(2,4,1,0,0,0),(2,5,1,0,0,0),(2,6,1,1,1,0),(2,7,1,0,0,0),
 -- Contador
 (3,3,1,1,1,0),(3,4,1,1,1,1),(3,5,1,0,0,0),(3,6,1,0,0,0),
 -- Auditor
 (4,3,1,0,0,0),(4,4,1,0,0,0),(4,5,1,0,0,0),(4,6,1,0,0,0),(4,7,1,0,0,0);

INSERT INTO usuario_roles (usuario_id, rol_id, asignado_por) VALUES
 (1,1,NULL),(2,2,1),(3,3,1),(4,4,1);

INSERT INTO clases_cuenta (id, nombre, estado_financiero, naturaleza) VALUES
 (1, 'Activo',                   'BALANCE',    'DEUDORA'),
 (2, 'Pasivo',                   'BALANCE',    'ACREEDORA'),
 (3, 'Patrimonio',               'BALANCE',    'ACREEDORA'),
 (4, 'Ingresos',                 'RESULTADOS', 'ACREEDORA'),
 (5, 'Costos',                   'RESULTADOS', 'DEUDORA'),
 (6, 'Gastos de operación',      'RESULTADOS', 'DEUDORA'),
 (7, 'Otros ingresos y gastos',  'RESULTADOS', 'DEUDORA');

INSERT INTO cuentas (id, codigo, nombre, clase_id, naturaleza, padre_id, acepta_movimientos, created_by, created_at) VALUES
 ( 1, '1',    'ACTIVO',                               1, 'DEUDORA',   NULL, 0, 1, '2026-10-25 09:00:00'),
 ( 2, '11',   'Activo corriente',                     1, 'DEUDORA',   1,    0, 1, '2026-10-25 09:00:00'),
 ( 3, '1101', 'Caja general',                         1, 'DEUDORA',   2,    1, 1, '2026-10-25 09:00:00'),
 ( 4, '1102', 'Banco Nacional - cuenta corriente',    1, 'DEUDORA',   2,    1, 1, '2026-10-25 09:00:00'),
 ( 5, '1103', 'Cuentas por cobrar - clientes',        1, 'DEUDORA',   2,    1, 1, '2026-10-25 09:00:00'),
 ( 6, '1104', 'Inventario de mercancía',              1, 'DEUDORA',   2,    1, 1, '2026-10-25 09:00:00'),
 ( 7, '12',   'Activo no corriente',                  1, 'DEUDORA',   1,    0, 1, '2026-10-25 09:00:00'),
 ( 8, '1201', 'Mobiliario y equipo',                  1, 'DEUDORA',   7,    1, 1, '2026-10-25 09:00:00'),
 ( 9, '1202', 'Depreciación acumulada - mobiliario',  1, 'ACREEDORA', 7,    1, 1, '2026-10-25 09:00:00'),
 (10, '2',    'PASIVO',                               2, 'ACREEDORA', NULL, 0, 1, '2026-10-25 09:00:00'),
 (11, '21',   'Pasivo corriente',                     2, 'ACREEDORA', 10,   0, 1, '2026-10-25 09:00:00'),
 (12, '2101', 'Cuentas por pagar - proveedores',      2, 'ACREEDORA', 11,   1, 1, '2026-10-25 09:00:00'),
 (13, '2102', 'ITBMS por pagar',                      2, 'ACREEDORA', 11,   1, 1, '2026-10-25 09:00:00'),
 (14, '2103', 'Salarios por pagar',                   2, 'ACREEDORA', 11,   1, 1, '2026-10-25 09:00:00'),
 (15, '22',   'Pasivo no corriente',                  2, 'ACREEDORA', 10,   0, 1, '2026-10-25 09:00:00'),
 (16, '2201', 'Préstamos bancarios a largo plazo',    2, 'ACREEDORA', 15,   1, 1, '2026-10-25 09:00:00'),
 (17, '3',    'PATRIMONIO',                           3, 'ACREEDORA', NULL, 0, 1, '2026-10-25 09:00:00'),
 (18, '31',   'Capital',                              3, 'ACREEDORA', 17,   0, 1, '2026-10-25 09:00:00'),
 (19, '3101', 'Capital social',                       3, 'ACREEDORA', 18,   1, 1, '2026-10-25 09:00:00'),
 (20, '3102', 'Utilidades retenidas',                 3, 'ACREEDORA', 18,   1, 1, '2026-10-25 09:00:00'),
 (21, '4',    'INGRESOS',                             4, 'ACREEDORA', NULL, 0, 1, '2026-10-25 09:00:00'),
 (22, '41',   'Ingresos operacionales',               4, 'ACREEDORA', 21,   0, 1, '2026-10-25 09:00:00'),
 (23, '4101', 'Ventas de mercancía',                  4, 'ACREEDORA', 22,   1, 1, '2026-10-25 09:00:00'),
 (24, '4102', 'Ingresos por servicios',               4, 'ACREEDORA', 22,   1, 1, '2026-10-25 09:00:00'),
 (25, '5',    'COSTOS',                               5, 'DEUDORA',   NULL, 0, 1, '2026-10-25 09:00:00'),
 (26, '51',   'Costo de ventas',                      5, 'DEUDORA',   25,   0, 1, '2026-10-25 09:00:00'),
 (27, '5101', 'Costo de mercancía vendida',           5, 'DEUDORA',   26,   1, 1, '2026-10-25 09:00:00'),
 (28, '6',    'GASTOS DE OPERACIÓN',                  6, 'DEUDORA',   NULL, 0, 1, '2026-10-25 09:00:00'),
 (29, '61',   'Gastos administrativos',               6, 'DEUDORA',   28,   0, 1, '2026-10-25 09:00:00'),
 (30, '6101', 'Sueldos y salarios',                   6, 'DEUDORA',   29,   1, 1, '2026-10-25 09:00:00'),
 (31, '6102', 'Alquiler de local',                    6, 'DEUDORA',   29,   1, 1, '2026-10-25 09:00:00'),
 (32, '6103', 'Servicios públicos',                   6, 'DEUDORA',   29,   1, 1, '2026-10-25 09:00:00'),
 (33, '6104', 'Gasto por depreciación',               6, 'DEUDORA',   29,   1, 1, '2026-10-25 09:00:00'),
 (34, '7',    'OTROS INGRESOS Y GASTOS',              7, 'DEUDORA',   NULL, 0, 1, '2026-10-25 09:00:00'),
 (35, '71',   'Gastos financieros',                   7, 'DEUDORA',   34,   0, 1, '2026-10-25 09:00:00'),
 (36, '7101', 'Comisiones bancarias',                 7, 'DEUDORA',   35,   1, 1, '2026-10-25 09:00:00'),
 (37, '7102', 'Intereses sobre préstamos',            7, 'DEUDORA',   35,   1, 1, '2026-10-25 09:00:00'),
 (38, '72',   'Otros ingresos',                       7, 'ACREEDORA', 34,   0, 1, '2026-10-25 09:00:00'),
 (39, '7201', 'Intereses ganados',                    7, 'ACREEDORA', 38,   1, 1, '2026-10-25 09:00:00');

-- =====================================================================
-- 8. DATOS DE DEMOSTRACIÓN (puede borrar esta sección si desea iniciar vacío)
-- =====================================================================

INSERT INTO periodos (id, nombre, fecha_inicio, fecha_fin, estado, created_by, created_at) VALUES
 (1, 'Noviembre 2026', '2026-11-01', '2026-11-30', 'ABIERTO', 2, '2026-10-30 10:00:00'),
 (2, 'Diciembre 2026', '2026-12-01', '2026-12-31', 'ABIERTO', 2, '2026-10-30 10:01:00');

INSERT INTO asientos (id, numero, fecha, concepto, referencia, total_debe, total_haber, estado, motivo_anulacion, anulado_por, anulado_at, created_by, created_at) VALUES
 ( 1,  1, '2026-11-01', 'Aporte inicial de capital de los socios',              'DEP-0001',   25000.00, 25000.00, 'REGISTRADO', NULL, NULL, NULL, 3, '2026-11-01 09:10:00'),
 ( 2,  2, '2026-11-03', 'Compra de mobiliario y equipo a crédito',              'FAC-A-1021',  4000.00,  4000.00, 'REGISTRADO', NULL, NULL, NULL, 3, '2026-11-03 10:20:00'),
 ( 3,  3, '2026-11-05', 'Compra de inventario de mercancía al contado',         'CHK-0001',    6000.00,  6000.00, 'REGISTRADO', NULL, NULL, NULL, 3, '2026-11-05 11:00:00'),
 ( 4,  4, '2026-11-10', 'Venta de mercancía al contado',                        'FV-0001',     8560.00,  8560.00, 'REGISTRADO', NULL, NULL, NULL, 3, '2026-11-10 15:30:00'),
 ( 5,  5, '2026-11-10', 'Costo de la mercancía vendida (FV-0001)',              'FV-0001',     4500.00,  4500.00, 'REGISTRADO', NULL, NULL, NULL, 3, '2026-11-10 15:35:00'),
 ( 6,  6, '2026-11-15', 'Pago de alquiler del local - noviembre',               'CHK-0002',    1200.00,  1200.00, 'REGISTRADO', NULL, NULL, NULL, 3, '2026-11-15 09:00:00'),
 ( 7,  7, '2026-11-15', 'Pago de alquiler del local - noviembre',               'CHK-0002',    1200.00,  1200.00, 'ANULADO', 'Registro duplicado del pago de alquiler (ver asiento N.º 6)', 3, '2026-11-15 09:20:00', 3, '2026-11-15 09:05:00'),
 ( 8,  8, '2026-11-20', 'Servicios de asesoría facturados a crédito',           'FV-0002',     2140.00,  2140.00, 'REGISTRADO', NULL, NULL, NULL, 3, '2026-11-20 14:00:00'),
 ( 9,  9, '2026-11-28', 'Pago de planilla de noviembre',                        'PLA-11',      2500.00,  2500.00, 'REGISTRADO', NULL, NULL, NULL, 3, '2026-11-28 16:00:00'),
 (10, 10, '2026-11-30', 'Comisiones bancarias del mes',                         'EST-11',        25.00,    25.00, 'REGISTRADO', NULL, NULL, NULL, 3, '2026-11-28 16:10:00'),
 (11, 11, '2026-11-30', 'Depreciación mensual de mobiliario (4,000 / 60 meses)', 'AJ-01',        66.67,    66.67, 'REGISTRADO', NULL, NULL, NULL, 3, '2026-11-28 16:20:00');

INSERT INTO asiento_detalles (asiento_id, linea, cuenta_id, descripcion, debe, haber) VALUES
 ( 1, 1,  4, 'Depósito del aporte de capital',      25000.00,     0.00),
 ( 1, 2, 19, 'Capital suscrito y pagado',               0.00, 25000.00),
 ( 2, 1,  8, 'Escritorios, sillas y computadoras',   4000.00,     0.00),
 ( 2, 2, 12, 'Proveedor Muebles del Istmo',             0.00,  4000.00),
 ( 3, 1,  6, 'Mercancía para la venta',              6000.00,     0.00),
 ( 3, 2,  4, 'Cheque N.º 0001',                         0.00,  6000.00),
 ( 4, 1,  4, 'Cobro de la venta',                    8560.00,     0.00),
 ( 4, 2, 23, 'Venta de mercancía',                      0.00,  8000.00),
 ( 4, 3, 13, 'ITBMS 7 %',                               0.00,   560.00),
 ( 5, 1, 27, 'Costo de lo vendido',                  4500.00,     0.00),
 ( 5, 2,  6, 'Salida de inventario',                    0.00,  4500.00),
 ( 6, 1, 31, 'Alquiler de noviembre',                1200.00,     0.00),
 ( 6, 2,  4, 'Cheque N.º 0002',                         0.00,  1200.00),
 ( 7, 1, 31, 'Alquiler de noviembre',                1200.00,     0.00),
 ( 7, 2,  4, 'Cheque N.º 0002',                         0.00,  1200.00),
 ( 8, 1,  5, 'Cliente Inversiones Bahía',            2140.00,     0.00),
 ( 8, 2, 24, 'Asesoría contable',                       0.00,  2000.00),
 ( 8, 3, 13, 'ITBMS 7 %',                               0.00,   140.00),
 ( 9, 1, 30, 'Planilla de noviembre',                2500.00,     0.00),
 ( 9, 2,  4, 'Transferencia de planilla',               0.00,  2500.00),
 (10, 1, 36, 'Cargos según estado de cuenta',          25.00,     0.00),
 (10, 2,  4, 'Débito bancario',                         0.00,    25.00),
 (11, 1, 33, 'Depreciación del mes',                   66.67,     0.00),
 (11, 2,  9, 'Depreciación acumulada',                  0.00,    66.67);

INSERT INTO audit_logs (table_name, record_id, action, old_values, new_values, user_id, ip_address, user_agent) VALUES
 ('sistema', NULL, 'INSERT', NULL, '{"evento": "Instalación de la base de datos y carga de datos iniciales"}', NULL, '127.0.0.1', 'script SQL');

-- Fin del script
