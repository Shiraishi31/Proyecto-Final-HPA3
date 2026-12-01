using Microsoft.AspNetCore.Mvc;
using SistemaFinanciero.Servicios;

namespace SistemaFinanciero.Controllers;

/// <summary>Página de inicio (panel con el resumen del período).</summary>
public sealed class InicioController : ControladorBase
{
    public IActionResult Index()
    {
        // La página de inicio tiene su propia portada: no usa la franja de título
        // y muestra los mensajes (alertas) debajo de la portada.
        ViewData["MostrarTitulo"] = false;
        ViewData["AlertasEnContenido"] = true;
        return Vista("Inicio", new PanelServicio().Datos());
    }
}
