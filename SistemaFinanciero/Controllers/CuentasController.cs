using Microsoft.AspNetCore.Mvc;
using SistemaFinanciero.Core;
using SistemaFinanciero.Entidades;
using SistemaFinanciero.ModelosVista;
using SistemaFinanciero.Servicios;

namespace SistemaFinanciero.Controllers;

/// <summary>CRUD del catálogo de cuentas (registra quién y cuándo).</summary>
public sealed class CuentasController : ControladorBase
{
    private readonly CuentaServicio _servicio = new();

    public IActionResult Index()
    {
        Requerir("cuentas");
        var filtros = Consulta();
        return Vista("Catálogo de cuentas",
            new CuentasIndexVM(_servicio.Listar(filtros), _servicio.Clases(), filtros["buscar"], filtros["clase"], filtros["estado"]));
    }

    [HttpGet]
    public IActionResult Crear()
    {
        Requerir("cuentas", "crear");
        return Vista("Nueva cuenta", new CuentaFormVM(null, _servicio.Clases(), _servicio.Grupos(), new List<RegistroAuditoria>()), "Formulario");
    }

    [HttpPost]
    public IActionResult Guardar()
    {
        Requerir("cuentas", "crear");
        if (!Intentar(() => _servicio.Crear(Formulario()))) return RedirectToAction("Crear");
        return Exito("Cuenta registrada en el catálogo.", "Index");
    }

    [HttpGet]
    public IActionResult Editar(int id)
    {
        Requerir("cuentas", "editar");
        ValidarId(id);
        return Vista("Editar cuenta", new CuentaFormVM(_servicio.Obtener(id), _servicio.Clases(), _servicio.Grupos(),
            new AuditoriaServicio().HistorialDe("cuentas", id)), "Formulario");
    }

    [HttpPost]
    public IActionResult Actualizar(int id)
    {
        Requerir("cuentas", "editar");
        ValidarId(id);
        if (!Intentar(() => _servicio.Actualizar(id, Formulario()))) return RedirectToAction("Editar", new { id });
        return Exito("Cuenta actualizada.", "Index");
    }

    [HttpPost]
    public IActionResult Estado(int id)
    {
        Requerir("cuentas", "editar");
        var activa = _servicio.CambiarEstado(ValidarId(id));
        return Exito(activa ? "Cuenta activada." : "Cuenta desactivada: ya no aparecerá en nuevos asientos.", "Index");
    }

    [HttpPost]
    public IActionResult Eliminar(int id)
    {
        Requerir("cuentas", "eliminar");
        try
        {
            _servicio.Eliminar(ValidarId(id));
            Sesion.Mensaje("exito", "Cuenta eliminada del catálogo.");
        }
        catch (ReglaNegocioException e)
        {
            Sesion.Mensaje("error", e.Message);
        }
        return RedirectToAction("Index");
    }
}
