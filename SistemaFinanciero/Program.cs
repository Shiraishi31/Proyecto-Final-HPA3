using Microsoft.AspNetCore.Mvc;
using SistemaFinanciero.Core;

// =====================================================================
//  Sistema Financiero - punto de entrada de la aplicación
//  Arquitectura en capas:
//    Controllers (presentación) -> Servicios (negocio) -> Modelos (datos) -> Conexion (MySQL)
// =====================================================================
var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews(opciones =>
{
    opciones.Filters.Add<FiltroSesion>();                              // exige sesión iniciada
    opciones.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()); // protección CSRF en todos los POST
});
builder.Services.AddHttpContextAccessor();
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(opciones =>
{
    opciones.Cookie.Name = "SISFIN";
    opciones.Cookie.HttpOnly = true;            // JavaScript no puede leer la cookie
    opciones.Cookie.SameSite = SameSiteMode.Lax;
    opciones.Cookie.IsEssential = true;
    opciones.IdleTimeout = TimeSpan.FromHours(8);
});
builder.Services.AddAntiforgery(opciones =>
{
    opciones.Cookie.Name = "SISFIN.Formularios";
    opciones.FormFieldName = "_csrf";
});

var app = builder.Build();

Configuracion.Cargar(app.Configuration, app.Environment.ContentRootPath);
Contexto.Configurar(app.Services.GetRequiredService<IHttpContextAccessor>());

app.UseExceptionHandler("/Error");                 // control de errores (ErrorController)
app.UseStatusCodePagesWithReExecute("/Error/{0}"); // páginas 404, 403...
app.UseStaticFiles();
app.UseRouting();
app.UseSession();
app.Use(async (contexto, siguiente) =>
{
    Sesion.RotarMensajes();   // los mensajes "flash" duran una sola petición
    await siguiente();
});

app.MapControllerRoute(name: "default", pattern: "{controller=Inicio}/{action=Index}/{id?}");

app.Run();
