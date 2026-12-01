using System.Globalization;
using System.Text.RegularExpressions;

namespace SistemaFinanciero.Core;

/// <summary>
/// Manejo de montos en CENTAVOS enteros (long) para no perder precisión con decimales.
/// </summary>
public static class Dinero
{
    private static readonly CultureInfo Formato = CultureInfo.GetCultureInfo("en-US");

    public static long ACentavos(decimal monto) => (long)Math.Round(monto * 100m, MidpointRounding.AwayFromZero);

    public static long ACentavos(string? monto)
    {
        var texto = (monto ?? "").Trim().Replace(",", "");
        if (texto == "") return 0;
        var m = Regex.Match(texto, @"^(-)?(\d*)(?:\.(\d*))?$");
        if (!m.Success)
        {
            return decimal.TryParse(texto, NumberStyles.Any, CultureInfo.InvariantCulture, out var d) ? ACentavos(d) : 0;
        }
        var entero = m.Groups[2].Value == "" ? 0 : long.Parse(m.Groups[2].Value);
        var decimales = (m.Groups[3].Value + "000")[..3];
        var tres = int.Parse(decimales);
        var centavos = entero * 100 + tres / 10 + (tres % 10 >= 5 ? 1 : 0);
        return m.Groups[1].Value == "-" ? -centavos : centavos;
    }

    /// <summary>Centavos a texto decimal sin separadores: 123456 -> "1234.56".</summary>
    public static string ADecimal(long centavos)
    {
        var signo = centavos < 0 ? "-" : "";
        var abs = Math.Abs(centavos);
        return $"{signo}{abs / 100}.{abs % 100:00}";
    }

    public static decimal AMonto(long centavos) => centavos / 100m;

    /// <summary>Formato para mostrar: 1,234.56 (o (1,234.56) si es negativo y se piden paréntesis).</summary>
    public static string Formatear(long centavos, bool parentesis = false)
    {
        var texto = (Math.Abs(centavos) / 100m).ToString("#,##0.00", Formato);
        if (centavos < 0)
        {
            return parentesis ? $"({texto})" : $"-{texto}";
        }
        return texto;
    }
}
