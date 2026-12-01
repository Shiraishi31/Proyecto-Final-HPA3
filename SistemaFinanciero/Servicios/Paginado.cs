namespace SistemaFinanciero.Servicios;

/// <summary>Resultado de una lista con filtros y páginas.</summary>
public class Paginado<T>
{
    public Dictionary<string, string> Filtros { get; init; } = new();
    public List<T> Items { get; init; } = new();
    public long Total { get; init; }
    public int Pagina { get; init; } = 1;
    public int Paginas { get; init; } = 1;

    public static (int Pagina, int Paginas) Calcular(long total, int porPagina, string paginaPedida)
    {
        var paginas = Math.Max(1, (int)Math.Ceiling(total / (double)porPagina));
        var pagina = Math.Min(paginas, Math.Max(1, Core.Validador.Entero(paginaPedida) ?? 1));
        return (pagina, paginas);
    }
}
