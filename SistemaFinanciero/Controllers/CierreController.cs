using Microsoft.AspNetCore.Mvc;
using SistemaFinanciero.ModelosVista;
using SistemaFinanciero.Servicios;

namespace SistemaFinanciero.Controllers;

/// <summary>Cierre del período y firma digital del Gerente Financiero.</summary>
public sealed class CierreController : ControladorBase
{
    private readonly CierreServicio _servicio = new();

    public IActionResult Index()
    {
        Requerir("cierre");
        return Vista("Cierre y firma de informes",
            new CierreIndexVM(_servicio.ListarPeriodos(), _servicio.PuedeAutorizar(), CierreServicio.RolAutorizador()));
    }

    [HttpPost]
    public IActionResult GuardarPeriodo()
    {
        Requerir("cierre", "crear");
        if (!Intentar(() => _servicio.CrearPeriodo(Formulario()))) return RedirectToAction("Index");
        return Exito("Período creado.", "Index");
    }

    public IActionResult Detalle(int id)
    {
        Requerir("cierre");
        var periodo = _servicio.Periodo(ValidarId(id));
        return Vista($"Período {periodo.Nombre}", new CierreDetalleVM(periodo, _servicio.Verificar(periodo, true),
            _servicio.Historial(periodo.Id), _servicio.Resumen(periodo), _servicio.PuedeAutorizar()));
    }

    [HttpGet]
    public IActionResult Autorizar(int id)
    {
        Requerir("cierre", "crear");
        var periodo = _servicio.Periodo(ValidarId(id));
        return Vista($"Autorizar cierre: {periodo.Nombre}", new CierreAutorizarVM(periodo, _servicio.Resumen(periodo),
            _servicio.Verificar(periodo), _servicio.PuedeAutorizar(), CierreServicio.RolAutorizador(), CierreServicio.Declaracion));
    }

    [HttpPost]
    public IActionResult Confirmar(int id, string? contrasena, string? declaracion)
    {
        Requerir("cierre", "crear");
        ValidarId(id);
        if (!Intentar(() => _servicio.Autorizar(id, contrasena ?? "", declaracion ?? ""))) return RedirectToAction("Autorizar", new { id });
        return Exito("Cierre autorizado. Los tres informes quedaron firmados digitalmente.", "Detalle", new { id });
    }
}
