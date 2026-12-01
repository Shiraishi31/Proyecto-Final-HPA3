using SistemaFinanciero.Entidades;

namespace SistemaFinanciero.Modelos;

/// <summary>CAPA DE DATOS: roles, módulos y la matriz de permisos (alcance).</summary>
public sealed class RolModelo : ModeloBase
{
    public List<Rol> Listar() => Todos<Rol>(
        @"SELECT r.*, COUNT(DISTINCT ur.usuario_id) AS total_usuarios,
                 (SELECT COUNT(*) FROM rol_permisos rp WHERE rp.rol_id = r.id AND rp.puede_ver = 1) AS total_modulos
            FROM roles r
       LEFT JOIN usuario_roles ur ON ur.rol_id = r.id
        GROUP BY r.id
        ORDER BY r.es_sistema DESC, r.nombre");

    public List<Rol> ListarSimple() => Todos<Rol>("SELECT id, nombre, descripcion FROM roles ORDER BY nombre");

    public Rol? BuscarPorId(int id) => Uno<Rol>("SELECT * FROM roles WHERE id = ?", id);

    public bool ExisteNombre(string nombre, int? excluirId = null) => excluirId == null
        ? Contar("SELECT COUNT(*) FROM roles WHERE nombre = ?", nombre) > 0
        : Contar("SELECT COUNT(*) FROM roles WHERE nombre = ? AND id <> ?", nombre, excluirId) > 0;

    public bool ExistenIds(List<int> ids) =>
        ids.Count > 0 && Contar($"SELECT COUNT(*) FROM roles WHERE id IN ({Marcadores(ids.Count)})", ids.Cast<object?>().ToArray()) == ids.Count;

    public int Crear(string nombre, string descripcion, int creadoPor) =>
        Insertar("INSERT INTO roles (nombre, descripcion, created_by) VALUES (?, ?, ?)", nombre, descripcion, creadoPor);

    public void Actualizar(int id, string nombre, string descripcion, int modificadoPor) =>
        Ejecutar("UPDATE roles SET nombre = ?, descripcion = ?, updated_by = ? WHERE id = ?", nombre, descripcion, modificadoPor, id);

    public void Eliminar(int id)
    {
        Ejecutar("DELETE FROM rol_permisos WHERE rol_id = ?", id);
        Ejecutar("DELETE FROM roles WHERE id = ?", id);
    }

    public long ContarUsuarios(int id) => Contar("SELECT COUNT(*) FROM usuario_roles WHERE rol_id = ?", id);

    public List<Modulo> Modulos() => Todos<Modulo>("SELECT * FROM modulos ORDER BY orden");

    /// <summary>Permisos del rol por ID de módulo.</summary>
    public Dictionary<int, PermisoModulo> Permisos(int rolId) =>
        Todos<PermisoModulo>("SELECT * FROM rol_permisos WHERE rol_id = ?", rolId).ToDictionary(p => p.ModuloId);

    public void GuardarPermisos(int rolId, Dictionary<int, PermisoModulo> matriz)
    {
        Ejecutar("DELETE FROM rol_permisos WHERE rol_id = ?", rolId);
        foreach (var (moduloId, p) in matriz)
        {
            if (!p.Alguno) continue; // sin ningún permiso en el módulo
            Ejecutar(@"INSERT INTO rol_permisos (rol_id, modulo_id, puede_ver, puede_crear, puede_editar, puede_eliminar)
                       VALUES (?, ?, ?, ?, ?, ?)", rolId, moduloId, p.Ver, p.Crear, p.Editar, p.Eliminar);
        }
    }

    public Dictionary<string, object?> Instantanea(int id) =>
        Filas("SELECT id, nombre, descripcion, es_sistema FROM roles WHERE id = ?", id).FirstOrDefault() ?? new();
}
