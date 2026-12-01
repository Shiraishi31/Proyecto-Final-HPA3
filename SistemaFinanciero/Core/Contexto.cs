namespace SistemaFinanciero.Core;

/// <summary>
/// Acceso a la petición web actual desde cualquier capa (sesión, IP, navegador).
/// Se configura una sola vez en Program.cs.
/// </summary>
public static class Contexto
{
    private static IHttpContextAccessor? _accesor;

    public static void Configurar(IHttpContextAccessor accesor) => _accesor = accesor;

    public static HttpContext? Actual => _accesor?.HttpContext;

    public static string Ip => Actual?.Connection.RemoteIpAddress?.ToString() ?? "127.0.0.1";

    public static string Navegador
    {
        get
        {
            var agente = Actual?.Request.Headers.UserAgent.ToString() ?? "";
            return agente.Length > 255 ? agente[..255] : agente;
        }
    }
}
