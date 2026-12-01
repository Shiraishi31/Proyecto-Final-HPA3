using SistemaFinanciero.Entidades;

namespace SistemaFinanciero.Modelos;

/// <summary>CAPA DE DATOS: períodos contables.</summary>
public sealed class PeriodoModelo : ModeloBase
{
    public List<Periodo> Listar() => Todos<Periodo>(
        @"SELECT p.*, CONCAT(u.nombre, ' ', u.apellido) AS creado_por_nombre,
                 (SELECT COUNT(*) FROM asientos a WHERE a.fecha BETWEEN p.fecha_inicio AND p.fecha_fin AND a.estado = 'REGISTRADO') AS total_asientos
            FROM periodos p JOIN usuarios u ON u.id = p.created_by
        ORDER BY p.fecha_inicio DESC");

    public Periodo? BuscarPorId(int id) => Uno<Periodo>("SELECT * FROM periodos WHERE id = ?", id);

    public bool HaySolapamiento(string desde, string hasta) =>
        Contar("SELECT COUNT(*) FROM periodos WHERE fecha_inicio <= ? AND fecha_fin >= ?", hasta, desde) > 0;

    public int Crear(string nombre, string desde, string hasta, int usuarioId) =>
        Insertar("INSERT INTO periodos (nombre, fecha_inicio, fecha_fin, created_by) VALUES (?, ?, ?, ?)", nombre, desde, hasta, usuarioId);

    public void CambiarEstado(int id, string estado) => Ejecutar("UPDATE periodos SET estado = ? WHERE id = ?", estado, id);

    public List<Periodo> AutorizadosAfectadosPor(string fecha) => Todos<Periodo>(
        "SELECT * FROM periodos WHERE estado = 'AUTORIZADO' AND fecha_fin >= ? ORDER BY fecha_inicio", fecha);

    /// <summary>Período "actual": el de hoy si tiene movimientos; si no, el último con movimientos.</summary>
    public Periodo? Actual() => Uno<Periodo>(
        @"SELECT p.* FROM periodos p
        ORDER BY (CURDATE() BETWEEN p.fecha_inicio AND p.fecha_fin
                  AND EXISTS (SELECT 1 FROM asientos a WHERE a.fecha BETWEEN p.fecha_inicio AND p.fecha_fin)) DESC,
                 EXISTS (SELECT 1 FROM asientos a WHERE a.fecha BETWEEN p.fecha_inicio AND p.fecha_fin) DESC,
                 p.fecha_inicio DESC
           LIMIT 1");
}
