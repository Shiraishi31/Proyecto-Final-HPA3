using System.Text.Json;

namespace SistemaFinanciero.Core;

/// <summary>Datos del usuario conectado que se guardan en la sesión.</summary>
public sealed class UsuarioSesion
{
    public int Id { get; set; }
    public string Usuario { get; set; } = "";
    public string Nombre { get; set; } = "";
    public string Email { get; set; } = "";
    public List<string> Roles { get; set; } = new();
    /// <summary>permisos[modulo][accion] = true. Ej.: permisos["diario"]["crear"].</summary>
    public Dictionary<string, Dictionary<string, bool>> Permisos { get; set; } = new();
    public long Actividad { get; set; }
}

/// <summary>
/// Autenticación y permisos (roles con alcance por módulo).
/// </summary>
public static class Auth
{
    private const string Clave = "auth";

    public static void Iniciar(int id, string usuario, string nombre, string email,
                               List<string> roles, Dictionary<string, Dictionary<string, bool>> permisos)
    {
        Sesion.Destruir(); // empieza una sesión limpia (evita la fijación de sesión)
        Guardar(new UsuarioSesion
        {
            Id = id, Usuario = usuario, Nombre = nombre, Email = email,
            Roles = roles, Permisos = permisos, Actividad = DateTimeOffset.UtcNow.ToUnixTimeSeconds()
        });
    }

    public static void Actualizar(List<string> roles, Dictionary<string, Dictionary<string, bool>> permisos)
    {
        var u = Usuario();
        if (u == null) return;
        u.Roles = roles;
        u.Permisos = permisos;
        u.Actividad = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        Guardar(u);
    }

    private static void Guardar(UsuarioSesion u)
    {
        Sesion.Guardar(Clave, JsonSerializer.Serialize(u));
        Contexto.Actual?.Items.Remove(Clave);
    }

    public static UsuarioSesion? Usuario()
    {
        var contexto = Contexto.Actual;
        if (contexto?.Items[Clave] is UsuarioSesion cache) return cache;
        var texto = Sesion.Texto(Clave);
        var usuario = string.IsNullOrEmpty(texto) ? null : JsonSerializer.Deserialize<UsuarioSesion>(texto);
        if (contexto != null && usuario != null) contexto.Items[Clave] = usuario;
        return usuario;
    }

    public static bool Verificado => Usuario() != null;

    public static int? Id => Usuario()?.Id;

    public static string Nombre => Usuario()?.Nombre ?? "";

    public static List<string> Roles => Usuario()?.Roles ?? new List<string>();

    public static bool TieneRol(string rol) => Roles.Contains(rol);

    /// <summary>¿El usuario puede hacer esta acción (ver, crear, editar, eliminar) en este módulo?</summary>
    public static bool Puede(string modulo, string accion = "ver") =>
        Usuario()?.Permisos.TryGetValue(modulo, out var acciones) == true
        && acciones.TryGetValue(accion, out var permitido) && permitido;

    /// <summary>Si no tiene el permiso, detiene la acción con "Acceso denegado".</summary>
    public static void Requerir(string modulo, string accion = "ver")
    {
        if (!Puede(modulo, accion))
        {
            throw new AccesoDenegadoException();
        }
    }

    public static bool SesionExpirada()
    {
        var minutos = Configuracion.Entero("Seguridad:MinutosSesion", 30);
        var ultima = Usuario()?.Actividad ?? DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        return DateTimeOffset.UtcNow.ToUnixTimeSeconds() - ultima > minutos * 60;
    }

    public static void Cerrar() => Sesion.Destruir();
}
