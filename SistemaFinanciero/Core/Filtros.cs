using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using SistemaFinanciero.Servicios;

namespace SistemaFinanciero.Core;

/// <summary>Marca un controlador o acción como pública (no exige iniciar sesión).</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class PublicoAttribute : Attribute { }

/// <summary>
/// Se ejecuta antes de cada acción: exige sesión iniciada, cierra la sesión por inactividad
/// y saca al usuario si fue desactivado.
/// </summary>
public sealed class FiltroSesion : IActionFilter
{
    public void OnActionExecuting(ActionExecutingContext contexto)
    {
        if (contexto.ActionDescriptor.EndpointMetadata.OfType<PublicoAttribute>().Any())
        {
            return;
        }
        if (!Auth.Verificado)
        {
            Sesion.Mensaje("aviso", "Inicie sesión para continuar.");
            contexto.Result = new RedirectToActionResult("Login", "Auth", null);
            return;
        }
        var servicio = new AuthServicio();
        if (Auth.SesionExpirada())
        {
            servicio.CerrarSesion("Sesión expirada por inactividad");
            Sesion.Mensaje("aviso", "Su sesión expiró por inactividad. Inicie sesión nuevamente.");
            contexto.Result = new RedirectToActionResult("Login", "Auth", null);
            return;
        }
        if (!servicio.RefrescarSesion())
        {
            Auth.Cerrar();
            Sesion.Mensaje("error", "Su usuario fue desactivado. Comuníquese con el administrador.");
            contexto.Result = new RedirectToActionResult("Login", "Auth", null);
        }
    }

    public void OnActionExecuted(ActionExecutedContext contexto) { }
}
