using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc;
using SistemaFinanciero.Core;

namespace SistemaFinanciero.Controllers;

/// <summary>
/// CAPA DE PRESENTACIÓN: base de todos los controladores. Recibe la petición,
/// revisa los permisos, llama al servicio y escoge la vista.
/// </summary>
public abstract class ControladorBase : Controller
{
    /// <summary>Detiene la acción con "Acceso denegado" si el usuario no tiene el permiso.</summary>
    protected static void Requerir(string modulo, string accion = "ver") => Auth.Requerir(modulo, accion);

    protected Entrada Formulario() => Request.HasFormContentType ? Entrada.Desde(Request.Form) : Entrada.Vacia();

    protected Entrada Consulta() => Entrada.Desde(Request.Query);

    protected static int ValidarId(int id) => id > 0 ? id : throw new NoEncontradoException();

    protected ViewResult Vista(string titulo, object? modelo = null, string? vista = null)
    {
        ViewData["Titulo"] = titulo;
        return View(vista, modelo);
    }

    /// <summary>
    /// Ejecuta una acción de formulario. Si hay errores de validación o de reglas del negocio,
    /// guarda los mensajes y lo que escribió el usuario, y devuelve false para volver al formulario.
    /// </summary>
    protected bool Intentar(Action accion)
    {
        try
        {
            accion();
            return true;
        }
        catch (ValidacionException e)
        {
            var errores = new JsonObject();
            foreach (var (campo, mensaje) in e.Errores) errores[campo] = mensaje;
            Sesion.Flash("_errores", errores);
            GuardarEntrada();
            Sesion.Mensaje("error", e.Message);
        }
        catch (ReglaNegocioException e)
        {
            GuardarEntrada();
            Sesion.Mensaje("error", e.Message);
        }
        return false;
    }

    private void GuardarEntrada()
    {
        var anterior = new JsonObject();
        foreach (var (campo, valores) in Formulario().SinSecretos())
        {
            anterior[campo] = new JsonArray(valores.Select(v => (JsonNode?)JsonValue.Create(v)).ToArray());
        }
        Sesion.Flash("_old", anterior);
    }

    protected IActionResult Exito(string mensaje, string accion, object? valores = null)
    {
        Sesion.Mensaje("exito", mensaje);
        return RedirectToAction(accion, valores);
    }

    protected IActionResult Aviso(string tipo, string mensaje, string accion, object? valores = null)
    {
        Sesion.Mensaje(tipo, mensaje);
        return RedirectToAction(accion, valores);
    }
}
