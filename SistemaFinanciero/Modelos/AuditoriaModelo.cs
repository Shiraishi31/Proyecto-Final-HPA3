using SistemaFinanciero.Entidades;

namespace SistemaFinanciero.Modelos;

/// <summary>CAPA DE DATOS: consulta de la bitácora de auditoría (solo lectura).</summary>
public sealed class AuditoriaModelo : ModeloBase
{
    private static (string Where, List<object?> Parametros) Filtros(Dictionary<string, string> f)
    {
        var where = " WHERE 1 = 1";
        var p = new List<object?>();
        foreach (var (clave, columna) in new[] { ("tabla", "l.table_name"), ("accion", "l.action"), ("registro", "l.record_id") })
        {
            if (f.GetValueOrDefault(clave, "") != "") { where += $" AND {columna} = ?"; p.Add(f[clave]); }
        }
        if (int.TryParse(f.GetValueOrDefault("usuario", ""), out var usuario) && usuario > 0) { where += " AND l.user_id = ?"; p.Add(usuario); }
        if (f.GetValueOrDefault("desde", "") != "") { where += " AND l.created_at >= ?"; p.Add(f["desde"] + " 00:00:00"); }
        if (f.GetValueOrDefault("hasta", "") != "") { where += " AND l.created_at <= ?"; p.Add(f["hasta"] + " 23:59:59.999"); }
        return (where, p);
    }

    public List<RegistroAuditoria> Listar(Dictionary<string, string> filtros, int pagina, int porPagina)
    {
        var (where, p) = Filtros(filtros);
        var desplazamiento = Math.Max(0, (pagina - 1) * porPagina);
        return Todos<RegistroAuditoria>(
            $@"SELECT l.id, l.table_name, l.record_id, l.action, l.user_id, l.ip_address, l.created_at,
                      CONCAT(u.nombre, ' ', u.apellido) AS usuario_nombre, u.usuario
                 FROM audit_logs l LEFT JOIN usuarios u ON u.id = l.user_id
               {where}
             ORDER BY l.id DESC
                LIMIT {porPagina} OFFSET {desplazamiento}", p.ToArray());
    }

    public long ContarFiltrados(Dictionary<string, string> filtros)
    {
        var (where, p) = Filtros(filtros);
        return Contar($"SELECT COUNT(*) FROM audit_logs l {where}", p.ToArray());
    }

    public RegistroAuditoria? BuscarPorId(long id) => Uno<RegistroAuditoria>(
        @"SELECT l.*, CONCAT(u.nombre, ' ', u.apellido) AS usuario_nombre, u.usuario
            FROM audit_logs l LEFT JOIN usuarios u ON u.id = l.user_id
           WHERE l.id = ?", id);

    public List<string> Tablas() =>
        Todos<RegistroAuditoria>("SELECT DISTINCT table_name FROM audit_logs ORDER BY table_name").Select(r => r.TableName).ToList();

    public List<string> Acciones() =>
        Todos<RegistroAuditoria>("SELECT DISTINCT action FROM audit_logs ORDER BY action").Select(r => r.Action).ToList();

    public List<Opcion> Usuarios() => Todos<Opcion>(
        @"SELECT DISTINCT u.id, CONCAT(u.nombre, ' ', u.apellido) AS nombre
            FROM audit_logs l JOIN usuarios u ON u.id = l.user_id ORDER BY nombre");

    public List<RegistroAuditoria> HistorialDe(string tabla, string registroId) => Todos<RegistroAuditoria>(
        @"SELECT l.id, l.action, l.created_at, CONCAT(u.nombre, ' ', u.apellido) AS usuario_nombre
            FROM audit_logs l LEFT JOIN usuarios u ON u.id = l.user_id
           WHERE l.table_name = ? AND l.record_id = ?
        ORDER BY l.id DESC", tabla, registroId);
}
