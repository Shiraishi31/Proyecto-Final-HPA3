using System.Globalization;
using System.Net;
using Microsoft.AspNetCore.Html;

namespace SistemaFinanciero.Core;

/// <summary>Funciones de ayuda para las vistas (formatos, insignias, formularios).</summary>
public static class Ayudas
{
    private static readonly CultureInfo Cultura = CultureInfo.InvariantCulture;
    private static string E(string? texto) => WebUtility.HtmlEncode(texto ?? "");

    // ---------------- Formatos ----------------
    public static string Fecha(DateTime? valor) => valor == null ? "—" : valor.Value.ToString("dd/MM/yyyy", Cultura);

    public static string FechaHora(DateTime? valor) =>
        valor == null ? "—" : valor.Value.ToString("dd/MM/yyyy ", Cultura) + Hora(valor.Value);

    public static string Hora(DateTime valor) => valor.ToString("hh:mm ", Cultura) + (valor.Hour < 12 ? "am" : "pm");

    public static string Fecha(string? valor) =>
        DateTime.TryParse(valor, Cultura, DateTimeStyles.None, out var d) ? Fecha(d) : "—";

    public static string Monto(decimal valor) => Dinero.Formatear(Dinero.ACentavos(valor));

    public static string Iniciales(string? nombre)
    {
        var partes = (nombre ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2);
        var letras = string.Concat(partes.Select(p => char.ToUpperInvariant(p[0])));
        return letras == "" ? "?" : letras;
    }

    // ---------------- Insignias ----------------
    public static IHtmlContent InsigniaIntegridad(string? estado) => new HtmlString(estado switch
    {
        "VALIDO" => "<span class=\"insignia insignia-exito\">Autorizado y válido</span>",
        "ALTERADO" => "<span class=\"insignia insignia-peligro\">Falta por permiso</span>",
        _ => "<span class=\"insignia insignia-gris\">Sin autorizar</span>"
    });

    public static IHtmlContent InsigniaAccion(string accion)
    {
        var clase = accion switch
        {
            "INSERT" => "insignia-exito",
            "UPDATE" => "insignia-info",
            "DELETE" or "ANULAR" or "LOGIN_FALLIDO" => "insignia-peligro",
            "AUTHORIZE" => "insignia-aviso",
            _ => "insignia-gris"
        };
        return new HtmlString($"<span class=\"insignia sin-punto {clase}\">{E(accion)}</span>");
    }

    /// <summary>Firma imaginaria del Gerente Financiero (en gris si no está autorizado).</summary>
    public static IHtmlContent FirmaGerente(bool firmado, bool fondoOscuro = false)
    {
        var clase = "firma-gerente" + (firmado ? "" : " sin-firmar");
        var imagen = fondoOscuro ? "/img/firma_gerente_dorada.png" : "/img/firma_gerente.png";
        var pie = firmado ? "Gerente Financiero" : "Firma pendiente";
        return new HtmlString($"<div class=\"{clase}\"><img src=\"{imagen}\" alt=\"Firma del Gerente Financiero\"><span>{pie}</span></div>");
    }

    // ---------------- Menú ----------------
    public static string SeccionActual(string? controlador) => controlador switch
    {
        "Cuentas" or "Asientos" => "Contabilidad",
        "Informes" or "Cierre" => "Informes",
        "Usuarios" or "Roles" or "Auditoria" => "Seguridad",
        _ => "General"
    };

    // ---------------- Formularios (datos y errores del intento anterior) ----------------
    public static string Old(string campo, string? porDefecto = "") =>
        Sesion.FlashGuardado("_old")?[campo] is System.Text.Json.Nodes.JsonArray a && a.Count > 0
            ? a[0]?.ToString() ?? ""
            : porDefecto ?? "";

    public static List<string> OldLista(string campo) =>
        Sesion.FlashGuardado("_old")?[campo] is System.Text.Json.Nodes.JsonArray a
            ? a.Select(v => v?.ToString() ?? "").ToList()
            : new List<string>();

    public static bool HayOld => Sesion.FlashGuardado("_old") != null;

    public static string? Error(string campo) => Sesion.FlashGuardado("_errores")?[campo]?.ToString();

    public static IHtmlContent ErrorCampo(string campo)
    {
        var mensaje = Error(campo);
        return new HtmlString(mensaje == null ? "" : $"<span class=\"campo-error\">{E(mensaje)}</span>");
    }

    public static string TieneError(string campo) => Error(campo) != null ? " es-invalido" : "";

    // ---------------- Paginación ----------------
    /// <summary>Enlaces de páginas que conservan los filtros de la lista.</summary>
    public static IHtmlContent Paginacion(int pagina, int paginas, long total, Dictionary<string, string> filtros)
    {
        string Enlace(int p) => "?" + string.Join("&", filtros.Where(f => f.Value != "")
            .Select(f => $"{Uri.EscapeDataString(f.Key)}={Uri.EscapeDataString(f.Value)}").Append($"pagina={p}"));
        var html = new System.Text.StringBuilder($"<div class=\"paginacion\"><span>{total} registro(s) · página {pagina} de {paginas}</span>");
        if (paginas > 1)
        {
            html.Append("<div class=\"paginas\">");
            if (pagina > 1) html.Append($"<a href=\"{E(Enlace(pagina - 1))}\">‹</a>");
            for (var i = Math.Max(1, pagina - 2); i <= Math.Min(paginas, pagina + 2); i++)
            {
                html.Append(i == pagina ? $"<span class=\"actual\">{i}</span>" : $"<a href=\"{E(Enlace(i))}\">{i}</a>");
            }
            if (pagina < paginas) html.Append($"<a href=\"{E(Enlace(pagina + 1))}\">›</a>");
            html.Append("</div>");
        }
        return new HtmlString(html.Append("</div>").ToString());
    }

    // ---------------- Íconos SVG (solo en botones de una sola acción, alertas y buscadores) ----------------
    private static readonly Dictionary<string, string> Trazos = new()
    {
        ["inicio"] = "<path d=\"M3 10.5 12 3l9 7.5V20a1 1 0 0 1-1 1h-5v-6H9v6H4a1 1 0 0 1-1-1z\"/>",
        ["usuarios"] = "<circle cx=\"9\" cy=\"8\" r=\"3.5\"/><path d=\"M2.5 20a6.5 6.5 0 0 1 13 0\"/><path d=\"M16 4.5a3.5 3.5 0 0 1 0 7\"/><path d=\"M18.5 14a6 6 0 0 1 3 6\"/>",
        ["escudo"] = "<path d=\"M12 3l8 3v6c0 4.5-3.4 8.3-8 9-4.6-.7-8-4.5-8-9V6z\"/><path d=\"m9 12 2 2 4-4\"/>",
        ["escudo-alerta"] = "<path d=\"M12 3l8 3v6c0 4.5-3.4 8.3-8 9-4.6-.7-8-4.5-8-9V6z\"/><path d=\"M12 8v5M12 16h.01\"/>",
        ["libro"] = "<path d=\"M4 4.5A1.5 1.5 0 0 1 5.5 3H20v15H5.5A1.5 1.5 0 0 0 4 19.5z\"/><path d=\"M4 19.5A1.5 1.5 0 0 0 5.5 21H20v-3\"/><path d=\"M8 7h8M8 11h6\"/>",
        ["diario"] = "<path d=\"M14 3H6a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V9z\"/><path d=\"M14 3v6h6M8 13h8M8 17h5\"/>",
        ["grafico"] = "<path d=\"M3 3v18h18\"/><path d=\"M7 17v-5M12 17V8M17 17v-3\"/>",
        ["candado"] = "<rect x=\"4\" y=\"10\" width=\"16\" height=\"11\" rx=\"2\"/><path d=\"M8 10V7a4 4 0 0 1 8 0v3M12 14v3\"/>",
        ["actividad"] = "<path d=\"M3 12h4l3-8 4 16 3-8h4\"/>",
        ["salir"] = "<path d=\"M15 4h3a2 2 0 0 1 2 2v12a2 2 0 0 1-2 2h-3\"/><path d=\"M10 17l-5-5 5-5M5 12h11\"/>",
        ["mas"] = "<path d=\"M12 5v14M5 12h14\"/>",
        ["editar"] = "<path d=\"M4 20h4L19 9a2.8 2.8 0 0 0-4-4L4 16z\"/><path d=\"M13.5 6.5l4 4\"/>",
        ["ver"] = "<path d=\"M2 12s3.6-7 10-7 10 7 10 7-3.6 7-10 7S2 12 2 12z\"/><circle cx=\"12\" cy=\"12\" r=\"3\"/>",
        ["basura"] = "<path d=\"M4 7h16M10 11v6M14 11v6M5 7l1 13a1 1 0 0 0 1 1h10a1 1 0 0 0 1-1l1-13M9 7V4h6v3\"/>",
        ["encender"] = "<path d=\"M12 3v9\"/><path d=\"M6.4 6.4a8 8 0 1 0 11.2 0\"/>",
        ["buscar"] = "<circle cx=\"11\" cy=\"11\" r=\"7\"/><path d=\"m20 20-3.5-3.5\"/>",
        ["check"] = "<path d=\"m5 12 5 5 9-10\"/>",
        ["x"] = "<path d=\"M6 6l12 12M18 6 6 18\"/>",
        ["alerta"] = "<path d=\"M12 3 2 20h20z\"/><path d=\"M12 10v4M12 17h.01\"/>",
        ["info"] = "<circle cx=\"12\" cy=\"12\" r=\"9\"/><path d=\"M12 11v5M12 8h.01\"/>",
        ["descargar"] = "<path d=\"M12 3v12M7 10l5 5 5-5\"/><path d=\"M4 20h16\"/>",
        ["llave"] = "<circle cx=\"8\" cy=\"15\" r=\"4\"/><path d=\"m11 12 9-9M17 6l3 3M14 9l2 2\"/>",
        ["firma"] = "<path d=\"M3 21c3 0 4-3 6-3s2 3 4 3 3-2 5-2\"/><path d=\"M14 4l6 6-8 8H6v-6z\"/>",
        ["anular"] = "<circle cx=\"12\" cy=\"12\" r=\"9\"/><path d=\"M5.6 5.6l12.8 12.8\"/>",
        ["calendario"] = "<rect x=\"3\" y=\"5\" width=\"18\" height=\"16\" rx=\"2\"/><path d=\"M3 10h18M8 3v4M16 3v4\"/>",
        ["volver"] = "<path d=\"M19 12H5M11 18l-6-6 6-6\"/>",
        ["menu"] = "<path d=\"M4 6h16M4 12h16M4 18h16\"/>",
        ["balanza"] = "<path d=\"M12 3v18M7 21h10M5 7h14\"/><path d=\"M5 7l-3 6a3 3 0 0 0 6 0zM19 7l-3 6a3 3 0 0 0 6 0z\"/>",
        ["dinero"] = "<rect x=\"2\" y=\"6\" width=\"20\" height=\"12\" rx=\"2\"/><circle cx=\"12\" cy=\"12\" r=\"2.5\"/><path d=\"M6 12h.01M18 12h.01\"/>",
        ["tendencia"] = "<path d=\"M3 17l6-6 4 4 8-8\"/><path d=\"M15 7h6v6\"/>",
        ["filtro"] = "<path d=\"M3 5h18l-7 8v6l-4 2v-8z\"/>"
    };

    public static IHtmlContent Icono(string nombre, string clase = "") =>
        new HtmlString($"<svg class=\"icono {E(clase)}\" viewBox=\"0 0 24 24\" aria-hidden=\"true\">{(Trazos.TryGetValue(nombre, out var t) ? t : Trazos["info"])}</svg>");
}
