using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Security.Cryptography.Pkcs;
using System.Security.Cryptography.X509Certificates;
using System.Text;

namespace SistemaFinanciero.Informes;

/// <summary>Color RGB (0-255).</summary>
public readonly record struct ColorPdf(byte R, byte G, byte B)
{
    public static ColorPdf Hex(string hex) => new(
        Convert.ToByte(hex.Substring(1, 2), 16), Convert.ToByte(hex.Substring(3, 2), 16), Convert.ToByte(hex.Substring(5, 2), 16));

    public string Relleno => $"{N(R / 255.0)} {N(G / 255.0)} {N(B / 255.0)} rg";
    public string Trazo => $"{N(R / 255.0)} {N(G / 255.0)} {N(B / 255.0)} RG";

    internal static string N(double v) => Math.Round(v, 3).ToString("0.###", CultureInfo.InvariantCulture);
}

public enum Alineacion { Izquierda, Centro, Derecha }

/// <summary>Una página: el fondo (marca de agua) va debajo del contenido.</summary>
public sealed class PaginaPdf
{
    public StringBuilder Fondo { get; } = new();
    public StringBuilder Contenido { get; } = new();
}

/// <summary>Datos descriptivos del PDF (deben coincidir en el diccionario Info y en los metadatos XMP).</summary>
public sealed record MetadatosPdf(string Titulo, string Autor, string Asunto, string PalabrasClave, string Creador);

/// <summary>Firma digital que se incrusta en el PDF (visible al dar clic en Adobe Reader).</summary>
public sealed record FirmaPdf(X509Certificate2 Certificado, RSA Llave, string Nombre, string Motivo, string Lugar, string Contacto);

/// <summary>
/// Escritor de PDF propio (sin librerías externas): páginas tamaño carta, fuentes TrueType
/// incrustadas, metadatos y perfil de color para PDF/A-1b, y firma digital PKCS#7 (CMS)
/// hecha con System.Security.Cryptography.Pkcs.
/// Las coordenadas se dan en puntos (1/72 de pulgada) desde la esquina superior izquierda.
/// </summary>
public sealed class DocumentoPdf
{
    public const double Ancho = 612;   // 8.5 pulgadas
    public const double Alto = 792;    // 11 pulgadas
    private const int ReservaFirma = 8192;

    private readonly FuenteTrueType _normal;
    private readonly FuenteTrueType _negrita;
    private readonly List<PaginaPdf> _paginas = new();

    /// <summary>Zona del recuadro de firma (página, x, y, ancho, alto).</summary>
    public (int Pagina, double X, double Y, double W, double H)? ZonaFirma { get; set; }

    public DocumentoPdf(FuenteTrueType normal, FuenteTrueType negrita)
    {
        _normal = normal;
        _negrita = negrita;
    }

    public IReadOnlyList<PaginaPdf> Paginas => _paginas;
    public PaginaPdf Actual => _paginas[^1];

    public PaginaPdf NuevaPagina()
    {
        var pagina = new PaginaPdf();
        _paginas.Add(pagina);
        return pagina;
    }

    // ------------------------------------------------------------------
    // Medidas de texto
    // ------------------------------------------------------------------
    public double Medir(string texto, bool negrita, double tamano) => (negrita ? _negrita : _normal).Medir(texto, tamano);

    /// <summary>Corta un texto en líneas que quepan en el ancho indicado.</summary>
    public List<string> Ajustar(string texto, bool negrita, double tamano, double ancho)
    {
        var lineas = new List<string>();
        foreach (var parrafo in (texto ?? "").Replace("\r", "").Split('\n'))
        {
            var actual = "";
            foreach (var palabra in parrafo.Split(' '))
            {
                var prueba = actual == "" ? palabra : actual + " " + palabra;
                if (Medir(prueba, negrita, tamano) <= ancho || actual == "")
                {
                    actual = prueba;
                    // Palabra demasiado larga (ej. una huella SHA-256): se corta por caracteres
                    while (Medir(actual, negrita, tamano) > ancho && actual.Length > 1)
                    {
                        var corte = actual.Length - 1;
                        while (corte > 1 && Medir(actual[..corte], negrita, tamano) > ancho) corte--;
                        lineas.Add(actual[..corte]);
                        actual = actual[corte..];
                    }
                }
                else
                {
                    lineas.Add(actual);
                    actual = palabra;
                }
            }
            lineas.Add(actual);
        }
        return lineas;
    }

    // ------------------------------------------------------------------
    // Dibujo (sobre la página actual)
    // ------------------------------------------------------------------
    private static string N(double v) => ColorPdf.N(v);

    /// <summary>Escribe texto; y es la línea base medida desde arriba.</summary>
    public void Texto(double x, double yBase, string texto, bool negrita, double tamano, ColorPdf color,
                      Alineacion alineacion = Alineacion.Izquierda, double ancho = 0, PaginaPdf? pagina = null)
    {
        if (string.IsNullOrEmpty(texto)) return;
        var medida = Medir(texto, negrita, tamano);
        var xReal = alineacion switch
        {
            Alineacion.Derecha => x + ancho - medida,
            Alineacion.Centro => x + (ancho - medida) / 2,
            _ => x
        };
        (pagina ?? Actual).Contenido.Append($"BT {color.Relleno} /{(negrita ? "F2" : "F1")} {N(tamano)} Tf {N(xReal)} {N(Alto - yBase)} Td <{Hex(WinAnsi.Codificar(texto))}> Tj ET\n");
    }

    public void Rectangulo(double x, double y, double w, double h, ColorPdf? relleno, ColorPdf? borde = null, double grosor = 0.5, PaginaPdf? pagina = null)
    {
        var sb = (pagina ?? Actual).Contenido;
        sb.Append("q ");
        if (relleno != null) sb.Append(relleno.Value.Relleno).Append(' ');
        if (borde != null) sb.Append(borde.Value.Trazo).Append(' ').Append(N(grosor)).Append(" w ");
        sb.Append($"{N(x)} {N(Alto - y - h)} {N(w)} {N(h)} re ");
        sb.Append(relleno != null && borde != null ? "B" : relleno != null ? "f" : "S").Append(" Q\n");
    }

    public void Linea(double x1, double y1, double x2, double y2, ColorPdf color, double grosor = 0.5, PaginaPdf? pagina = null) =>
        (pagina ?? Actual).Contenido.Append($"q {color.Trazo} {N(grosor)} w {N(x1)} {N(Alto - y1)} m {N(x2)} {N(Alto - y2)} l S Q\n");

    public void RectanguloRedondeado(double x, double y, double w, double h, double r, ColorPdf borde, double grosor = 1)
    {
        const double k = 0.5523;
        var y0 = Alto - y - h;
        var sb = Actual.Contenido;
        sb.Append($"q {borde.Trazo} {N(grosor)} w ");
        sb.Append($"{N(x + r)} {N(y0)} m {N(x + w - r)} {N(y0)} l ");
        sb.Append($"{N(x + w - r + r * k)} {N(y0)} {N(x + w)} {N(y0 + r - r * k)} {N(x + w)} {N(y0 + r)} c ");
        sb.Append($"{N(x + w)} {N(y0 + h - r)} l ");
        sb.Append($"{N(x + w)} {N(y0 + h - r + r * k)} {N(x + w - r + r * k)} {N(y0 + h)} {N(x + w - r)} {N(y0 + h)} c ");
        sb.Append($"{N(x + r)} {N(y0 + h)} l ");
        sb.Append($"{N(x + r - r * k)} {N(y0 + h)} {N(x)} {N(y0 + h - r + r * k)} {N(x)} {N(y0 + h - r)} c ");
        sb.Append($"{N(x)} {N(y0 + r)} l ");
        sb.Append($"{N(x)} {N(y0 + r - r * k)} {N(x + r - r * k)} {N(y0)} {N(x + r)} {N(y0)} c S Q\n");
    }

    /// <summary>Texto grande, inclinado y claro detrás del contenido (PDF/A no permite transparencias).</summary>
    public void MarcaDeAgua(PaginaPdf pagina, string texto, ColorPdf color, double tamano = 64, double angulo = 35)
    {
        var rad = angulo * Math.PI / 180;
        var (cos, sen) = (Math.Cos(rad), Math.Sin(rad));
        var ancho = Medir(texto, true, tamano);
        // Se mueve el origen al centro de la página, se gira y se centra el texto
        pagina.Fondo.Append($"q {color.Relleno} {N(cos)} {N(sen)} {N(-sen)} {N(cos)} {N(Ancho / 2)} {N(Alto / 2)} cm ");
        pagina.Fondo.Append($"BT /F2 {N(tamano)} Tf {N(-ancho / 2)} {N(-tamano * 0.35)} Td <{Hex(WinAnsi.Codificar(texto))}> Tj ET Q\n");
    }

    // ------------------------------------------------------------------
    // Escritura del archivo
    // ------------------------------------------------------------------
    public byte[] Generar(MetadatosPdf meta, FirmaPdf? firma)
    {
        var escritor = new EscritorObjetos();
        var fecha = DateTimeOffset.Now;

        // Números de objeto reservados
        var catalogo = escritor.Reservar();
        var paginasRaiz = escritor.Reservar();
        var info = escritor.Reservar();
        var metadatos = escritor.Reservar();
        var icc = escritor.Reservar();
        var fuenteNormal = escritor.Reservar();
        var fuenteNegrita = escritor.Reservar();
        var campoFirma = firma != null ? escritor.Reservar() : 0;
        var valorFirma = firma != null ? escritor.Reservar() : 0;
        var aparienciaFirma = firma != null ? escritor.Reservar() : 0;
        var paginas = _paginas.Select(_ => (Pagina: escritor.Reservar(), Contenido: escritor.Reservar())).ToList();

        escritor.Cabecera();

        // Catálogo con metadatos XMP, OutputIntent (perfil sRGB) y formulario de firma
        var formulario = firma != null ? $" /AcroForm << /Fields [{campoFirma} 0 R] /SigFlags 3 >>" : "";
        escritor.Objeto(catalogo, $"<< /Type /Catalog /Pages {paginasRaiz} 0 R /Metadata {metadatos} 0 R " +
            $"/OutputIntents [<< /Type /OutputIntent /S /GTS_PDFA1 /OutputConditionIdentifier (sRGB IEC61966-2.1) " +
            $"/Info (sRGB IEC61966-2.1) /DestOutputProfile {icc} 0 R >>]{formulario} >>");

        escritor.Objeto(paginasRaiz, $"<< /Type /Pages /Kids [{string.Join(" ", paginas.Select(p => $"{p.Pagina} 0 R"))}] /Count {paginas.Count} >>");

        var recursos = $"<< /Font << /F1 {fuenteNormal} 0 R /F2 {fuenteNegrita} 0 R >> >>";
        for (var i = 0; i < paginas.Count; i++)
        {
            var anotaciones = firma != null && ZonaFirma?.Pagina == i ? $" /Annots [{campoFirma} 0 R]" : "";
            escritor.Objeto(paginas[i].Pagina, $"<< /Type /Page /Parent {paginasRaiz} 0 R /MediaBox [0 0 {N(Ancho)} {N(Alto)}] " +
                $"/Resources {recursos} /Contents {paginas[i].Contenido} 0 R{anotaciones} >>");
            var contenido = Encoding.ASCII.GetBytes(_paginas[i].Fondo.ToString() + _paginas[i].Contenido);
            escritor.Flujo(paginas[i].Contenido, "", Comprimir(contenido), comprimido: true);
        }

        EscribirFuente(escritor, fuenteNormal, _normal);
        EscribirFuente(escritor, fuenteNegrita, _negrita);

        var perfil = PerfilIcc.Srgb();
        escritor.Flujo(icc, "/N 3", Comprimir(perfil), comprimido: true);

        var xmp = Encoding.UTF8.GetBytes(Xmp(meta, fecha));
        escritor.Flujo(metadatos, "/Type /Metadata /Subtype /XML", xmp, comprimido: false);

        escritor.Objeto(info, $"<< /Title {Utf16(meta.Titulo)} /Author {Utf16(meta.Autor)} /Subject {Utf16(meta.Asunto)} " +
            $"/Keywords {Utf16(meta.PalabrasClave)} /Creator {Utf16(meta.Creador)} /Producer {Utf16(meta.Creador)} " +
            $"/CreationDate ({FechaPdf(fecha)}) /ModDate ({FechaPdf(fecha)}) >>");

        if (firma != null)
        {
            var zona = ZonaFirma ?? (0, 0, 0, 0, 0);
            var rect = $"[{N(zona.X)} {N(Alto - zona.Y - zona.H)} {N(zona.X + zona.W)} {N(Alto - zona.Y)}]";
            escritor.Flujo(aparienciaFirma, $"/Type /XObject /Subtype /Form /BBox [0 0 {N(zona.W)} {N(zona.H)}]", Array.Empty<byte>(), comprimido: false);
            escritor.Objeto(campoFirma, $"<< /Type /Annot /Subtype /Widget /FT /Sig /T (Firma) /V {valorFirma} 0 R /F 4 " +
                $"/Rect {rect} /P {paginas[zona.Pagina].Pagina} 0 R /AP << /N {aparienciaFirma} 0 R >> >>");
            escritor.Objeto(valorFirma, "<< /Type /Sig /Filter /Adobe.PPKLite /SubFilter /adbe.pkcs7.detached " +
                "/ByteRange [0 0000000000 0000000000 0000000000] " +
                $"/Contents <{new string('0', ReservaFirma * 2)}> /M ({FechaPdf(fecha)}) " +
                $"/Name {Utf16(firma.Nombre)} /Reason {Utf16(firma.Motivo)} /Location {Utf16(firma.Lugar)} " +
                $"/ContactInfo {Utf16(firma.Contacto)} >>");
        }

        var id = Convert.ToHexString(MD5.HashData(Encoding.UTF8.GetBytes(meta.Titulo + fecha.ToString("O"))));
        var bytes = escritor.Terminar(catalogo, info, id);
        return firma == null ? bytes : Firmar(bytes, firma);
    }

    private static void EscribirFuente(EscritorObjetos escritor, int numero, FuenteTrueType f)
    {
        var descriptor = escritor.Reservar();
        var archivo = escritor.Reservar();
        var anchos = string.Join(" ", Enumerable.Range(32, 224).Select(c => f.Anchos[c]));
        escritor.Objeto(numero, $"<< /Type /Font /Subtype /TrueType /BaseFont /{f.NombrePostScript} /FirstChar 32 /LastChar 255 " +
            $"/Widths [{anchos}] /Encoding /WinAnsiEncoding /FontDescriptor {descriptor} 0 R >>");
        escritor.Objeto(descriptor, $"<< /Type /FontDescriptor /FontName /{f.NombrePostScript} /Flags 32 " +
            $"/FontBBox [{string.Join(" ", f.Caja)}] /ItalicAngle {N(f.AnguloItalica)} /Ascent {f.Ascendente} /Descent {f.Descendente} " +
            $"/CapHeight {f.AlturaMayusculas} /StemV {(f.Negrita ? 120 : 80)} /FontFile2 {archivo} 0 R >>");
        escritor.Flujo(archivo, $"/Length1 {f.Datos.Length}", Comprimir(f.Datos), comprimido: true);
    }

    /// <summary>
    /// Firma digital: calcula una firma CMS/PKCS#7 sobre todo el archivo excepto el hueco
    /// /Contents, y la escribe dentro de ese hueco (así funciona la firma en Adobe Reader).
    /// </summary>
    private static byte[] Firmar(byte[] pdf, FirmaPdf firma)
    {
        var texto = Encoding.Latin1.GetString(pdf);
        var marcaRango = "/ByteRange [0 0000000000 0000000000 0000000000]";
        var posRango = texto.IndexOf(marcaRango, StringComparison.Ordinal);
        var inicioContenido = texto.IndexOf("/Contents <", posRango, StringComparison.Ordinal) + "/Contents ".Length;
        var finContenido = inicioContenido + ReservaFirma * 2 + 2;

        var rango = $"/ByteRange [0 {inicioContenido} {finContenido} {pdf.Length - finContenido}]".PadRight(marcaRango.Length);
        Encoding.ASCII.GetBytes(rango).CopyTo(pdf, posRango);

        var datos = new byte[inicioContenido + (pdf.Length - finContenido)];
        Buffer.BlockCopy(pdf, 0, datos, 0, inicioContenido);
        Buffer.BlockCopy(pdf, finContenido, datos, inicioContenido, pdf.Length - finContenido);

        var cms = new SignedCms(new ContentInfo(datos), detached: true);
        var firmante = new CmsSigner(SubjectIdentifierType.IssuerAndSerialNumber, firma.Certificado, firma.Llave)
        {
            DigestAlgorithm = new Oid("2.16.840.1.101.3.4.2.1"), // SHA-256
            IncludeOption = X509IncludeOption.EndCertOnly
        };
        firmante.SignedAttributes.Add(new Pkcs9SigningTime(DateTime.Now));
        cms.ComputeSignature(firmante);
        var firmaHex = Convert.ToHexString(cms.Encode());
        if (firmaHex.Length > ReservaFirma * 2)
        {
            throw new InvalidOperationException("La firma digital no cabe en el espacio reservado del PDF.");
        }
        Encoding.ASCII.GetBytes(firmaHex).CopyTo(pdf, inicioContenido + 1);
        return pdf;
    }

    // ------------------------------------------------------------------
    // Utilidades
    // ------------------------------------------------------------------
    private static byte[] Comprimir(byte[] datos)
    {
        using var salida = new MemoryStream();
        using (var z = new ZLibStream(salida, CompressionLevel.Optimal, leaveOpen: true))
        {
            z.Write(datos);
        }
        return salida.ToArray();
    }

    private static string Hex(byte[] datos) => Convert.ToHexString(datos);

    /// <summary>Texto en UTF-16 (permite tildes en los metadatos y en la firma).</summary>
    private static string Utf16(string texto) => "<FEFF" + Convert.ToHexString(Encoding.BigEndianUnicode.GetBytes(texto ?? "")) + ">";

    private static string FechaPdf(DateTimeOffset f)
    {
        var o = f.Offset;
        var signo = o < TimeSpan.Zero ? "-" : "+";
        return $"D:{f:yyyyMMddHHmmss}{signo}{Math.Abs(o.Hours):00}'{Math.Abs(o.Minutes):00}'";
    }

    private static string Xml(string texto) => System.Security.SecurityElement.Escape(texto) ?? "";

    private static string Xmp(MetadatosPdf m, DateTimeOffset f)
    {
        var fecha = f.ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture);
        return "<?xpacket begin=\"﻿\" id=\"W5M0MpCehiHzreSzNTczkc9d\"?>\n" +
               "<x:xmpmeta xmlns:x=\"adobe:ns:meta/\">\n<rdf:RDF xmlns:rdf=\"http://www.w3.org/1999/02/22-rdf-syntax-ns#\">\n" +
               "<rdf:Description rdf:about=\"\" xmlns:pdfaid=\"http://www.aiim.org/pdfa/ns/id/\"><pdfaid:part>1</pdfaid:part><pdfaid:conformance>B</pdfaid:conformance></rdf:Description>\n" +
               "<rdf:Description rdf:about=\"\" xmlns:dc=\"http://purl.org/dc/elements/1.1/\"><dc:format>application/pdf</dc:format>" +
               $"<dc:title><rdf:Alt><rdf:li xml:lang=\"x-default\">{Xml(m.Titulo)}</rdf:li></rdf:Alt></dc:title>" +
               $"<dc:creator><rdf:Seq><rdf:li>{Xml(m.Autor)}</rdf:li></rdf:Seq></dc:creator>" +
               $"<dc:description><rdf:Alt><rdf:li xml:lang=\"x-default\">{Xml(m.Asunto)}</rdf:li></rdf:Alt></dc:description></rdf:Description>\n" +
               $"<rdf:Description rdf:about=\"\" xmlns:xmp=\"http://ns.adobe.com/xap/1.0/\"><xmp:CreatorTool>{Xml(m.Creador)}</xmp:CreatorTool>" +
               $"<xmp:CreateDate>{fecha}</xmp:CreateDate><xmp:ModifyDate>{fecha}</xmp:ModifyDate><xmp:MetadataDate>{fecha}</xmp:MetadataDate></rdf:Description>\n" +
               $"<rdf:Description rdf:about=\"\" xmlns:pdf=\"http://ns.adobe.com/pdf/1.3/\"><pdf:Producer>{Xml(m.Creador)}</pdf:Producer>" +
               $"<pdf:Keywords>{Xml(m.PalabrasClave)}</pdf:Keywords></rdf:Description>\n" +
               "</rdf:RDF>\n</x:xmpmeta>\n<?xpacket end=\"w\"?>";
    }

    /// <summary>Escribe los objetos numerados del PDF y la tabla de referencias (xref).</summary>
    private sealed class EscritorObjetos
    {
        private readonly MemoryStream _salida = new();
        private readonly Dictionary<int, long> _posiciones = new();
        private int _siguiente = 1;

        public int Reservar() => _siguiente++;

        public void Cabecera()
        {
            Escribir("%PDF-1.4\n");
            _salida.Write(new byte[] { (byte)'%', 0xE2, 0xE3, 0xCF, 0xD3, (byte)'\n' });
        }

        public void Objeto(int numero, string contenido)
        {
            _posiciones[numero] = _salida.Position;
            Escribir($"{numero} 0 obj\n{contenido}\nendobj\n");
        }

        public void Flujo(int numero, string diccionario, byte[] datos, bool comprimido)
        {
            _posiciones[numero] = _salida.Position;
            var filtro = comprimido ? " /Filter /FlateDecode" : "";
            Escribir($"{numero} 0 obj\n<< {diccionario}{filtro} /Length {datos.Length} >>\nstream\n");
            _salida.Write(datos);
            Escribir("\nendstream\nendobj\n");
        }

        public byte[] Terminar(int catalogo, int info, string id)
        {
            var inicioXref = _salida.Position;
            Escribir($"xref\n0 {_siguiente}\n0000000000 65535 f \n");
            for (var i = 1; i < _siguiente; i++)
            {
                Escribir($"{_posiciones[i]:0000000000} 00000 n \n");
            }
            Escribir($"trailer\n<< /Size {_siguiente} /Root {catalogo} 0 R /Info {info} 0 R /ID [<{id}> <{id}>] >>\nstartxref\n{inicioXref}\n%%EOF\n");
            return _salida.ToArray();
        }

        private void Escribir(string texto) => _salida.Write(Encoding.Latin1.GetBytes(texto));
    }
}
