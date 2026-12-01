using SistemaFinanciero.Entidades;

namespace SistemaFinanciero.Modelos;

/// <summary>CAPA DE DATOS: consultas para el Diario General, el Estado de Resultados y el Balance General.</summary>
public sealed class InformeModelo : ModeloBase
{
    public List<Asiento> AsientosEnRango(string desde, string hasta)
    {
        var asientos = Todos<Asiento>(
            @"SELECT a.id, a.numero, a.fecha, a.concepto, a.referencia, a.estado, a.total_debe, a.total_haber,
                     a.motivo_anulacion, CONCAT(u.nombre, ' ', u.apellido) AS registrado_por
                FROM asientos a JOIN usuarios u ON u.id = a.created_by
               WHERE a.fecha BETWEEN ? AND ?
            ORDER BY a.fecha, a.numero", desde, hasta);
        if (asientos.Count == 0) return asientos;

        var ids = asientos.Select(a => (object?)a.Id).ToArray();
        var lineas = Todos<AsientoDetalle>(
            $@"SELECT d.asiento_id, d.linea, d.descripcion, d.debe, d.haber, c.codigo, c.nombre
                 FROM asiento_detalles d JOIN cuentas c ON c.id = d.cuenta_id
                WHERE d.asiento_id IN ({Marcadores(ids.Length)})
             ORDER BY d.asiento_id, d.linea", ids);
        var porAsiento = lineas.GroupBy(l => l.AsientoId).ToDictionary(g => g.Key, g => g.ToList());
        foreach (var a in asientos)
        {
            a.Lineas = porAsiento.GetValueOrDefault(a.Id) ?? new List<AsientoDetalle>();
        }
        return asientos;
    }

    /// <summary>Debe y haber por cuenta, solo de las clases indicadas y de asientos no anulados.</summary>
    public List<SumaCuenta> SumasPorCuenta(string? desde, string hasta, int[] clases)
    {
        var p = new List<object?>();
        var condicionFecha = "a.fecha <= ?";
        if (desde != null)
        {
            condicionFecha = "a.fecha BETWEEN ? AND ?";
            p.Add(desde);
        }
        p.Add(hasta);
        p.AddRange(clases.Cast<object?>());
        return Todos<SumaCuenta>(
            $@"SELECT c.id, c.codigo, c.nombre, c.clase_id, c.naturaleza, c.padre_id,
                      p.codigo AS grupo_codigo, p.nombre AS grupo_nombre,
                      SUM(d.debe) AS debe, SUM(d.haber) AS haber
                 FROM asiento_detalles d
                 JOIN asientos a ON a.id = d.asiento_id AND a.estado = 'REGISTRADO' AND {condicionFecha}
                 JOIN cuentas c ON c.id = d.cuenta_id
            LEFT JOIN cuentas p ON p.id = c.padre_id
                WHERE c.clase_id IN ({Marcadores(clases.Length)})
             GROUP BY c.id, c.codigo, c.nombre, c.clase_id, c.naturaleza, c.padre_id, p.codigo, p.nombre
             ORDER BY c.codigo", p.ToArray());
    }

    public Dictionary<int, string> NombresClases() =>
        Todos<ClaseCuenta>("SELECT id, nombre FROM clases_cuenta").ToDictionary(c => c.Id, c => c.Nombre);
}
