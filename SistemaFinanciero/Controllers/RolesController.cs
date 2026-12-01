using Microsoft.AspNetCore.Mvc;
using SistemaFinanciero.Core;
using SistemaFinanciero.ModelosVista;
using SistemaFinanciero.Servicios;

namespace SistemaFinanciero.Controllers;

/// <summary>Roles y permisos (alcance por módulo).</summary>
public sealed class RolesController : ControladorBase
{
    private readonly RolServicio _servicio = new();

    public IActionResult Index()
    {
        Requerir("roles");
        return Vista("Roles y permisos", _servicio.Listar());
    }

    [HttpGet]
    public IActionResult Crear()
    {
        Requerir("roles", "crear");
        return Vista("Nuevo rol", new RolFormVM(null, _servicio.Modulos()), "Formulario");
    }

    [HttpPost]
    public IActionResult Guardar()
    {
        Requerir("roles", "crear");
        if (!Intentar(() => _servicio.Crear(Formulario()))) return RedirectToAction("Crear");
        return Exito("Rol creado correctamente.", "Index");
    }

    [HttpGet]
    public IActionResult Editar(int id)
    {
        Requerir("roles", "editar");
        return Vista("Editar rol", new RolFormVM(_servicio.Obtener(ValidarId(id)), _servicio.Modulos()), "Formulario");
    }

    [HttpPost]
    public IActionResult Actualizar(int id)
    {
        Requerir("roles", "editar");
        ValidarId(id);
        if (!Intentar(() => _servicio.Actualizar(id, Formulario()))) return RedirectToAction("Editar", new { id });
        return Exito("Rol actualizado. Los cambios se aplican de inmediato a sus usuarios.", "Index");
    }

    [HttpPost]
    public IActionResult Eliminar(int id)
    {
        Requerir("roles", "eliminar");
        try
        {
            _servicio.Eliminar(ValidarId(id));
            Sesion.Mensaje("exito", "Rol eliminado.");
        }
        catch (ReglaNegocioException e)
        {
            Sesion.Mensaje("error", e.Message);
        }
        return RedirectToAction("Index");
    }
}
