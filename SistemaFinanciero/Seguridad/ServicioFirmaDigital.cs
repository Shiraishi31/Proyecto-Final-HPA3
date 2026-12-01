using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using SistemaFinanciero.Interfaces;

namespace SistemaFinanciero.Seguridad;

/// <summary>
/// Firma digital RSA-SHA256: firma con la llave privada del Gerente y verifica con su
/// certificado público. Si los datos cambian, la verificación falla.
/// </summary>
public sealed class ServicioFirmaDigital : IServicioCriptografico
{
    private readonly string _certificadoPem;
    private readonly string? _llavePrivadaPem;
    private readonly string? _frase;

    public ServicioFirmaDigital(string certificadoPem, string? llavePrivadaPem = null, string? frase = null)
    {
        _certificadoPem = certificadoPem;
        _llavePrivadaPem = llavePrivadaPem;
        _frase = frase;
    }

    public string Transformar(string datos)
    {
        if (_llavePrivadaPem == null)
        {
            throw new InvalidOperationException("No se proporcionó la llave privada para firmar.");
        }
        using var rsa = RSA.Create();
        rsa.ImportFromEncryptedPem(_llavePrivadaPem, _frase ?? "");
        var firma = rsa.SignData(Encoding.UTF8.GetBytes(datos), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        return Convert.ToBase64String(firma);
    }

    public bool Verificar(string datos, string resultado)
    {
        try
        {
            var firma = Convert.FromBase64String(resultado);
            using var certificado = X509Certificate2.CreateFromPem(_certificadoPem);
            using var rsa = certificado.GetRSAPublicKey();
            return rsa != null && rsa.VerifyData(Encoding.UTF8.GetBytes(datos), firma, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        }
        catch (Exception e) when (e is FormatException or CryptographicException)
        {
            return false;
        }
    }

    public string Algoritmo() => "RSA-SHA256 (.NET System.Security.Cryptography)";
}
