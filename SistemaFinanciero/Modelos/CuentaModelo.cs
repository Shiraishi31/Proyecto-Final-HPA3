using SistemaFinanciero.Entidades;

namespace SistemaFinanciero.Modelos;

/// <summary>CAPA DE DATOS: catálogo de cuentas (guarda quién y cuándo registró cada cuenta).</summary>
public sealed class CuentaModelo : ModeloBase
{
    public List<Cuenta> Listar(string buscar = "", int? clase = null, int? activo = null)
    {
        var sql = @"SELECT c.*, cc.nombre AS clase_nombre, p.codigo AS padre_codigo, p.nombre AS padre_nombre,
                           CONCAT(u.nombre, ' ', u.apellido) AS creado_por_nombre,
                           (SELECT COUNT(*) FROM asiento_detalles d WHERE d.cuenta_id = c.id) AS movimientos
                      FROM cuentas c
                      JOIN clases_cuenta cc ON cc.id = c.clase_id
                 LEFT JOIN cuentas p ON p.id = c.padre_id
                      JOIN usuarios u ON u.id = c.created_by
                     WHERE 1 = 1";
        var p = new List<object?>();
        if (buscar != "")
        {
            sql += " AND (c.codigo LIKE ? OR c.nombre LIKE ?)";
            p.Add(buscar + "%");
            p.Add("%" + buscar + "%");
        }
        if (clase != null) { sql += " AND c.clase_id = ?"; p.Add(clase); }
        if (activo != null) { sql += " AND c.activo = ?"; p.Add(activo); }
        return Todos<Cuenta>(sql + " ORDER BY c.codigo", p.ToArray());
    }

    public Cuenta? BuscarPorId(int id) => Uno<Cuenta>(
        @"SELECT c.*, cc.nombre AS clase_nombre,
                 CONCAT(u.nombre, ' ', u.apellido) AS creado_por_nombre,
                 CONCAT(m.nombre, ' ', m.apellido) AS modificado_por_nombre
            FROM cuentas c
            JOIN clases_cuenta cc ON cc.id = c.clase_id
            JOIN usuarios u ON u.id = c.created_by
       LEFT JOIN usuarios m ON m.id = c.updated_by
           WHERE c.id = ?", id);

    public bool ExisteCodigo(string codigo, int? excluirId = null) => excluirId == null
        ? Contar("SELECT COUNT(*) FROM cuentas WHERE codigo = ?", codigo) > 0
        : Contar("SELECT COUNT(*) FROM cuentas WHERE codigo = ? AND id <> ?", codigo, excluirId) > 0;

    public int Crear(Cuenta c) => Insertar(
        @"INSERT INTO cuentas (codigo, nombre, clase_id, naturaleza, padre_id, acepta_movimientos, descripcion, activo, created_by)
          VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?)",
        c.Codigo, c.Nombre, c.ClaseId, c.Naturaleza, c.PadreId, c.AceptaMovimientos, c.Descripcion, c.Activo, c.CreatedBy);

    public void Actualizar(int id, Cuenta c) => Ejecutar(
        @"UPDATE cuentas SET codigo = ?, nombre = ?, clase_id = ?, naturaleza = ?, padre_id = ?,
                 acepta_movimientos = ?, descripcion = ?, activo = ?, updated_by = ?
           WHERE id = ?",
        c.Codigo, c.Nombre, c.ClaseId, c.Naturaleza, c.PadreId, c.AceptaMovimientos, c.Descripcion, c.Activo, c.UpdatedBy, id);

    public void CambiarEstado(int id, bool activo, int usuarioId) =>
        Ejecutar("UPDATE cuentas SET activo = ?, updated_by = ? WHERE id = ?", activo, usuarioId, id);

    public void Eliminar(int id) => Ejecutar("DELETE FROM cuentas WHERE id = ?", id);

    public long ContarMovimientos(int id) => Contar("SELECT COUNT(*) FROM asiento_detalles WHERE cuenta_id = ?", id);

    public long ContarHijas(int id) => Contar("SELECT COUNT(*) FROM cuentas WHERE padre_id = ?", id);

    public List<Cuenta> ParaMovimientos() => Todos<Cuenta>(
        "SELECT id, codigo, nombre, clase_id, naturaleza FROM cuentas WHERE activo = 1 AND acepta_movimientos = 1 ORDER BY codigo");

    public List<Cuenta> Grupos() => Todos<Cuenta>(
        "SELECT id, codigo, nombre, clase_id FROM cuentas WHERE acepta_movimientos = 0 ORDER BY codigo");

    public Dictionary<int, Cuenta> PorIds(List<int> ids) => ids.Count == 0
        ? new Dictionary<int, Cuenta>()
        : Todos<Cuenta>($"SELECT * FROM cuentas WHERE id IN ({Marcadores(ids.Count)})", ids.Cast<object?>().ToArray()).ToDictionary(c => c.Id);

    public List<ClaseCuenta> Clases() => Todos<ClaseCuenta>("SELECT * FROM clases_cuenta ORDER BY id");

    public long ContarActivas() => Contar("SELECT COUNT(*) FROM cuentas WHERE activo = 1");

    public Dictionary<string, object?> Instantanea(int id) => Filas(
        @"SELECT codigo, nombre, clase_id, naturaleza, padre_id, acepta_movimientos, descripcion, activo
            FROM cuentas WHERE id = ?", id).FirstOrDefault() ?? new();
}
