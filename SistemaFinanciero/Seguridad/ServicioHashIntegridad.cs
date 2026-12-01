using System.Security.Cryptography;
using System.Text;
using SistemaFinanciero.Interfaces;

namespace SistemaFinanciero.Seguridad;

/// <summary>Huella SHA-256 de los datos de un informe (detecta cualquier cambio).</summary>
public sealed class ServicioHashIntegridad : IServicioCriptografico
{
    public string Transformar(string datos) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(datos))).ToLowerInvariant();

    public bool Verificar(string datos, string resultado) =>
        CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(resultado), Encoding.ASCII.GetBytes(Transformar(datos)));

    public string Algoritmo() => "SHA-256";
}
