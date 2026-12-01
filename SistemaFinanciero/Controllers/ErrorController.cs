using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using SistemaFinanciero.Core;
using SistemaFinanciero.ModelosVista;

namespace SistemaFinanciero.Controllers;

/// <summary>
/// CONTROL DE ERRORES: muestra una página amigable cuando algo falla
/// (Program.cs envía aquí todas las excepciones y los códigos 404, 403...).
/// </summary>
[Publico]
[IgnoreAntiforgeryToken]
public sealed class ErrorController : Controller
{
    [Route("Error")]
    public IActionResult Excepcion()
    {
        var error = HttpContext.Features.Get<IExceptionHandlerFeature>()?.Error;
        if (error == null)
        {
            return Mostrar(500, "Ocurrió un error inesperado.", null, null);
        }
        var codigo = ManejadorErrores.CodigoHttp(error);
        var referencia = codigo >= 500 ? ManejadorErrores.RegistrarEnLog(error) : null;
        var detalle = Configuracion.Booleano("App:Debug") && codigo >= 500 ? error.ToString() : null;
        return Mostrar(codigo, ManejadorErrores.MensajeUsuario(error), referencia, detalle);
    }

    [Route("Error/{codigo:int}")]
    public IActionResult Codigo(int codigo)
    {
        var mensaje = codigo switch
        {
            404 => "La página solicitada no existe.",
            403 => "No tiene permiso para realizar esta acción.",
            400 => "La sesión del formulario expiró. Recargue la página e intente de nuevo.",
            _ => "No se pudo completar la solicitud."
        };
        return Mostrar(codigo, mensaje, null, null);
    }

    private IActionResult Mostrar(int codigo, string mensaje, string? referencia, string? detalle)
    {
        Response.StatusCode = codigo;
        var titulo = ManejadorErrores.Titulo(codigo);
        ViewData["Titulo"] = titulo;
        return View("~/Views/Error/Error.cshtml", new ErrorVM(codigo, titulo, mensaje, referencia, detalle));
    }
}
