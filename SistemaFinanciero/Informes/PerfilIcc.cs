using System.Buffers.Binary;
using System.Text;

namespace SistemaFinanciero.Informes;

/// <summary>
/// Genera un perfil de color ICC sRGB mínimo (versión 2). PDF/A exige declarar el espacio
/// de color del documento con un "OutputIntent" que incluya un perfil ICC.
/// </summary>
public static class PerfilIcc
{
    public static byte[] Srgb()
    {
        var etiquetas = new List<(string Firma, byte[] Datos)>
        {
            ("desc", Descripcion("sRGB IEC61966-2.1")),
            ("cprt", Texto("Dominio publico")),
            ("wtpt", Xyz(0.9642, 1.0, 0.8249)),
            ("rXYZ", Xyz(0.4361, 0.2225, 0.0139)),
            ("gXYZ", Xyz(0.3851, 0.7169, 0.0971)),
            ("bXYZ", Xyz(0.1431, 0.0606, 0.7141)),
            ("rTRC", Curva(2.2)),
            ("gTRC", Curva(2.2)),
            ("bTRC", Curva(2.2))
        };

        var tablaLargo = 4 + etiquetas.Count * 12;
        var desplazamiento = 128 + tablaLargo;
        var posiciones = new List<(int Pos, int Largo)>();
        var cuerpo = new MemoryStream();
        foreach (var (_, datos) in etiquetas)
        {
            posiciones.Add((desplazamiento + (int)cuerpo.Length, datos.Length));
            cuerpo.Write(datos);
            while (cuerpo.Length % 4 != 0) cuerpo.WriteByte(0);
        }

        var total = 128 + tablaLargo + (int)cuerpo.Length;
        var perfil = new byte[total];
        var s = perfil.AsSpan();
        BinaryPrimitives.WriteUInt32BigEndian(s, (uint)total);
        BinaryPrimitives.WriteUInt32BigEndian(s[8..], 0x02100000);           // versión 2.1
        Encoding.ASCII.GetBytes("mntr").CopyTo(s[12..]);                   // dispositivo: monitor
        Encoding.ASCII.GetBytes("RGB ").CopyTo(s[16..]);
        Encoding.ASCII.GetBytes("XYZ ").CopyTo(s[20..]);
        BinaryPrimitives.WriteUInt16BigEndian(s[24..], 2026);              // fecha de creación
        BinaryPrimitives.WriteUInt16BigEndian(s[26..], 1);
        BinaryPrimitives.WriteUInt16BigEndian(s[28..], 1);
        Encoding.ASCII.GetBytes("acsp").CopyTo(s[36..]);
        Fijo(s[68..], 0.9642); Fijo(s[72..], 1.0); Fijo(s[76..], 0.8249);  // iluminante D50

        BinaryPrimitives.WriteUInt32BigEndian(s[128..], (uint)etiquetas.Count);
        for (var i = 0; i < etiquetas.Count; i++)
        {
            var r = 132 + i * 12;
            Encoding.ASCII.GetBytes(etiquetas[i].Firma).CopyTo(s[r..]);
            BinaryPrimitives.WriteUInt32BigEndian(s[(r + 4)..], (uint)posiciones[i].Pos);
            BinaryPrimitives.WriteUInt32BigEndian(s[(r + 8)..], (uint)posiciones[i].Largo);
        }
        cuerpo.ToArray().CopyTo(perfil, 128 + tablaLargo);
        return perfil;
    }

    private static void Fijo(Span<byte> destino, double valor) =>
        BinaryPrimitives.WriteInt32BigEndian(destino, (int)Math.Round(valor * 65536));

    private static byte[] Xyz(double x, double y, double z)
    {
        var b = new byte[20];
        Encoding.ASCII.GetBytes("XYZ ").CopyTo(b, 0);
        Fijo(b.AsSpan(8), x); Fijo(b.AsSpan(12), y); Fijo(b.AsSpan(16), z);
        return b;
    }

    private static byte[] Curva(double gamma)
    {
        var b = new byte[14];
        Encoding.ASCII.GetBytes("curv").CopyTo(b, 0);
        BinaryPrimitives.WriteUInt32BigEndian(b.AsSpan(8), 1);
        BinaryPrimitives.WriteUInt16BigEndian(b.AsSpan(12), (ushort)Math.Round(gamma * 256));
        return b;
    }

    private static byte[] Texto(string texto)
    {
        var ascii = Encoding.ASCII.GetBytes(texto);
        var b = new byte[8 + ascii.Length + 1];
        Encoding.ASCII.GetBytes("text").CopyTo(b, 0);
        ascii.CopyTo(b, 8);
        return b;
    }

    private static byte[] Descripcion(string texto)
    {
        var ascii = Encoding.ASCII.GetBytes(texto);
        var b = new byte[12 + ascii.Length + 1 + 4 + 4 + 2 + 1 + 67];
        Encoding.ASCII.GetBytes("desc").CopyTo(b, 0);
        BinaryPrimitives.WriteUInt32BigEndian(b.AsSpan(8), (uint)(ascii.Length + 1));
        ascii.CopyTo(b, 12);
        return b;
    }
}
