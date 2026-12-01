using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using SistemaFinanciero.Core;
using SistemaFinanciero.Informes;
using SistemaFinanciero.ModelosVista;
using SistemaFinanciero.Servicios;

namespace SistemaFinanciero.Controllers;

/// <summary>Informes financieros en pantalla y en PDF/A firmado.</summary>
public sealed class InformesController : ControladorBase
{
    private readonly InformeServicio _informes = new();
    private readonly CierreServicio _cierres = new();

    public IActionResult Index(int? periodo)
    {
        Requerir("informes");
        var elegido = periodo is > 0 ? _informes.Periodo(periodo.Value) : _informes.PeriodoActual();
        var modelo = elegido == null
            ? new InformesVM(_informes.Periodos(), null, null, null, null, null)
            : new InformesVM(_informes.Periodos(), elegido, _informes.Diario(elegido), _informes.Resultados(elegido),
                             _informes.Balance(elegido), _cierres.Verificar(elegido));
        return Vista("Informes financieros", modelo);
    }

    /// <summary>Descarga el PDF firmado: /Informes/Pdf?tipo=BALANCE_GENERAL&amp;periodo=1</summary>
    public IActionResult Pdf(string? tipo, int periodo, bool descargar = false)
    {
        Requerir("informes");
        var clave = Validador.Texto(tipo, 30).ToUpperInvariant();
        if (InformeServicio.Informes.All(i => i.Clave != clave))
        {
            throw new NoEncontradoException("El informe solicitado no existe.");
        }
        var p = _informes.Periodo(ValidarId(periodo));
        var resultado = new GeneradorInformes(_informes, _cierres).Generar(clave, p);
        Auditoria.Registrar("informes", p.Id, Auditoria.Exportar, null, new Dictionary<string, object?>
        {
            ["informe"] = InformeServicio.NombreInforme(clave),
            ["periodo"] = p.Nombre,
            ["integridad"] = resultado.Estado,
            ["hash_datos"] = resultado.Hash,
            ["firmado_con"] = resultado.Firmante
        });
        var archivo = NombreArchivo($"{InformeServicio.NombreInforme(clave)}_{p.Nombre}.pdf");
        Response.Headers.ContentDisposition = $"{(descargar ? "attachment" : "inline")}; filename=\"{archivo}\"";
        Response.Headers.CacheControl = "private, no-store";
        return File(resultado.Pdf, "application/pdf");
    }

    private static string NombreArchivo(string texto)
    {
        var sinTildes = new string(texto.Normalize(NormalizationForm.FormD)
            .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray());
        return Regex.Replace(sinTildes.Replace(' ', '_'), @"[^A-Za-z0-9_.-]", "");
    }
}
