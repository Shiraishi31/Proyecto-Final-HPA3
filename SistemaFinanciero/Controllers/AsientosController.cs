using Microsoft.AspNetCore.Mvc;
using SistemaFinanciero.Core;
using SistemaFinanciero.ModelosVista;
using SistemaFinanciero.Servicios;

namespace SistemaFinanciero.Controllers;

/// <summary>Diario General: registrar, consultar, editar y ANULAR transacciones (no hay eliminar).</summary>
public sealed class AsientosController : ControladorBase
{
    private readonly AsientoServicio _servicio = new();

    public IActionResult Index()
    {
        Requerir("diario");
        return Vista("Diario General", _servicio.Listar(Consulta()));
    }

    public IActionResult Ver(int id)
    {
        Requerir("diario");
        ValidarId(id);
        return Vista("Detalle del asiento", new AsientoVerVM(_servicio.Obtener(id), new AuditoriaServicio().HistorialDe("asientos", id)));
    }

    [HttpGet]
    public IActionResult Crear()
    {
        Requerir("diario", "crear");
        return Vista("Nuevo asiento", new AsientoFormVM(null, _servicio.CuentasDisponibles()), "Formulario");
    }

    [HttpPost]
    public IActionResult Guardar()
    {
        Requerir("diario", "crear");
        (int Id, int Numero, string? Advertencia) r = default;
        if (!Intentar(() => r = _servicio.Crear(Formulario()))) return RedirectToAction("Crear");
        if (r.Advertencia != null) Sesion.Mensaje("aviso", r.Advertencia);
        return Exito($"Asiento N.º {r.Numero} registrado correctamente.", "Ver", new { id = r.Id });
    }

    [HttpGet]
    public IActionResult Editar(int id)
    {
        Requerir("diario", "editar");
        var asiento = _servicio.Obtener(ValidarId(id));
        if (asiento.Estado != "REGISTRADO")
        {
            return Aviso("aviso", "Los asientos anulados no se pueden editar.", "Ver", new { id });
        }
        return Vista($"Editar asiento N.º {asiento.Numero}", new AsientoFormVM(asiento, _servicio.CuentasDisponibles()), "Formulario");
    }

    [HttpPost]
    public IActionResult Actualizar(int id)
    {
        Requerir("diario", "editar");
        ValidarId(id);
        string? advertencia = null;
        if (!Intentar(() => advertencia = _servicio.Actualizar(id, Formulario()))) return RedirectToAction("Editar", new { id });
        if (advertencia != null) Sesion.Mensaje("aviso", advertencia);
        return Exito("Asiento actualizado. El cambio quedó registrado en la bitácora.", "Ver", new { id });
    }

    [HttpPost]
    public IActionResult Anular(int id, string? motivo)
    {
        Requerir("diario", "eliminar"); // en el Diario General "eliminar" significa ANULAR
        ValidarId(id);
        string? advertencia = null;
        if (!Intentar(() => advertencia = _servicio.Anular(id, motivo ?? ""))) return RedirectToAction("Ver", new { id });
        if (advertencia != null) Sesion.Mensaje("aviso", advertencia);
        return Exito("Asiento anulado. Ya no se toma en cuenta en los informes.", "Ver", new { id });
    }
}
