using SistemaFinanciero.Entidades;

namespace SistemaFinanciero.Modelos;

/// <summary>CAPA DE DATOS: Diario General (asientos y sus líneas). No hay DELETE de asientos.</summary>
public sealed class AsientoModelo : ModeloBase
{
    private static (string Where, List<object?> Parametros) Filtros(Dictionary<string, string> f)
    {
        var where = " WHERE 1 = 1";
        var p = new List<object?>();
        if (f.GetValueOrDefault("desde", "") != "") { where += " AND a.fecha >= ?"; p.Add(f["desde"]); }
        if (f.GetValueOrDefault("hasta", "") != "") { where += " AND a.fecha <= ?"; p.Add(f["hasta"]); }
        if (f.GetValueOrDefault("estado", "") != "") { where += " AND a.estado = ?"; p.Add(f["estado"]); }
        if (f.GetValueOrDefault("buscar", "") != "")
        {
            var b = f["buscar"];
            where += " AND (a.concepto LIKE ? OR a.referencia LIKE ? OR a.numero = ?)";
            p.Add($"%{b}%");
            p.Add($"%{b}%");
            p.Add(int.TryParse(b, out var n) ? n : 0);
        }
        return (where, p);
    }

    public List<Asiento> Listar(Dictionary<string, string> filtros, int pagina, int porPagina)
    {
        var (where, p) = Filtros(filtros);
        var desplazamiento = Math.Max(0, (pagina - 1) * porPagina);
        return Todos<Asiento>(
            $@"SELECT a.*, CONCAT(u.nombre, ' ', u.apellido) AS registrado_por
                 FROM asientos a
                 JOIN usuarios u ON u.id = a.created_by
               {where}
             ORDER BY a.fecha DESC, a.numero DESC
                LIMIT {porPagina} OFFSET {desplazamiento}", p.ToArray());
    }

    public long ContarFiltrados(Dictionary<string, string> filtros)
    {
        var (where, p) = Filtros(filtros);
        return Contar($"SELECT COUNT(*) FROM asientos a {where}", p.ToArray());
    }

    public Asiento? BuscarPorId(int id) => Uno<Asiento>(
        @"SELECT a.*, CONCAT(u.nombre, ' ', u.apellido) AS registrado_por,
                 CONCAT(m.nombre, ' ', m.apellido) AS modificado_por,
                 CONCAT(n.nombre, ' ', n.apellido) AS anulado_por_nombre
            FROM asientos a
            JOIN usuarios u ON u.id = a.created_by
       LEFT JOIN usuarios m ON m.id = a.updated_by
       LEFT JOIN usuarios n ON n.id = a.anulado_por
           WHERE a.id = ?", id);

    public List<AsientoDetalle> Detalles(int asientoId) => Todos<AsientoDetalle>(
        @"SELECT d.*, c.codigo AS cuenta_codigo, c.nombre AS cuenta_nombre
            FROM asiento_detalles d
            JOIN cuentas c ON c.id = d.cuenta_id
           WHERE d.asiento_id = ?
        ORDER BY d.linea", asientoId);

    public int SiguienteNumero() => (int)Contar("SELECT COALESCE(MAX(numero), 0) + 1 FROM asientos FOR UPDATE");

    public int Crear(int numero, string fecha, string concepto, string? referencia, decimal totalDebe, decimal totalHaber, int creadoPor) =>
        Insertar(@"INSERT INTO asientos (numero, fecha, concepto, referencia, total_debe, total_haber, created_by)
                   VALUES (?, ?, ?, ?, ?, ?, ?)", numero, fecha, concepto, referencia, totalDebe, totalHaber, creadoPor);

    public void Actualizar(int id, string fecha, string concepto, string? referencia, decimal totalDebe, decimal totalHaber, int modificadoPor) =>
        Ejecutar(@"UPDATE asientos SET fecha = ?, concepto = ?, referencia = ?, total_debe = ?, total_haber = ?, updated_by = ?
                    WHERE id = ? AND estado = 'REGISTRADO'", fecha, concepto, referencia, totalDebe, totalHaber, modificadoPor, id);

    public void InsertarDetalle(int asientoId, int linea, int cuentaId, string? descripcion, decimal debe, decimal haber) =>
        Ejecutar(@"INSERT INTO asiento_detalles (asiento_id, linea, cuenta_id, descripcion, debe, haber)
                   VALUES (?, ?, ?, ?, ?, ?)", asientoId, linea, cuentaId, descripcion, debe, haber);

    public void EliminarDetalles(int asientoId) => Ejecutar("DELETE FROM asiento_detalles WHERE asiento_id = ?", asientoId);

    public void Anular(int id, string motivo, int usuarioId) => Ejecutar(
        @"UPDATE asientos SET estado = 'ANULADO', motivo_anulacion = ?, anulado_por = ?, anulado_at = NOW()
           WHERE id = ? AND estado = 'REGISTRADO'", motivo, usuarioId, id);

    public List<Asiento> Recientes(int limite = 5) => Todos<Asiento>(
        $@"SELECT a.id, a.numero, a.fecha, a.concepto, a.total_debe, a.estado,
                  CONCAT(u.nombre, ' ', u.apellido) AS registrado_por
             FROM asientos a JOIN usuarios u ON u.id = a.created_by
         ORDER BY a.id DESC LIMIT {Math.Max(1, limite)}");
}
