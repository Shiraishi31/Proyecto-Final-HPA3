using System.Buffers.Binary;
using System.Text;

namespace SistemaFinanciero.Informes;

/// <summary>
/// Lee una fuente TrueType (.ttf) para incrustarla en el PDF (PDF/A exige fuentes incrustadas)
/// y para medir el ancho del texto (alinear a la derecha, cortar líneas largas).
/// Se usa la codificación WinAnsi (letras con tilde, ñ, º, etc.).
/// </summary>
public sealed class FuenteTrueType
{
    public byte[] Datos { get; }
    public string NombrePostScript { get; }
    public int UnidadesPorEm { get; }
    public int[] Caja { get; } = new int[4];
    public int Ascendente { get; }
    public int Descendente { get; }
    public int AlturaMayusculas { get; }
    public double AnguloItalica { get; }
    public bool Negrita { get; }

    /// <summary>Ancho (en milésimas de em) de cada código WinAnsi 32..255.</summary>
    public int[] Anchos { get; } = new int[256];

    private readonly Dictionary<string, (int Inicio, int Largo)> _tablas = new();

    public FuenteTrueType(string ruta)
    {
        Datos = File.ReadAllBytes(ruta);
        var numTablas = U16(4);
        for (var i = 0; i < numTablas; i++)
        {
            var r = 12 + i * 16;
            _tablas[Encoding.ASCII.GetString(Datos, r, 4)] = ((int)U32(r + 8), (int)U32(r + 12));
        }

        var head = _tablas["head"].Inicio;
        UnidadesPorEm = U16(head + 18);
        for (var i = 0; i < 4; i++) Caja[i] = Escalar(S16(head + 36 + i * 2));

        var hhea = _tablas["hhea"].Inicio;
        var numMetricas = U16(hhea + 34);
        Ascendente = Escalar(S16(hhea + 4));
        Descendente = Escalar(S16(hhea + 6));

        if (_tablas.TryGetValue("OS/2", out var os2))
        {
            Negrita = U16(os2.Inicio + 4) >= 600;
            AlturaMayusculas = U16(os2.Inicio) >= 2 ? Escalar(S16(os2.Inicio + 88)) : Ascendente;
        }
        else
        {
            AlturaMayusculas = Ascendente;
        }
        if (_tablas.TryGetValue("post", out var post))
        {
            AnguloItalica = S16(post.Inicio + 4) + U16(post.Inicio + 6) / 65536.0;
        }
        NombrePostScript = LeerNombre(6) ?? Path.GetFileNameWithoutExtension(ruta);

        var hmtx = _tablas["hmtx"].Inicio;
        int Avance(int glifo) => U16(hmtx + Math.Min(glifo, numMetricas - 1) * 4);
        for (var codigo = 32; codigo < 256; codigo++)
        {
            var unicode = WinAnsi.AUnicode(codigo);
            var glifo = unicode == 0 ? 0 : Glifo(unicode);
            Anchos[codigo] = glifo == 0 ? 0 : (int)Math.Round(Avance(glifo) * 1000.0 / UnidadesPorEm);
        }
    }

    /// <summary>Ancho de un texto en puntos.</summary>
    public double Medir(string texto, double tamano)
    {
        double total = 0;
        foreach (var b in WinAnsi.Codificar(texto)) total += Anchos[b];
        return total * tamano / 1000.0;
    }

    private int Escalar(int valor) => (int)Math.Round(valor * 1000.0 / UnidadesPorEm);

    /// <summary>Busca el glifo de un carácter Unicode en la tabla cmap (formato 4, Windows Unicode).</summary>
    private int Glifo(int unicode)
    {
        var cmap = _tablas["cmap"].Inicio;
        var n = U16(cmap + 2);
        for (var i = 0; i < n; i++)
        {
            var r = cmap + 4 + i * 8;
            if (U16(r) != 3 || U16(r + 2) != 1) continue;
            var t = cmap + (int)U32(r + 4);
            if (U16(t) != 4) continue;
            var segmentos = U16(t + 6) / 2;
            var finales = t + 14;
            var iniciales = finales + segmentos * 2 + 2;
            var deltas = iniciales + segmentos * 2;
            var rangos = deltas + segmentos * 2;
            for (var s = 0; s < segmentos; s++)
            {
                if (unicode > U16(finales + s * 2)) continue;
                var inicio = U16(iniciales + s * 2);
                if (unicode < inicio) return 0;
                var delta = S16(deltas + s * 2);
                var desplazamiento = U16(rangos + s * 2);
                if (desplazamiento == 0) return (unicode + delta) & 0xFFFF;
                var pos = rangos + s * 2 + desplazamiento + (unicode - inicio) * 2;
                var glifo = U16(pos);
                return glifo == 0 ? 0 : (glifo + delta) & 0xFFFF;
            }
            return 0;
        }
        return 0;
    }

    private string? LeerNombre(int id)
    {
        if (!_tablas.TryGetValue("name", out var name)) return null;
        var t = name.Inicio;
        var cantidad = U16(t + 2);
        var almacen = t + U16(t + 4);
        for (var i = 0; i < cantidad; i++)
        {
            var r = t + 6 + i * 12;
            if (U16(r + 6) != id) continue;
            var largo = U16(r + 8);
            var pos = almacen + U16(r + 10);
            return U16(r) == 3
                ? Encoding.BigEndianUnicode.GetString(Datos, pos, largo)
                : Encoding.Latin1.GetString(Datos, pos, largo);
        }
        return null;
    }

    private int U16(int pos) => BinaryPrimitives.ReadUInt16BigEndian(Datos.AsSpan(pos));
    private short S16(int pos) => BinaryPrimitives.ReadInt16BigEndian(Datos.AsSpan(pos));
    private uint U32(int pos) => BinaryPrimitives.ReadUInt32BigEndian(Datos.AsSpan(pos));
}

/// <summary>Codificación WinAnsi (la que usan las fuentes estándar de PDF para español).</summary>
public static class WinAnsi
{
    private static readonly int[] Especiales =
    {
        0x20AC, 0, 0x201A, 0x0192, 0x201E, 0x2026, 0x2020, 0x2021, 0x02C6, 0x2030, 0x0160, 0x2039, 0x0152, 0, 0x017D, 0,
        0, 0x2018, 0x2019, 0x201C, 0x201D, 0x2022, 0x2013, 0x2014, 0x02DC, 0x2122, 0x0161, 0x203A, 0x0153, 0, 0x017E, 0x0178
    };

    public static int AUnicode(int codigo) => codigo switch
    {
        < 32 or 127 => 0,
        < 128 => codigo,
        < 160 => Especiales[codigo - 128],
        _ => codigo
    };

    public static byte[] Codificar(string texto)
    {
        var salida = new byte[texto.Length];
        for (var i = 0; i < texto.Length; i++)
        {
            int c = texto[i];
            if (c is >= 32 and < 127 or >= 160 and <= 255)
            {
                salida[i] = (byte)c;
                continue;
            }
            var pos = Array.IndexOf(Especiales, c);
            salida[i] = pos >= 0 ? (byte)(128 + pos) : (byte)'?';
        }
        return salida;
    }
}
