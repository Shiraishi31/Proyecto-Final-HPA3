using System.Text.Json.Nodes;

namespace SistemaFinanciero.Core;

/// <summary>
/// Manejo de la sesión del usuario y de los mensajes "flash" (duran una sola petición:
/// se guardan antes de redirigir y se muestran en la siguiente página).
/// </summary>
public static class Sesion
{
    private const string FlashActual = "_flash_actual";
    private const string FlashSiguiente = "_flash_siguiente";

    private static ISession? Datos => Contexto.Actual?.Session;

    public static string? Texto(string clave) => Datos?.GetString(clave);

    public static void Guardar(string clave, string valor) => Datos?.SetString(clave, valor);

    public static void Eliminar(string clave) => Datos?.Remove(clave);

    public static void Destruir() => Datos?.Clear();

    /// <summary>Al empezar cada petición, lo que se guardó para "la siguiente" pasa a "la actual".</summary>
    public static void RotarMensajes()
    {
        if (Datos == null) return;
        Datos.SetString(FlashActual, Datos.GetString(FlashSiguiente) ?? "{}");
        Datos.SetString(FlashSiguiente, "{}");
        Contexto.Actual!.Items.Remove(FlashActual);
    }

    private static JsonObject Leer(string clave)
    {
        var texto = Datos?.GetString(clave);
        return string.IsNullOrEmpty(texto) ? new JsonObject() : (JsonNode.Parse(texto) as JsonObject ?? new JsonObject());
    }

    /// <summary>Datos flash de la petición actual (se leen una vez y se guardan en memoria).</summary>
    private static JsonObject Actual
    {
        get
        {
            var contexto = Contexto.Actual;
            if (contexto?.Items[FlashActual] is JsonObject cache) return cache;
            var datos = Leer(FlashActual);
            if (contexto != null) contexto.Items[FlashActual] = datos;
            return datos;
        }
    }

    /// <summary>Guarda un dato para la siguiente petición.</summary>
    public static void Flash(string clave, JsonNode? valor)
    {
        var siguiente = Leer(FlashSiguiente);
        siguiente[clave] = valor;
        Datos?.SetString(FlashSiguiente, siguiente.ToJsonString());
    }

    public static JsonNode? FlashGuardado(string clave) => Actual[clave];

    /// <summary>Mensaje para mostrar arriba de la siguiente página (exito, error, aviso, info).</summary>
    public static void Mensaje(string tipo, string texto)
    {
        var siguiente = Leer(FlashSiguiente);
        var lista = siguiente["_mensajes"] as JsonArray ?? new JsonArray();
        lista.Add(new JsonObject { ["tipo"] = tipo, ["texto"] = texto });
        siguiente["_mensajes"] = lista;
        Datos?.SetString(FlashSiguiente, siguiente.ToJsonString());
    }

    public static List<(string Tipo, string Texto)> Mensajes()
    {
        var lista = new List<(string, string)>();
        if (Actual["_mensajes"] is JsonArray mensajes)
        {
            foreach (var m in mensajes)
            {
                lista.Add((m?["tipo"]?.ToString() ?? "info", m?["texto"]?.ToString() ?? ""));
            }
        }
        return lista;
    }
}
