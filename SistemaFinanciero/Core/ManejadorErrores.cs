using System.Security.Cryptography;
using System.Text;

namespace SistemaFinanciero.Core;

/// <summary>
/// CONTROL DE ERRORES: decide qué código HTTP y qué mensaje ver el usuario, y guarda
/// los errores técnicos en storage/logs con un código de referencia.
/// Se usa desde ErrorController (app.UseExceptionHandler en Program.cs).
/// </summary>
public static class ManejadorErrores
{
    public static int CodigoHttp(Exception e) => e switch
    {
        ValidacionException => 422,
        AccesoDenegadoException => 403,
        NoEncontradoException => 404,
        ReglaNegocioException => 409,
        ServicioNoDisponibleException => 503,
        _ => 500
    };

    public static string Titulo(int codigo) => codigo switch
    {
        400 => "Solicitud no válida",
        403 => "Acceso denegado",
        404 => "No encontrado",
        409 or 422 => "Operación no permitida",
        503 => "Servicio no disponible",
        _ => "Error del sistema"
    };

    /// <summary>Mensaje que ve el usuario: los errores "esperados" muestran su texto; los técnicos, uno genérico.</summary>
    public static string MensajeUsuario(Exception e) => e switch
    {
        AccesoDenegadoException or NoEncontradoException or ReglaNegocioException
            or ValidacionException or ServicioNoDisponibleException => e.Message,
        _ => "Ocurrió un error inesperado. Si el problema continúa, comunique el código de referencia al administrador."
    };

    /// <summary>Escribe el error en storage/logs/app-AAAA-MM-DD.log y devuelve el código de referencia.</summary>
    public static string RegistrarEnLog(Exception e, string contexto = "")
    {
        var referencia = Convert.ToHexString(RandomNumberGenerator.GetBytes(4));
        try
        {
            var carpeta = Configuracion.Ruta("storage", "logs");
            Directory.CreateDirectory(carpeta);
            var peticion = Contexto.Actual?.Request;
            var linea = new StringBuilder()
                .Append($"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] [REF {referencia}] {e.GetType().FullName}: {e.Message}")
                .Append($" | usuario={Auth.Usuario()?.Usuario ?? "anónimo"} ruta={peticion?.Path}{peticion?.QueryString} metodo={peticion?.Method} ip={Contexto.Ip} {contexto}")
                .AppendLine().AppendLine(e.ToString()).AppendLine();
            lock (typeof(ManejadorErrores))
            {
                File.AppendAllText(Path.Combine(carpeta, $"app-{DateTime.Now:yyyy-MM-dd}.log"), linea.ToString());
            }
        }
        catch
        {
            // Si no se puede escribir el log, no se detiene la aplicación.
        }
        return referencia;
    }
}
