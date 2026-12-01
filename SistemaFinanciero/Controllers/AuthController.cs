using Microsoft.AspNetCore.Mvc;
using System.Text.Json.Nodes;
using SistemaFinanciero.Core;
using SistemaFinanciero.Servicios;

namespace SistemaFinanciero.Controllers;

/// <summary>Login y cierre de sesión.</summary>
[Publico]
public sealed class AuthController : ControladorBase
{
    private readonly AuthServicio _servicio = new();

    [HttpGet]
    public IActionResult Login()
    {
        if (Auth.Verificado)
        {
            return RedirectToAction("Index", "Inicio");
        }
        ViewData["Titulo"] = "Iniciar sesión";
        return View();
    }

    [HttpPost]
    public IActionResult Login(string? usuario, string? contrasena)
    {
        try
        {
            _servicio.Autenticar(usuario ?? "", contrasena ?? "");
        }
        catch (Exception e) when (e is ValidacionException or ReglaNegocioException)
        {
            Sesion.Flash("_old", new JsonObject { ["usuario"] = new JsonArray(usuario ?? "") });
            Sesion.Mensaje("error", e is ValidacionException ? "Ingrese su usuario y contraseña." : e.Message);
            return RedirectToAction("Login");
        }
        Sesion.Mensaje("exito", $"Bienvenido(a), {Auth.Nombre}.");
        return RedirectToAction("Index", "Inicio");
    }

    [HttpPost]
    public IActionResult Salir()
    {
        _servicio.CerrarSesion();
        Sesion.Mensaje("exito", "Sesión cerrada correctamente.");
        return RedirectToAction("Login");
    }
}
