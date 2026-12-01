namespace SistemaFinanciero.Core;

/// <summary>
/// Lee los valores de configuración de appsettings.json.
/// Ejemplo: Configuracion.Texto("App:Empresa").
/// </summary>
public static class Configuracion
{
    private static IConfiguration? _valores;

    /// <summary>Carpeta raíz del proyecto (donde están storage, Recursos, etc.).</summary>
    public static string Raiz { get; private set; } = AppContext.BaseDirectory;

    public static void Cargar(IConfiguration valores, string raiz)
    {
        _valores = valores;
        Raiz = raiz;
    }

    public static string Texto(string clave, string porDefecto = "") => _valores?[clave] ?? porDefecto;

    public static int Entero(string clave, int porDefecto = 0) =>
        int.TryParse(_valores?[clave], out var n) ? n : porDefecto;

    public static bool Booleano(string clave, bool porDefecto = false) =>
        bool.TryParse(_valores?[clave], out var b) ? b : porDefecto;

    /// <summary>Ruta absoluta dentro del proyecto, ej. Ruta("storage", "logs").</summary>
    public static string Ruta(params string[] partes) => Path.Combine(new[] { Raiz }.Concat(partes).ToArray());
}
