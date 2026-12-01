using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;

namespace SistemaFinanciero.Core;

/// <summary>
/// Clase para SANITIZAR y VALIDAR los datos que llegan del usuario.
///  1) Sanitizar = limpiar el dato (quitar espacios, etiquetas HTML, caracteres de control...).
///  2) Validar   = comprobar que el dato cumple las reglas del negocio.
///
/// Uso:
///   var datos = new Dictionary&lt;string, object?&gt; { ["usuario"] = Validador.Texto(entrada["usuario"]) };
///   new Validador(datos).Regla("usuario", "requerido|usuario|min:4|max:30", "Usuario").ValidarOFallar();
/// </summary>
public sealed class Validador
{
    private readonly IDictionary<string, object?> _datos;
    private readonly Dictionary<string, string[]> _reglas = new();
    private readonly Dictionary<string, string> _etiquetas = new();
    private readonly Dictionary<string, string> _errores = new();

    public Validador(IDictionary<string, object?> datos) => _datos = datos;

    // ------------------------------------------------------------------
    // SANITIZACIÓN (métodos estáticos)
    // ------------------------------------------------------------------

    /// <summary>Texto de una línea: sin etiquetas HTML, sin caracteres de control, espacios normalizados.</summary>
    public static string Texto(string? valor, int maximo = 0)
    {
        var texto = valor ?? "";
        texto = Regex.Replace(texto, "<[^>]*>", "");
        texto = Regex.Replace(texto, @"[\x00-\x1F\x7F]", " ");
        texto = Regex.Replace(texto, @"\s+", " ").Trim();
        if (maximo > 0 && texto.Length > maximo)
        {
            texto = texto[..maximo];
        }
        return texto;
    }

    public static int? Entero(string? valor) =>
        int.TryParse((valor ?? "").Trim(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var n) ? n : null;

    /// <summary>Normaliza montos: "1,234.50" -> "1234.50". Devuelve "" si viene vacío.</summary>
    public static string Decimal(string? valor)
    {
        var texto = (valor ?? "").Trim().Replace(",", "").Replace(" ", "").Replace("$", "").Replace("B/.", "");
        return Regex.Replace(texto, @"[^0-9.\-]", "");
    }

    public static string Email(string? valor) => Regex.Replace(valor ?? "", @"[^a-zA-Z0-9.!#$%&'*+/=?^_`{|}~@\[\]-]", "").Trim().ToLowerInvariant();

    public static bool Booleano(string? valor) => (valor ?? "").ToLowerInvariant() is "1" or "on" or "true" or "si" or "sí";

    /// <summary>Lista de IDs enteros positivos sin repetir (ej. roles marcados en un formulario).</summary>
    public static List<int> ListaIds(IEnumerable<string> valores) =>
        valores.Select(Entero).Where(id => id is > 0).Select(id => id!.Value).Distinct().ToList();

    /// <summary>Escapa un texto para HTML (previene XSS). Razor ya lo hace al imprimir con @.</summary>
    public static string Escapar(string valor) => WebUtility.HtmlEncode(valor);

    public static bool EsFecha(string valor) =>
        DateTime.TryParseExact(valor, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _);

    // ------------------------------------------------------------------
    // VALIDACIÓN
    // ------------------------------------------------------------------

    public Validador Regla(string campo, string reglas, string? etiqueta = null)
    {
        _reglas[campo] = reglas.Split('|');
        _etiquetas[campo] = etiqueta ?? campo;
        return this;
    }

    /// <summary>Permite agregar un error calculado fuera de las reglas (ej. "usuario ya existe").</summary>
    public Validador AgregarError(string campo, string mensaje)
    {
        _errores.TryAdd(campo, mensaje);
        return this;
    }

    public bool Validar()
    {
        foreach (var (campo, reglas) in _reglas)
        {
            _datos.TryGetValue(campo, out var valor);
            var vacio = valor is null || (valor is string s && s == "") || (valor is System.Collections.ICollection c && c.Count == 0);
            var obligatorio = reglas.Contains("requerido") || reglas.Contains("aceptado");
            if (vacio && !obligatorio)
            {
                continue; // campo opcional sin valor
            }
            foreach (var regla in reglas)
            {
                var partes = regla.Split(':', 2);
                var mensaje = Comprobar(partes[0], valor, partes.Length > 1 ? partes[1] : null, campo);
                if (mensaje != null)
                {
                    _errores.TryAdd(campo, mensaje);
                    break;
                }
            }
        }
        return _errores.Count == 0;
    }

    public Dictionary<string, string> Errores => _errores;

    /// <summary>Valida y, si hay errores, lanza ValidacionException con todos los mensajes.</summary>
    public void ValidarOFallar()
    {
        if (!Validar())
        {
            throw new ValidacionException(_errores);
        }
    }

    private string? Comprobar(string regla, object? valor, string? parametro, string campo)
    {
        var etiqueta = _etiquetas[campo];
        var texto = Convert.ToString(valor, CultureInfo.InvariantCulture) ?? "";
        var n = int.TryParse(parametro, out var p) ? p : 0;

        return regla switch
        {
            "requerido" => valor is null || texto == "" || (valor is System.Collections.ICollection c && c.Count == 0)
                ? $"El campo {etiqueta} es obligatorio." : null,
            "email" => !Regex.IsMatch(texto, @"^[^@\s]+@[^@\s]+\.[^@\s]+$")
                ? $"{etiqueta} no es un correo electrónico válido." : null,
            "min" => texto.Length < n ? $"{etiqueta} debe tener al menos {parametro} caracteres." : null,
            "max" => texto.Length > n ? $"{etiqueta} no puede tener más de {parametro} caracteres." : null,
            "entero" => !int.TryParse(texto, out _) ? $"{etiqueta} debe ser un número entero." : null,
            "decimal" => !Regex.IsMatch(texto, @"^\d{1,13}(\.\d{1,2})?$")
                ? $"{etiqueta} debe ser un monto válido (máximo 2 decimales, sin negativos)." : null,
            "positivo" => !(decimal.TryParse(texto, NumberStyles.Number, CultureInfo.InvariantCulture, out var d) && d > 0)
                ? $"{etiqueta} debe ser mayor que cero." : null,
            "fecha" => !EsFecha(texto) ? $"{etiqueta} debe ser una fecha válida (AAAA-MM-DD)." : null,
            "fecha_desde" => EsFecha(texto) && EsFecha(Valor(parametro)) && string.CompareOrdinal(texto, Valor(parametro)) < 0
                ? $"{etiqueta} no puede ser anterior a {(_etiquetas.GetValueOrDefault(parametro!) ?? parametro)!.ToLowerInvariant()}." : null,
            "en" => !(parametro ?? "").Split(',').Contains(texto) ? $"{etiqueta} tiene un valor no permitido." : null,
            "usuario" => !Regex.IsMatch(texto, @"^[a-zA-Z0-9._-]+$")
                ? $"{etiqueta} solo puede contener letras, números, punto, guion y guion bajo." : null,
            "nombre" => !Regex.IsMatch(texto, @"^[\p{L} .'-]+$")
                ? $"{etiqueta} solo puede contener letras y espacios." : null,
            "contrasena_segura" => texto.Length < 8 || !Regex.IsMatch(texto, "[A-Z]") || !Regex.IsMatch(texto, "[a-z]") || !Regex.IsMatch(texto, @"\d")
                ? $"{etiqueta} debe tener mínimo 8 caracteres, con mayúscula, minúscula y número." : null,
            "igual" => texto != Valor(parametro) ? $"{etiqueta} no coincide." : null,
            "codigo_cuenta" => !Regex.IsMatch(texto, @"^[1-7]\d{0,19}$")
                ? $"{etiqueta} debe contener solo dígitos y empezar con la clase (1 a 7)." : null,
            "aceptado" => !Booleano(texto) ? $"Debe aceptar: {etiqueta}." : null,
            _ => throw new ArgumentException($"Regla de validación desconocida: {regla}")
        };
    }

    private string Valor(string? campo) =>
        campo != null && _datos.TryGetValue(campo, out var v) ? Convert.ToString(v, CultureInfo.InvariantCulture) ?? "" : "";
}
