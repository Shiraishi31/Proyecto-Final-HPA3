using System.Text.Json.Nodes;
using SistemaFinanciero.Core;
using SistemaFinanciero.Entidades;
using SistemaFinanciero.Modelos;

namespace SistemaFinanciero.Servicios;

/// <summary>Lista de la bitácora con las opciones de los filtros.</summary>
public sealed class ListadoAuditoria : Paginado<RegistroAuditoria>
{
    public List<string> Tablas { get; init; } = new();
    public List<string> Acciones { get; init; } = new();
    public List<Opcion> Usuarios { get; init; } = new();
}

/// <summary>CAPA DE NEGOCIO: consulta de la trazabilidad (quién, cuándo y cómo).</summary>
public sealed class AuditoriaServicio
{
    public const int PorPagina = 25;
    private readonly AuditoriaModelo _modelo = new();

    public ListadoAuditoria Listar(Entrada e)
    {
        var filtros = new Dictionary<string, string>
        {
            ["tabla"] = Validador.Texto(e["tabla"], 64),
            ["accion"] = Validador.Texto(e["accion"], 20),
            ["usuario"] = Validador.Entero(e["usuario"])?.ToString() ?? "",
            ["registro"] = Validador.Texto(e["registro"], 64),
            ["desde"] = Validador.EsFecha(e["desde"]) ? e["desde"] : "",
            ["hasta"] = Validador.EsFecha(e["hasta"]) ? e["hasta"] : ""
        };
        var total = _modelo.ContarFiltrados(filtros);
        var (pagina, paginas) = Paginado<RegistroAuditoria>.Calcular(total, PorPagina, e["pagina"]);
        return new ListadoAuditoria
        {
            Filtros = filtros,
            Items = _modelo.Listar(filtros, pagina, PorPagina),
            Total = total, Pagina = pagina, Paginas = paginas,
            Tablas = _modelo.Tablas(), Acciones = _modelo.Acciones(), Usuarios = _modelo.Usuarios()
        };
    }

    public RegistroAuditoria Obtener(long id)
    {
        var registro = _modelo.BuscarPorId(id) ?? throw new NoEncontradoException("El registro de auditoría no existe.");
        registro.Antes = string.IsNullOrEmpty(registro.OldValues) ? null : JsonNode.Parse(registro.OldValues) as JsonObject;
        registro.Despues = string.IsNullOrEmpty(registro.NewValues) ? null : JsonNode.Parse(registro.NewValues) as JsonObject;
        registro.Historial = registro.RecordId != null ? _modelo.HistorialDe(registro.TableName, registro.RecordId) : new();
        return registro;
    }

    public List<RegistroAuditoria> HistorialDe(string tabla, object id) => _modelo.HistorialDe(tabla, id.ToString()!);
}
