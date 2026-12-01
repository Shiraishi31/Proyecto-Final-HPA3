using SistemaFinanciero.Entidades;

namespace SistemaFinanciero.Modelos;

/// <summary>CAPA DE DATOS: cierres (autorizaciones) y sus firmas digitales.</summary>
public sealed class CierreModelo : ModeloBase
{
    private const string SelectCierre = @"SELECT ci.*, CONCAT(u.nombre, ' ', u.apellido) AS autorizado_por_nombre,
                                                 u.email AS autorizado_por_email,
                                                 ce.certificado_pem, ce.huella_sha256, ce.sujeto, ce.valido_hasta
                                            FROM cierres ci
                                            JOIN usuarios u ON u.id = ci.autorizado_por
                                            JOIN certificados ce ON ce.id = ci.certificado_id";

    public Cierre? Vigente(int periodoId) =>
        Uno<Cierre>(SelectCierre + " WHERE ci.periodo_id = ? AND ci.vigente = 1 ORDER BY ci.id DESC LIMIT 1", periodoId);

    public List<Cierre> Historial(int periodoId) =>
        Todos<Cierre>(SelectCierre + " WHERE ci.periodo_id = ? ORDER BY ci.id DESC", periodoId);

    public Cierre? BuscarPorId(int id) => Uno<Cierre>(SelectCierre + " WHERE ci.id = ?", id);

    public int Crear(int periodoId, int usuarioId, int certificadoId, string declaracion, string ip) =>
        Insertar("INSERT INTO cierres (periodo_id, autorizado_por, certificado_id, declaracion, ip_address) VALUES (?, ?, ?, ?, ?)",
                 periodoId, usuarioId, certificadoId, declaracion, ip);

    public void MarcarReemplazados(int periodoId) =>
        Ejecutar("UPDATE cierres SET vigente = 0 WHERE periodo_id = ? AND vigente = 1", periodoId);

    public void InsertarFirma(int cierreId, string informe, string hash, string firma, string json) =>
        Ejecutar("INSERT INTO cierre_firmas (cierre_id, informe, hash_sha256, firma, datos_json) VALUES (?, ?, ?, ?, ?)",
                 cierreId, informe, hash, firma, json);

    public Dictionary<string, CierreFirma> Firmas(int cierreId) =>
        Todos<CierreFirma>("SELECT * FROM cierre_firmas WHERE cierre_id = ?", cierreId).ToDictionary(f => f.Informe);
}
