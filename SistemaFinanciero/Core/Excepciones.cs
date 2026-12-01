namespace SistemaFinanciero.Core;

/// <summary>El usuario no tiene permiso (HTTP 403).</summary>
public class AccesoDenegadoException : Exception
{
    public AccesoDenegadoException(string mensaje = "No tiene permiso para realizar esta acción.") : base(mensaje) { }
}

/// <summary>El registro o la página no existe (HTTP 404).</summary>
public class NoEncontradoException : Exception
{
    public NoEncontradoException(string mensaje = "El registro solicitado no existe.") : base(mensaje) { }
}

/// <summary>Se intentó algo que las reglas del negocio no permiten (HTTP 409).</summary>
public class ReglaNegocioException : Exception
{
    public ReglaNegocioException(string mensaje) : base(mensaje) { }
}

/// <summary>Los datos del formulario no son válidos (HTTP 422). Trae un mensaje por campo.</summary>
public class ValidacionException : Exception
{
    public ValidacionException(Dictionary<string, string> errores, string mensaje = "Revise los datos marcados en el formulario.")
        : base(mensaje)
    {
        Errores = errores;
    }

    public Dictionary<string, string> Errores { get; }
}

/// <summary>Un servicio externo (MySQL) no responde (HTTP 503).</summary>
public class ServicioNoDisponibleException : Exception
{
    public ServicioNoDisponibleException(string mensaje, Exception? causa = null) : base(mensaje, causa) { }
}
