using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using SistemaFinanciero.Core;
using SistemaFinanciero.Entidades;
using SistemaFinanciero.Modelos;

namespace SistemaFinanciero.Seguridad;

/// <summary>Certificado listo para firmar (incluye la llave privada cifrada).</summary>
public sealed class CertificadoFirma
{
    public int Id { get; init; }
    public string CertificadoPem { get; init; } = "";
    public string LlavePem { get; init; } = "";
    public string Frase { get; init; } = "";
    public string Huella { get; init; } = "";
    public string Sujeto { get; init; } = "";
}

/// <summary>
/// Crea y guarda los certificados X.509 (uno del sistema y uno por cada Gerente).
/// La llave privada se guarda cifrada en storage/certs y el certificado público en la tabla certificados.
/// </summary>
public sealed class GestorCertificados
{
    private readonly CertificadoModelo _modelo = new();

    public CertificadoFirma DeUsuario(Usuario usuario)
    {
        var nombre = $"{usuario.Nombre} {usuario.Apellido}".Trim();
        var dn = DnBase();
        dn["OU"] = "Gerencia Financiera";
        dn["CN"] = nombre;
        dn["E"] = usuario.Email;
        return Asegurar("USUARIO", usuario.Id, dn, $"usuario_{usuario.Id}");
    }

    public CertificadoFirma DelSistema()
    {
        var dn = DnBase();
        dn["OU"] = "Sistema Financiero";
        dn["CN"] = "Sistema Financiero - Emisión de informes";
        return Asegurar("SISTEMA", null, dn, "sistema");
    }

    private static Dictionary<string, string> DnBase() => new()
    {
        ["C"] = Configuracion.Texto("Firma:Pais", "PA"),
        ["ST"] = Configuracion.Texto("Firma:Provincia", "Panamá"),
        ["L"] = Configuracion.Texto("Firma:Localidad", "Panamá"),
        ["O"] = Configuracion.Texto("App:Empresa", "Empresa")
    };

    private CertificadoFirma Asegurar(string tipo, int? usuarioId, Dictionary<string, string> dn, string nombreArchivo)
    {
        var carpeta = Configuracion.Ruta("storage", "certs");
        Directory.CreateDirectory(carpeta);
        var rutaLlave = Path.Combine(carpeta, nombreArchivo + ".key");
        var rutaCert = Path.Combine(carpeta, nombreArchivo + ".crt");
        var frase = Configuracion.Texto("App:Clave");

        if (!ArchivosValidos(rutaLlave, rutaCert, frase))
        {
            Generar(dn, rutaLlave, rutaCert, frase);
        }

        var certificadoPem = File.ReadAllText(rutaCert);
        using var certificado = X509Certificate2.CreateFromPem(certificadoPem);
        var huella = Convert.ToHexString(SHA256.HashData(certificado.RawData)).ToLowerInvariant();
        var registro = _modelo.PorHuella(huella);
        int id;
        string sujeto;
        if (registro == null)
        {
            sujeto = SujetoTexto(dn);
            id = _modelo.Crear(tipo, usuarioId, sujeto, certificadoPem, huella, certificado.NotBefore, certificado.NotAfter);
            _modelo.DesactivarAnteriores(tipo, usuarioId, id);
        }
        else
        {
            id = registro.Id;
            sujeto = registro.Sujeto;
        }

        return new CertificadoFirma
        {
            Id = id,
            CertificadoPem = certificadoPem,
            LlavePem = File.ReadAllText(rutaLlave),
            Frase = frase,
            Huella = huella,
            Sujeto = sujeto
        };
    }

    private static bool ArchivosValidos(string rutaLlave, string rutaCert, string frase)
    {
        if (!File.Exists(rutaLlave) || !File.Exists(rutaCert)) return false;
        try
        {
            using var certificado = X509Certificate2.CreateFromPem(File.ReadAllText(rutaCert));
            if (certificado.NotAfter < DateTime.Now.AddDays(1)) return false;
            using var rsa = RSA.Create();
            rsa.ImportFromEncryptedPem(File.ReadAllText(rutaLlave), frase);
            return true;
        }
        catch (CryptographicException)
        {
            return false;
        }
    }

    private static void Generar(Dictionary<string, string> dn, string rutaLlave, string rutaCert, string frase)
    {
        using var rsa = RSA.Create(2048);
        var nombre = new X500DistinguishedNameBuilder();
        if (dn.TryGetValue("E", out var correo)) nombre.AddEmailAddress(correo);
        nombre.AddCountryOrRegion(dn["C"]);
        nombre.AddStateOrProvinceName(dn["ST"]);
        nombre.AddLocalityName(dn["L"]);
        nombre.AddOrganizationName(dn["O"]);
        nombre.AddOrganizationalUnitName(dn["OU"]);
        nombre.AddCommonName(dn["CN"]);

        var solicitud = new CertificateRequest(nombre.Build(), rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        solicitud.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
        solicitud.CertificateExtensions.Add(new X509KeyUsageExtension(
            X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.NonRepudiation, true));
        solicitud.CertificateExtensions.Add(new X509SubjectKeyIdentifierExtension(solicitud.PublicKey, false));

        var dias = Configuracion.Entero("Firma:DiasValidez", 730);
        using var certificado = solicitud.CreateSelfSigned(DateTimeOffset.Now.AddMinutes(-5), DateTimeOffset.Now.AddDays(dias));

        var llavePem = rsa.ExportEncryptedPkcs8PrivateKeyPem(frase,
            new PbeParameters(PbeEncryptionAlgorithm.Aes256Cbc, HashAlgorithmName.SHA256, 100_000));
        File.WriteAllText(rutaLlave, llavePem);
        File.WriteAllText(rutaCert, certificado.ExportCertificatePem());
    }

    private static string SujetoTexto(Dictionary<string, string> dn) =>
        string.Join(", ", new[] { "CN", "OU", "O", "L", "ST", "C", "E" }
            .Where(c => dn.TryGetValue(c, out var v) && v != "")
            .Select(c => $"{c}={dn[c]}"));
}
