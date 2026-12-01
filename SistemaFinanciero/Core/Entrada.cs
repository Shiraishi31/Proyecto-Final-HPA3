namespace SistemaFinanciero.Core;

/// <summary>
/// Datos que llegan de un formulario o de la URL. Los servicios reciben esto y lo
/// limpian con el Validador (así la capa de negocio no depende de la web).
/// </summary>
public sealed class Entrada
{
    private readonly Dictionary<string, string[]> _valores;

    public Entrada(Dictionary<string, string[]> valores) => _valores = valores;

    public static Entrada Desde(IFormCollection formulario) =>
        new(formulario.ToDictionary(p => p.Key, p => p.Value.Select(v => v ?? "").ToArray()));

    public static Entrada Desde(IQueryCollection consulta) =>
        new(consulta.ToDictionary(p => p.Key, p => p.Value.Select(v => v ?? "").ToArray()));

    public static Entrada Vacia() => new(new Dictionary<string, string[]>());

    /// <summary>Primer valor del campo, o "" si no vino.</summary>
    public string this[string campo] => _valores.TryGetValue(campo, out var v) && v.Length > 0 ? v[0] : "";

    public bool Tiene(string campo) => _valores.ContainsKey(campo);

    /// <summary>Todos los valores de un campo repetido (casillas, líneas de un asiento).</summary>
    public string[] Lista(string campo) => _valores.TryGetValue(campo, out var v) ? v : Array.Empty<string>();

    /// <summary>Copia sin contraseñas ni token, para volver a llenar el formulario si hay errores.</summary>
    public Dictionary<string, string[]> SinSecretos() =>
        _valores.Where(p => p.Key is not ("_csrf" or "contrasena" or "confirmar"))
                .ToDictionary(p => p.Key, p => p.Value);
}
