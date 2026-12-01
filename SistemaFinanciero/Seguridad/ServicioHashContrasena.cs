using SistemaFinanciero.Interfaces;

namespace SistemaFinanciero.Seguridad;

/// <summary>Hash de contraseñas con bcrypt (nunca se guarda la contraseña en texto plano).</summary>
public sealed class ServicioHashContrasena : IServicioCriptografico
{
    private const int Costo = 10;

    public string Transformar(string datos) => BCrypt.Net.BCrypt.HashPassword(datos, Costo);

    public bool Verificar(string datos, string resultado)
    {
        try
        {
            return BCrypt.Net.BCrypt.Verify(datos, resultado);
        }
        catch (Exception)
        {
            return false; // hash con formato inválido
        }
    }

    public string Algoritmo() => "bcrypt (BCrypt.Net)";

    public bool NecesitaRehash(string hash) => BCrypt.Net.BCrypt.PasswordNeedsRehash(hash, Costo);
}
