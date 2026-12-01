using SistemaFinanciero.Core;
using SistemaFinanciero.Interfaces;
using SistemaFinanciero.Modelos;
using SistemaFinanciero.Seguridad;

namespace SistemaFinanciero.Servicios;

/// <summary>CAPA DE NEGOCIO: inicio y cierre de sesión (login).</summary>
public sealed class AuthServicio
{
    private readonly UsuarioModelo _usuarios;
    private readonly IServicioCriptografico _hashContrasenas;

    public AuthServicio(UsuarioModelo? usuarios = null, IServicioCriptografico? hashContrasenas = null)
    {
        _usuarios = usuarios ?? new UsuarioModelo();
        _hashContrasenas = hashContrasenas ?? new ServicioHashContrasena();
    }

    public void Autenticar(string loginEntrada, string contrasenaEntrada)
    {
        var login = Validador.Texto(loginEntrada, 120);
        var contrasena = contrasenaEntrada ?? "";
        new Validador(new Dictionary<string, object?> { ["usuario"] = login, ["contrasena"] = contrasena })
            .Regla("usuario", "requerido|max:120", "Usuario")
            .Regla("contrasena", "requerido|max:200", "Contraseña")
            .ValidarOFallar();

        const string mensajeGenerico = "Usuario o contraseña incorrectos.";
        var usuario = _usuarios.BuscarParaLogin(login);
        if (usuario == null)
        {
            Auditoria.Registrar("usuarios", null, Auditoria.LoginFallido, null,
                new Dictionary<string, object?> { ["usuario_intentado"] = login, ["motivo"] = "Usuario inexistente" });
            throw new ReglaNegocioException(mensajeGenerico);
        }

        var id = usuario.Id;
        if (usuario.BloqueadoHasta != null && usuario.BloqueadoHasta > DateTime.Now)
        {
            Auditoria.Registrar("usuarios", id, Auditoria.LoginFallido, null, new Dictionary<string, object?> { ["motivo"] = "Cuenta bloqueada" });
            throw new ReglaNegocioException(
                "La cuenta está bloqueada temporalmente por varios intentos fallidos. Intente de nuevo después de las "
                + Ayudas.Hora(usuario.BloqueadoHasta.Value) + ".");
        }

        if (!_hashContrasenas.Verificar(contrasena, usuario.PasswordHash))
        {
            var max = Configuracion.Entero("Seguridad:MaxIntentos", 5);
            _usuarios.RegistrarIntentoFallido(id, max, Configuracion.Entero("Seguridad:MinutosBloqueo", 15));
            Auditoria.Registrar("usuarios", id, Auditoria.LoginFallido, null, new Dictionary<string, object?> { ["motivo"] = "Contraseña incorrecta" });
            var restantes = max - (usuario.IntentosFallidos + 1);
            throw new ReglaNegocioException(mensajeGenerico +
                (restantes > 0 ? $" Le quedan {restantes} intento(s)." : " La cuenta fue bloqueada temporalmente."));
        }

        if (!usuario.Activo)
        {
            Auditoria.Registrar("usuarios", id, Auditoria.LoginFallido, null, new Dictionary<string, object?> { ["motivo"] = "Usuario desactivado" });
            throw new ReglaNegocioException("Su usuario está desactivado. Comuníquese con el administrador.");
        }

        if (_hashContrasenas is ServicioHashContrasena bcrypt && bcrypt.NecesitaRehash(usuario.PasswordHash))
        {
            _usuarios.Actualizar(id, new Dictionary<string, object?> { ["password_hash"] = bcrypt.Transformar(contrasena) });
        }

        _usuarios.RegistrarAccesoExitoso(id);
        var roles = _usuarios.RolesDe(id).Select(r => r.Nombre).ToList();
        Auth.Iniciar(id, usuario.Login, usuario.NombreCompleto, usuario.Email, roles, _usuarios.PermisosDe(id));
        Auditoria.Registrar("usuarios", id, Auditoria.Login, null, new Dictionary<string, object?> { ["roles"] = roles }, id);
    }

    /// <summary>Recarga roles y permisos en cada petición; si el usuario fue desactivado devuelve false.</summary>
    public bool RefrescarSesion()
    {
        var id = Auth.Id;
        var usuario = id != null ? _usuarios.BuscarPorId(id.Value) : null;
        if (usuario == null || !usuario.Activo)
        {
            return false;
        }
        Auth.Actualizar(_usuarios.RolesDe(usuario.Id).Select(r => r.Nombre).ToList(), _usuarios.PermisosDe(usuario.Id));
        return true;
    }

    public void CerrarSesion(string motivo = "Cierre de sesión")
    {
        if (Auth.Verificado)
        {
            Auditoria.Registrar("usuarios", Auth.Id, Auditoria.Logout, null, new Dictionary<string, object?> { ["motivo"] = motivo });
        }
        Auth.Cerrar();
    }

    public bool ConfirmarContrasena(int usuarioId, string contrasena)
    {
        var usuario = _usuarios.BuscarPorId(usuarioId);
        return usuario != null && _hashContrasenas.Verificar(contrasena, usuario.PasswordHash);
    }
}
