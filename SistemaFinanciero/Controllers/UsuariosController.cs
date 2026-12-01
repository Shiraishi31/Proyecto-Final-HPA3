using Microsoft.AspNetCore.Mvc;
using SistemaFinanciero.Core;
using SistemaFinanciero.ModelosVista;
using SistemaFinanciero.Servicios;

namespace SistemaFinanciero.Controllers;

/// <summary>CRUD de usuarios: altas, actualizaciones y consultas (no se eliminan si tienen actividad).</summary>
public sealed class UsuariosController : ControladorBase
{
    private readonly UsuarioServicio _servicio = new();

    public IActionResult Index(string? buscar, string? estado)
    {
        Requerir("usuarios");
        var activo = estado == "activos" ? 1 : estado == "inactivos" ? 0 : (int?)null;
        return Vista("Usuarios", new UsuariosIndexVM(_servicio.Listar(buscar ?? "", activo), buscar ?? "", estado ?? ""));
    }

    public IActionResult Ver(int id)
    {
        Requerir("usuarios");
        ValidarId(id);
        var (conteo, recientes) = _servicio.Actividad(id);
        return Vista("Detalle del usuario", new UsuarioVerVM(_servicio.Obtener(id), conteo, recientes));
    }

    [HttpGet]
    public IActionResult Crear()
    {
        Requerir("usuarios", "crear");
        return Vista("Nuevo usuario", new UsuarioFormVM(null, _servicio.RolesDisponibles()), "Formulario");
    }

    [HttpPost]
    public IActionResult Guardar()
    {
        Requerir("usuarios", "crear");
        var id = 0;
        if (!Intentar(() => id = _servicio.Crear(Formulario()))) return RedirectToAction("Crear");
        return Exito("Usuario creado correctamente.", "Ver", new { id });
    }

    [HttpGet]
    public IActionResult Editar(int id)
    {
        Requerir("usuarios", "editar");
        return Vista("Editar usuario", new UsuarioFormVM(_servicio.Obtener(ValidarId(id)), _servicio.RolesDisponibles()), "Formulario");
    }

    [HttpPost]
    public IActionResult Actualizar(int id)
    {
        Requerir("usuarios", "editar");
        ValidarId(id);
        if (!Intentar(() => _servicio.Actualizar(id, Formulario()))) return RedirectToAction("Editar", new { id });
        return Exito("Usuario actualizado correctamente.", "Ver", new { id });
    }

    [HttpPost]
    public IActionResult Estado(int id)
    {
        Requerir("usuarios", "editar");
        try
        {
            var activo = _servicio.CambiarEstado(ValidarId(id));
            Sesion.Mensaje("exito", activo ? "Usuario activado." : "Usuario desactivado. Ya no podrá iniciar sesión.");
        }
        catch (ReglaNegocioException e)
        {
            Sesion.Mensaje("error", e.Message);
        }
        return RedirectToAction("Index");
    }

    [HttpPost]
    public IActionResult Eliminar(int id)
    {
        Requerir("usuarios", "eliminar");
        try
        {
            _servicio.Eliminar(ValidarId(id));
            Sesion.Mensaje("exito", "Usuario eliminado. No tenía actividad registrada.");
        }
        catch (ReglaNegocioException e)
        {
            Sesion.Mensaje("error", e.Message);
        }
        return RedirectToAction("Index");
    }
}
