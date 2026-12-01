using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using SistemaFinanciero.Core;
using SistemaFinanciero.Entidades;
using SistemaFinanciero.Seguridad;
using SistemaFinanciero.Servicios;

namespace SistemaFinanciero.Informes;

/// <summary>Resultado de generar un PDF.</summary>
public sealed record ResultadoPdf(byte[] Pdf, string Estado, string Hash, string Firmante);

/// <summary>
/// Genera los tres informes en PDF/A-1b firmado digitalmente.
///  - Si el período está autorizado y sin cambios: lo firma el Gerente Financiero.
///  - Si los datos cambiaron: marca de agua "FALTA FIRMA" y lo firma solo el sistema.
///  - Si no está autorizado: marca de agua "BORRADOR" y lo firma solo el sistema.
/// </summary>
public sealed class GeneradorInformes
{
    // Medidas en puntos (carta: 612 x 792)
    private const double Izquierda = 42.5;
    private const double AnchoUtil = DocumentoPdf.Ancho - 85;
    private const double InicioContenido = 116;
    private const double LimiteInferior = DocumentoPdf.Alto - 70;

    private static readonly ColorPdf Negro = ColorPdf.Hex("#111111");
    private static readonly ColorPdf Dorado = ColorPdf.Hex("#C9A227");
    private static readonly ColorPdf DoradoClaro = ColorPdf.Hex("#E8D48F");
    private static readonly ColorPdf Blanco = ColorPdf.Hex("#FFFFFF");
    private static readonly ColorPdf Texto = ColorPdf.Hex("#1D2939");
    private static readonly ColorPdf Gris = ColorPdf.Hex("#667085");
    private static readonly ColorPdf GrisClaro = ColorPdf.Hex("#98A2B3");
    private static readonly ColorPdf FondoFila = ColorPdf.Hex("#F2F4F7");
    private static readonly ColorPdf FondoTotal = ColorPdf.Hex("#EAECF0");
    private static readonly ColorPdf Verde = ColorPdf.Hex("#1B7F4C");
    private static readonly ColorPdf Rojo = ColorPdf.Hex("#B42318");

    private readonly InformeServicio _informes;
    private readonly CierreServicio _cierres;
    private DocumentoPdf _pdf = null!;
    private double _y;

    public GeneradorInformes(InformeServicio informes, CierreServicio cierres)
    {
        _informes = informes;
        _cierres = cierres;
    }

    public ResultadoPdf Generar(string tipo, Periodo periodo)
    {
        var verificacion = _cierres.VerificarInforme(periodo, tipo);
        var estado = verificacion.Estado;
        var hash = new ServicioHashIntegridad().Transformar(_informes.DatosParaFirma(tipo, periodo));
        var titulo = InformeServicio.NombreInforme(tipo);
        var subtitulo = (tipo == "BALANCE_GENERAL"
            ? $"Al {FechaLarga(periodo.FechaFin)} (período {periodo.Nombre})"
            : $"Del {FechaLarga(periodo.FechaInicio)} al {FechaLarga(periodo.FechaFin)}") + " - Cifras en balboas (B/.)";

        var certificado = estado == CierreServicio.Valido
            ? _cierres.CertificadoParaPdf(verificacion.Cierre!)
            : _cierres.CertificadoSistema();
        var firmante = estado == CierreServicio.Valido ? verificacion.Cierre!.AutorizadoPorNombre : "Sistema Financiero";

        _pdf = new DocumentoPdf(
            new FuenteTrueType(Configuracion.Ruta("Recursos", "Fuentes", "LiberationSans-Regular.ttf")),
            new FuenteTrueType(Configuracion.Ruta("Recursos", "Fuentes", "LiberationSans-Bold.ttf")));
        NuevaPagina();

        switch (tipo)
        {
            case "DIARIO_GENERAL": Diario(_informes.Diario(periodo)); break;
            case "ESTADO_RESULTADOS": Resultados(_informes.Resultados(periodo)); break;
            default: Balance(_informes.Balance(periodo)); break;
        }
        BloqueFirma(verificacion, certificado);
        EncabezadosYPies(titulo, subtitulo, estado, hash);

        var empresa = Configuracion.Texto("App:Empresa");
        var meta = new MetadatosPdf($"{titulo} - {subtitulo}", empresa, $"Informe financiero - {empresa}",
                                    $"informe financiero, firma digital, {titulo}", "Sistema Financiero (C# ASP.NET Core)");
        using var cert = X509Certificate2.CreateFromPem(certificado.CertificadoPem);
        using var llave = RSA.Create();
        llave.ImportFromEncryptedPem(certificado.LlavePem, certificado.Frase);
        var motivo = estado switch
        {
            CierreServicio.Valido => "Autorización del cierre: informe veraz",
            CierreServicio.Alterado => "Emisión de informe: falta firma (datos alterados)",
            _ => "Emisión de borrador pendiente de autorización"
        };
        var firma = new FirmaPdf(cert, llave, firmante, motivo, Configuracion.Texto("Firma:Localidad"),
                                 verificacion.Cierre?.AutorizadoPorEmail ?? "");
        return new ResultadoPdf(_pdf.Generar(meta, firma), estado, hash, firmante);
    }

    // ------------------------------------------------------------------
    // Páginas, encabezado y pie
    // ------------------------------------------------------------------
    private void NuevaPagina()
    {
        _pdf.NuevaPagina();
        _y = InicioContenido;
    }

    /// <summary>Si el siguiente bloque no cabe, pasa a una página nueva.</summary>
    private void Espacio(double alto)
    {
        if (_y + alto > LimiteInferior) NuevaPagina();
    }

    private void EncabezadosYPies(string titulo, string subtitulo, string estado, string hash)
    {
        var (etiqueta, colorEtiqueta) = estado switch
        {
            CierreServicio.Valido => ("AUTORIZADO", Verde),
            CierreServicio.Alterado => ("FALTA FIRMA", Rojo),
            _ => ("BORRADOR", Gris)
        };
        var empresa = Configuracion.Texto("App:Empresa");
        var generado = $"Generado por {(Auth.Nombre == "" ? "Sistema" : Auth.Nombre)} el {Ayudas.FechaHora(DateTime.Now)} - {Configuracion.Texto("App:Nombre")}";
        var total = _pdf.Paginas.Count;
        for (var i = 0; i < total; i++)
        {
            var p = _pdf.Paginas[i];
            if (estado != CierreServicio.Valido)
            {
                _pdf.MarcaDeAgua(p, etiqueta, estado == CierreServicio.Alterado ? ColorPdf.Hex("#FADEDC") : ColorPdf.Hex("#EAECF0"));
            }
            // Encabezado
            _pdf.Texto(Izquierda, 46, empresa, true, 13, Negro, pagina: p);
            var anchoEtiqueta = AnchoUtil * 0.35;
            _pdf.Rectangulo(Izquierda + AnchoUtil - anchoEtiqueta, 33, anchoEtiqueta, 17, null, colorEtiqueta, 1.1, p);
            _pdf.Texto(Izquierda + AnchoUtil - anchoEtiqueta, 44.5, etiqueta, true, 8, colorEtiqueta, Alineacion.Centro, anchoEtiqueta, p);
            _pdf.Texto(Izquierda, 60, $"RUC {Configuracion.Texto("App:Ruc")}", false, 8, Gris, pagina: p);
            _pdf.Texto(Izquierda, 80, titulo.ToUpperInvariant(), true, 12, Negro, pagina: p);
            _pdf.Texto(Izquierda, 93, subtitulo, false, 8, Gris, pagina: p);
            _pdf.Linea(Izquierda, 100, Izquierda + AnchoUtil, 100, Dorado, 1.2, p);

            // Pie
            var yPie = DocumentoPdf.Alto - 51;
            _pdf.Linea(Izquierda, yPie, Izquierda + AnchoUtil, yPie, ColorPdf.Hex("#D2D6DC"), 0.5, p);
            _pdf.Texto(Izquierda, yPie + 11, generado, false, 7, Gris, pagina: p);
            _pdf.Texto(Izquierda, yPie + 11, $"Página {i + 1} de {total}", false, 7, Gris, Alineacion.Derecha, AnchoUtil, p);
            _pdf.Texto(Izquierda, yPie + 22, $"Huella SHA-256 de los datos del informe: {hash}", false, 7, Gris, pagina: p);
        }
    }

    // ------------------------------------------------------------------
    // Tabla sencilla: cada celda con su ancho (en %), alineación y estilo
    // ------------------------------------------------------------------
    private sealed record Celda(string Texto, double Porcentaje, Alineacion Alineacion = Alineacion.Izquierda,
                                bool Negrita = false, ColorPdf? Color = null, double Sangria = 0);

    private double Fila(IReadOnlyList<Celda> celdas, double tamano, ColorPdf? fondo = null, double relleno = 3,
                        Action? alSaltarPagina = null, ColorPdf? lineaSuperiorEnUltima = null)
    {
        var interlineado = tamano * 1.25;
        var lineas = celdas.Select(c => _pdf.Ajustar(c.Texto, c.Negrita, tamano, AnchoUtil * c.Porcentaje / 100 - 2 * relleno - c.Sangria)).ToList();
        var alto = lineas.Max(l => l.Count) * interlineado + 2 * relleno;
        if (_y + alto > LimiteInferior)
        {
            NuevaPagina();
            alSaltarPagina?.Invoke();
        }
        if (fondo != null) _pdf.Rectangulo(Izquierda, _y, AnchoUtil, alto, fondo);
        var x = Izquierda;
        for (var i = 0; i < celdas.Count; i++)
        {
            var c = celdas[i];
            var ancho = AnchoUtil * c.Porcentaje / 100;
            if (lineaSuperiorEnUltima != null && i == celdas.Count - 1)
            {
                _pdf.Linea(x + relleno, _y, x + ancho - relleno, _y, lineaSuperiorEnUltima.Value, 0.6);
            }
            for (var n = 0; n < lineas[i].Count; n++)
            {
                var yBase = _y + relleno + tamano * 0.95 + n * interlineado;
                _pdf.Texto(x + relleno + c.Sangria, yBase, lineas[i][n], c.Negrita, tamano, c.Color ?? Texto,
                           c.Alineacion, ancho - 2 * relleno - c.Sangria);
            }
            x += ancho;
        }
        _y += alto;
        return alto;
    }

    private void Parrafo(string texto, double tamano, ColorPdf color, double espacioAntes = 6)
    {
        _y += espacioAntes;
        foreach (var linea in _pdf.Ajustar(texto, false, tamano, AnchoUtil))
        {
            Espacio(tamano * 1.3);
            _pdf.Texto(Izquierda, _y + tamano, linea, false, tamano, color);
            _y += tamano * 1.3;
        }
    }

    // ------------------------------------------------------------------
    // 1. Diario General
    // ------------------------------------------------------------------
    private void Diario(DiarioGeneral d)
    {
        const double t = 8;
        void Encabezado() => Fila(new[]
        {
            new Celda("Fecha", 14, Negrita: true, Color: Blanco), new Celda("N.º", 7, Negrita: true, Color: Blanco),
            new Celda("Cuenta", 33, Negrita: true, Color: Blanco), new Celda("Descripción", 22, Negrita: true, Color: Blanco),
            new Celda("Debe", 12, Alineacion.Derecha, true, Blanco), new Celda("Haber", 12, Alineacion.Derecha, true, Blanco)
        }, t, Negro);

        Encabezado();
        foreach (var a in d.Asientos)
        {
            var color = a.Anulado ? GrisClaro : Negro;
            var concepto = a.Concepto + (a.Referencia != null ? $" (Ref. {a.Referencia})" : "") + (a.Anulado ? " - ANULADO" : "");
            Fila(new[]
            {
                new Celda(a.Fecha.ToString("dd/MM/yyyy"), 14, Negrita: true, Color: color),
                new Celda(a.Numero.ToString(), 7, Negrita: true, Color: color),
                new Celda(concepto, 79, Negrita: true, Color: a.Anulado ? Rojo : color)
            }, t, FondoFila, alSaltarPagina: Encabezado);

            foreach (var l in a.Lineas)
            {
                var esHaber = Dinero.ACentavos(l.Haber) > 0;
                var colorLinea = a.Anulado ? GrisClaro : Texto;
                Fila(new[]
                {
                    new Celda("", 14), new Celda("", 7),
                    new Celda($"{l.Codigo} {l.Nombre}", 33, Color: colorLinea, Sangria: esHaber ? 12 : 0),
                    new Celda(l.Descripcion ?? "", 22, Color: colorLinea),
                    new Celda(esHaber ? "" : Ayudas.Monto(l.Debe), 12, Alineacion.Derecha, Color: colorLinea),
                    new Celda(esHaber ? Ayudas.Monto(l.Haber) : "", 12, Alineacion.Derecha, Color: colorLinea)
                }, t, alSaltarPagina: Encabezado);
            }
            if (a.Anulado && !string.IsNullOrEmpty(a.MotivoAnulacion))
            {
                Fila(new[] { new Celda("", 21), new Celda($"Motivo de anulación: {a.MotivoAnulacion}", 79, Color: Rojo) }, t, alSaltarPagina: Encabezado);
            }
        }
        if (d.Asientos.Count == 0)
        {
            Fila(new[] { new Celda("No hay asientos en este período.", 100, Alineacion.Centro, Color: Gris) }, t);
        }
        Fila(new[]
        {
            new Celda($"TOTALES ({d.Registrados} asientos registrados, {d.Anulados} anulados excluidos)", 76, Negrita: true, Color: DoradoClaro),
            new Celda(Dinero.Formatear(d.TotalDebe), 12, Alineacion.Derecha, true, DoradoClaro),
            new Celda(Dinero.Formatear(d.TotalHaber), 12, Alineacion.Derecha, true, DoradoClaro)
        }, t, Negro);
    }

    // ------------------------------------------------------------------
    // 2. Estado de Resultados
    // ------------------------------------------------------------------
    private void Resultados(EstadoResultados r)
    {
        const double t = 9;
        Seccion(r.Seccion("ingresos"), "Total ingresos", t);
        Seccion(r.Seccion("costos"), "Total costos", t);
        FilaResultado("UTILIDAD BRUTA", r.UtilidadBruta, t);
        Seccion(r.Seccion("gastos"), "Total gastos de operación", t);
        FilaResultado("UTILIDAD DE OPERACIÓN", r.UtilidadOperacion, t);
        if (r.Seccion("otros_ingresos").Cuentas.Count > 0 || r.Seccion("otros_gastos").Cuentas.Count > 0)
        {
            Seccion(r.Seccion("otros_ingresos"), "Total otros ingresos", t);
            Seccion(r.Seccion("otros_gastos"), "Total otros gastos", t);
            FilaResultado("Otros ingresos (gastos), neto", r.OtrosNeto, t, resaltar: false);
        }
        FilaResultado(r.UtilidadNeta >= 0 ? "UTILIDAD NETA DEL PERÍODO" : "PÉRDIDA NETA DEL PERÍODO", r.UtilidadNeta, 10, final: true);
        Parrafo("Datos utilizados: únicamente cuentas de las clases 4 (Ingresos), 5 (Costos), 6 (Gastos de operación) " +
                "y 7 (Otros ingresos y gastos). No incluye asientos anulados.", 7.5, Gris);
    }

    private void Seccion(SeccionResultados s, string etiquetaTotal, double t)
    {
        Fila(new[] { new Celda(s.Titulo.ToUpperInvariant(), 75, Negrita: true, Color: Negro), new Celda("", 25) }, t, relleno: 2.8);
        if (s.Cuentas.Count == 0)
        {
            Fila(new[] { new Celda("Sin movimientos", 75, Color: GrisClaro, Sangria: 12), new Celda("0.00", 25, Alineacion.Derecha, Color: GrisClaro) }, t, relleno: 2.8);
        }
        foreach (var c in s.Cuentas)
        {
            Fila(new[] { new Celda($"{c.Codigo} {c.Nombre}", 75, Sangria: 12), new Celda(Dinero.Formatear(c.Monto, true), 25, Alineacion.Derecha) }, t, relleno: 2.8);
        }
        Fila(new[] { new Celda(etiquetaTotal, 75, Alineacion.Derecha, true), new Celda(Dinero.Formatear(s.Total, true), 25, Alineacion.Derecha, true) }, t, FondoFila, 2.8);
    }

    private void FilaResultado(string etiqueta, long monto, double t, bool resaltar = true, bool final = false)
    {
        var color = final ? DoradoClaro : Texto;
        ColorPdf? fondo = final ? Negro : resaltar ? FondoTotal : null;
        Fila(new[] { new Celda(etiqueta, 75, Negrita: true, Color: color), new Celda(Dinero.Formatear(monto, true), 25, Alineacion.Derecha, true, color) }, t, fondo, 2.8);
        _y += 4;
    }

    // ------------------------------------------------------------------
    // 3. Balance General
    // ------------------------------------------------------------------
    private void Balance(BalanceGeneral b)
    {
        const double t = 8.8;
        foreach (var bloque in b.Bloques)
        {
            Fila(new[] { new Celda(bloque.Titulo.ToUpperInvariant(), 100, Negrita: true, Color: DoradoClaro) }, t, Negro, 2.6);
            foreach (var grupo in bloque.Grupos)
            {
                Fila(new[] { new Celda($"{grupo.Codigo} {grupo.Nombre}".Trim(), 75, Negrita: true, Color: Negro), new Celda("", 25) }, t, relleno: 2.6);
                foreach (var c in grupo.Cuentas)
                {
                    Fila(new[] { new Celda($"{c.Codigo} {c.Nombre}", 75, Sangria: 12), new Celda(Dinero.Formatear(c.Monto, true), 25, Alineacion.Derecha) }, t, relleno: 2.6);
                }
                Fila(new[]
                {
                    new Celda($"Subtotal {grupo.Nombre.ToLowerInvariant()}", 75, Alineacion.Derecha, Color: Gris),
                    new Celda(Dinero.Formatear(grupo.Total, true), 25, Alineacion.Derecha, Color: Gris)
                }, t, relleno: 2.6, lineaSuperiorEnUltima: GrisClaro);
            }
            if (bloque.Clase == 3)
            {
                Fila(new[]
                {
                    new Celda($"{(b.UtilidadEjercicio >= 0 ? "Utilidad" : "Pérdida")} del ejercicio (resultado acumulado de las clases 4 a 7)", 75, Sangria: 12),
                    new Celda(Dinero.Formatear(b.UtilidadEjercicio, true), 25, Alineacion.Derecha)
                }, t, relleno: 2.6);
            }
            var total = bloque.Clase switch { 1 => b.TotalActivo, 2 => b.TotalPasivo, _ => b.TotalPatrimonio };
            Fila(new[] { new Celda($"TOTAL {bloque.Titulo.ToUpperInvariant()}", 75, Negrita: true), new Celda(Dinero.Formatear(total, true), 25, Alineacion.Derecha, true) }, t, FondoTotal, 2.6);
            _y += 4;
        }
        Fila(new[]
        {
            new Celda("TOTAL PASIVO + PATRIMONIO", 75, Negrita: true, Color: DoradoClaro),
            new Celda(Dinero.Formatear(b.TotalPasivoPatrimonio, true), 25, Alineacion.Derecha, true, DoradoClaro)
        }, t, Negro, 2.6);

        var color = b.Cuadra ? Verde : Rojo;
        var resultado = b.Cuadra ? "CUMPLE - el balance cuadra" : $"NO CUMPLE - diferencia de {Dinero.Formatear(b.Diferencia)}";
        var texto = $"Ecuación contable: Activo ({Dinero.Formatear(b.TotalActivo)}) = Pasivo ({Dinero.Formatear(b.TotalPasivo)}) + " +
                    $"Patrimonio ({Dinero.Formatear(b.TotalPatrimonio)})   {resultado}";
        _y += 8;
        var lineas = _pdf.Ajustar(texto, true, 9, AnchoUtil - 14);
        var alto = lineas.Count * 11.5 + 10;
        Espacio(alto);
        _pdf.Rectangulo(Izquierda, _y, AnchoUtil, alto, null, color, 0.8);
        for (var i = 0; i < lineas.Count; i++)
        {
            _pdf.Texto(Izquierda + 7, _y + 14 + i * 11.5, lineas[i], true, 9, color);
        }
        _y += alto;
        Parrafo("Datos utilizados: únicamente cuentas de las clases 1 (Activo), 2 (Pasivo) y 3 (Patrimonio), con saldos " +
                "acumulados a la fecha de corte. No incluye asientos anulados.", 7.5, Gris);
    }

    // ------------------------------------------------------------------
    // Recuadro final con los datos de la firma (sin imagen)
    // ------------------------------------------------------------------
    private void BloqueFirma(VerificacionUnInforme verificacion, CertificadoFirma certificado)
    {
        var estado = verificacion.Estado;
        var cierre = verificacion.Cierre;
        var (color, titulo) = estado switch
        {
            CierreServicio.Valido => (Verde, "INFORME AUTORIZADO - FIRMA DIGITAL VERIFICADA"),
            CierreServicio.Alterado => (Rojo, "FALTA FIRMA - LOS DATOS CAMBIARON DESPUÉS DE LA FIRMA"),
            _ => (Gris, "BORRADOR - PENDIENTE DE AUTORIZACIÓN DEL GERENTE FINANCIERO")
        };
        var lineas = estado switch
        {
            CierreServicio.Valido => new[]
            {
                $"Autorizado por: {cierre!.AutorizadoPorNombre} ({CierreServicio.RolAutorizador()})",
                $"Fecha de autorización: {Ayudas.FechaHora(cierre.FechaAutorizacion)}",
                $"Certificado: {cierre.Sujeto}",
                $"Huella del certificado: {cierre.HuellaSha256}",
                "La firma RSA-SHA256 de los datos coincide con los valores actuales. Este PDF está firmado digitalmente por el gerente."
            },
            CierreServicio.Alterado => new[]
            {
                $"Autorizado originalmente por {cierre!.AutorizadoPorNombre} el {Ayudas.FechaHora(cierre.FechaAutorizacion)}.",
                $"Hash firmado: {verificacion.Detalle?.HashFirmado}",
                $"Hash actual:  {verificacion.Detalle?.HashActual}",
                "La firma digital ya no coincide con los datos. El informe debe revisarse y autorizarse de nuevo.",
                "Este archivo está firmado solo por el sistema emisor, no por el Gerente Financiero."
            },
            _ => new[]
            {
                $"Este informe todavía no ha sido revisado ni autorizado por el {CierreServicio.RolAutorizador()}.",
                "Firmado digitalmente por el sistema emisor únicamente para proteger la integridad del archivo.",
                $"Certificado del sistema: {certificado.Huella}"
            }
        };

        var anchoTexto = AnchoUtil - 22;
        var renglones = lineas.SelectMany(l => _pdf.Ajustar(l, false, 7.5, anchoTexto)).ToList();
        var alto = 14 + 13 + renglones.Count * 9.6 + 6;
        _y += 12;
        Espacio(alto);
        _pdf.RectanguloRedondeado(Izquierda, _y, AnchoUtil, alto, 6, color, 1.4);
        _pdf.ZonaFirma = (_pdf.Paginas.Count - 1, Izquierda, _y, AnchoUtil, alto);
        _pdf.Texto(Izquierda + 11, _y + 18, titulo, true, 9, color);
        for (var i = 0; i < renglones.Count; i++)
        {
            _pdf.Texto(Izquierda + 11, _y + 32 + i * 9.6, renglones[i], false, 7.5, ColorPdf.Hex("#344054"));
        }
        _y += alto;
    }

    private static string FechaLarga(DateTime fecha)
    {
        string[] meses = { "enero", "febrero", "marzo", "abril", "mayo", "junio", "julio", "agosto", "septiembre", "octubre", "noviembre", "diciembre" };
        return $"{fecha.Day} de {meses[fecha.Month - 1]} de {fecha.Year}";
    }
}
