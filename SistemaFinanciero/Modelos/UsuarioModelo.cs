using SistemaFinanciero.Entidades;

namespace SistemaFinanciero.Modelos;

/// <summary>CAPA DE DATOS: usuarios, sus roles y sus permisos.</summary>
public sealed class UsuarioModelo : ModeloBase
{
    private static readonly string[] CamposEditables = { "nombre", "apellido", "usuario", "email", "password_hash", "activo", "updated_by" };

    public List<Usuario> Listar(string buscar = "", int? activo = null)
    {
        var sql = @"SELECT u.id, u.nombre, u.apellido, u.usuario, u.email, u.activo, u.ultimo_acceso, u.created_at,
                           GROUP_CONCAT(r.nombre ORDER BY r.nombre SEPARATOR ', ') AS roles
                      FROM usuarios u
                 LEFT JOIN usuario_roles ur ON ur.usuario_id = u.id
                 LEFT JOIN roles r ON r.id = ur.rol_id
                     WHERE 1 = 1";
        var p = new List<object?>();
        if (buscar != "")
        {
            sql += " AND (u.nombre LIKE ? OR u.apellido LIKE ? OR u.usuario LIKE ? OR u.email LIKE ?)";
            var like = $"%{buscar}%";
            p.AddRange(new object?[] { like, like, like, like });
        }
        if (activo != null)
        {
            sql += " AND u.activo = ?";
            p.Add(activo);
        }
        sql += " GROUP BY u.id ORDER BY u.activo DESC, u.nombre, u.apellido";
        return Todos<Usuario>(sql, p.ToArray());
    }

    public Usuario? BuscarPorId(int id) => Uno<Usuario>(
        @"SELECT u.*, CONCAT(c.nombre, ' ', c.apellido) AS creado_por_nombre,
                 CONCAT(m.nombre, ' ', m.apellido) AS modificado_por_nombre
            FROM usuarios u
       LEFT JOIN usuarios c ON c.id = u.created_by
       LEFT JOIN usuarios m ON m.id = u.updated_by
           WHERE u.id = ?", id);

    public Usuario? BuscarParaLogin(string login) =>
        Uno<Usuario>("SELECT * FROM usuarios WHERE usuario = ? OR email = ? LIMIT 1", login, login);

    public bool Existe(string campo, string valor, int? excluirId = null)
    {
        if (campo is not ("usuario" or "email")) throw new ArgumentException("Campo no permitido");
        var sql = $"SELECT COUNT(*) FROM usuarios WHERE {campo} = ?";
        var p = new List<object?> { valor };
        if (excluirId != null)
        {
            sql += " AND id <> ?";
            p.Add(excluirId);
        }
        return Contar(sql, p.ToArray()) > 0;
    }

    public int Crear(string nombre, string apellido, string usuario, string email, string passwordHash, bool activo, int? creadoPor) =>
        Insertar(@"INSERT INTO usuarios (nombre, apellido, usuario, email, password_hash, activo, created_by)
                   VALUES (?, ?, ?, ?, ?, ?, ?)", nombre, apellido, usuario, email, passwordHash, activo, creadoPor);

    /// <summary>Actualiza solo los campos permitidos que vengan en el diccionario.</summary>
    public void Actualizar(int id, Dictionary<string, object?> datos)
    {
        var campos = datos.Where(d => CamposEditables.Contains(d.Key)).ToList();
        if (campos.Count == 0) return;
        var sets = string.Join(", ", campos.Select(c => $"{c.Key} = ?"));
        Ejecutar($"UPDATE usuarios SET {sets} WHERE id = ?", campos.Select(c => c.Value).Append(id).ToArray());
    }

    public void RegistrarIntentoFallido(int id, int maxIntentos, int minutosBloqueo) => Ejecutar(
        @"UPDATE usuarios
             SET intentos_fallidos = intentos_fallidos + 1,
                 bloqueado_hasta = IF(intentos_fallidos >= ?, DATE_ADD(NOW(), INTERVAL ? MINUTE), bloqueado_hasta)
           WHERE id = ?", maxIntentos, minutosBloqueo, id);

    public void RegistrarAccesoExitoso(int id) =>
        Ejecutar("UPDATE usuarios SET intentos_fallidos = 0, bloqueado_hasta = NULL, ultimo_acceso = NOW() WHERE id = ?", id);

    public List<Rol> RolesDe(int usuarioId) => Todos<Rol>(
        @"SELECT r.id, r.nombre FROM usuario_roles ur JOIN roles r ON r.id = ur.rol_id
           WHERE ur.usuario_id = ? ORDER BY r.nombre", usuarioId);

    public void AsignarRoles(int usuarioId, IEnumerable<int> rolIds, int asignadoPor)
    {
        Ejecutar("DELETE FROM usuario_roles WHERE usuario_id = ?", usuarioId);
        foreach (var rolId in rolIds)
        {
            Ejecutar("INSERT INTO usuario_roles (usuario_id, rol_id, asignado_por) VALUES (?, ?, ?)", usuarioId, rolId, asignadoPor);
        }
    }

    /// <summary>Permisos combinados de todos los roles del usuario: permisos[modulo][accion].</summary>
    public Dictionary<string, Dictionary<string, bool>> PermisosDe(int usuarioId)
    {
        var filas = Todos<PermisoModulo>(
            @"SELECT m.clave,
                     MAX(rp.puede_ver) AS puede_ver, MAX(rp.puede_crear) AS puede_crear,
                     MAX(rp.puede_editar) AS puede_editar, MAX(rp.puede_eliminar) AS puede_eliminar
                FROM usuario_roles ur
                JOIN rol_permisos rp ON rp.rol_id = ur.rol_id
                JOIN modulos m ON m.id = rp.modulo_id
               WHERE ur.usuario_id = ?
            GROUP BY m.clave", usuarioId);
        return filas.ToDictionary(f => f.Clave, f => new Dictionary<string, bool>
        {
            ["ver"] = f.Ver, ["crear"] = f.Crear, ["editar"] = f.Editar, ["eliminar"] = f.Eliminar
        });
    }

    public Dictionary<string, long> ContarActividad(int id) => new()
    {
        ["bitacora"] = Contar("SELECT COUNT(*) FROM audit_logs WHERE user_id = ?", id),
        ["asientos"] = Contar("SELECT COUNT(*) FROM asientos WHERE created_by = ? OR updated_by = ? OR anulado_por = ?", id, id, id),
        ["cuentas"] = Contar("SELECT COUNT(*) FROM cuentas WHERE created_by = ? OR updated_by = ?", id, id),
        ["cierres"] = Contar("SELECT COUNT(*) FROM cierres WHERE autorizado_por = ?", id),
        ["usuarios"] = Contar("SELECT COUNT(*) FROM usuarios WHERE (created_by = ? OR updated_by = ?) AND id <> ?", id, id, id)
    };

    public List<RegistroAuditoria> ActividadReciente(int id, int limite = 10) => Todos<RegistroAuditoria>(
        $@"SELECT id, table_name, record_id, action, created_at, ip_address
             FROM audit_logs WHERE user_id = ? ORDER BY id DESC LIMIT {Math.Max(1, limite)}", id);

    public void Eliminar(int id)
    {
        Ejecutar("DELETE FROM usuario_roles WHERE usuario_id = ?", id);
        Ejecutar("DELETE FROM usuarios WHERE id = ?", id);
    }

    public long ContarActivos() => Contar("SELECT COUNT(*) FROM usuarios WHERE activo = 1");

    public long ContarConRol(string rol, bool soloActivos = true) => Contar(
        @"SELECT COUNT(DISTINCT u.id) FROM usuarios u
            JOIN usuario_roles ur ON ur.usuario_id = u.id
            JOIN roles r ON r.id = ur.rol_id
           WHERE r.nombre = ?" + (soloActivos ? " AND u.activo = 1" : ""), rol);

    /// <summary>Copia del registro para la bitácora (sin la contraseña).</summary>
    public Dictionary<string, object?> Instantanea(int id) =>
        Filas("SELECT id, nombre, apellido, usuario, email, activo FROM usuarios WHERE id = ?", id).FirstOrDefault() ?? new();
}
