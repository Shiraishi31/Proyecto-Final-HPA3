using SistemaFinanciero.Entidades;

namespace SistemaFinanciero.Modelos;

/// <summary>CAPA DE DATOS: certificados X.509 públicos.</summary>
public sealed class CertificadoModelo : ModeloBase
{
    public Certificado? PorHuella(string huella) =>
        Uno<Certificado>("SELECT * FROM certificados WHERE huella_sha256 = ?", huella);

    public int Crear(string tipo, int? usuarioId, string sujeto, string certificadoPem, string huella, DateTime desde, DateTime hasta) =>
        Insertar(@"INSERT INTO certificados (tipo, usuario_id, sujeto, certificado_pem, huella_sha256, valido_desde, valido_hasta)
                   VALUES (?, ?, ?, ?, ?, ?, ?)", tipo, usuarioId, sujeto, certificadoPem, huella, desde, hasta);

    public void DesactivarAnteriores(string tipo, int? usuarioId, int exceptoId) =>
        Ejecutar("UPDATE certificados SET activo = 0 WHERE tipo = ? AND usuario_id <=> ? AND id <> ?", tipo, usuarioId, exceptoId);
}
