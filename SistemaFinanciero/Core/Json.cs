using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace SistemaFinanciero.Core;

/// <summary>Conversión a JSON con tildes legibles (para la bitácora y las firmas).</summary>
public static class Json
{
    public static readonly JsonSerializerOptions Opciones = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // "Panamá" y no "Panamá"
        WriteIndented = false
    };

    public static readonly JsonSerializerOptions Bonito = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        WriteIndented = true
    };

    public static string Texto(object? valor) => JsonSerializer.Serialize(valor, Opciones);

    public static string Ordenado(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return "";
        try { return JsonNode.Parse(json)!.ToJsonString(Bonito); }
        catch (JsonException) { return json; }
    }
}
