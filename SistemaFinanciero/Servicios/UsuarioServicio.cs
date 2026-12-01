using SistemaFinanciero.Core;
using SistemaFinanciero.Entidades;
using SistemaFinanciero.Interfaces;
using SistemaFinanciero.Modelos;
using SistemaFinanciero.Seguridad;

namespace SistemaFinanciero.Servicios;

/// <summary>
/// CAPA DE NEGOCIO: CRUD de usuarios administrativos.
/// Regla clave: un usuario con actividad registrada NO se elimina (se desactiva).
/// </summary>
public sealed class UsuarioServicio
{
    private const string RolAdmin = "Administrador";
    private readonly UsuarioModelo _usuarios = new();
    private readonly RolModelo _roles = new();
    private readonly IServicioCriptografico _hashContrasenas = new ServicioHashContrasena();

    private sealed record Datos(string Nombre, string Apellido, string Usuario, string Email,
                                string Contrasena, string Confirmar, bool Activo, List<int> Roles);

    public List<Usuario> Listar(string buscar = "", int? activo = null) => _usuarios.Listar(Validador.Texto(buscar, 60), activo);

    public Usuario Obtener(int id)
    {
        var usuario = _usuarios.BuscarPorId(id) ?? throw new NoEncontradoException("El usuario no existe.");
        usuario.RolesAsignados = _usuarios.RolesDe(id);
        usuario.PasswordHash = "";
        return usuario;
    }

    public List<Rol> RolesDisponibles() => _roles.ListarSimple();

    public int Crear(Entrada entrada)
    {
        var d = Limpiar(entrada);
        Validar(d, null);
        return Conexion.Transaccion(() =>
        {
            var id = _usuarios.Crear(d.Nombre, d.Apellido, d.Usuario, d.Email, _hashContrasenas.Transformar(d.Contrasena), d.Activo, Auth.Id);
            _usuarios.AsignarRoles(id, d.Roles, Auth.Id!.Value);
            Auditoria.Registrar("usuarios", id, Auditoria.Insertar, null, Instantanea(id));
            return id;
        });
    }

    public void Actualizar(int id, Entrada entrada)
    {
        var anterior = Obtener(id);
        var d = Limpiar(entrada);
        Validar(d, id);

        var quitaAdmin = anterior.RolesAsignados.Any(r => r.Nombre == RolAdmin) && !IncluyeRolAdmin(d.Roles);
        if (id == Auth.Id && (quitaAdmin || !d.Activo))
        {
            throw new ReglaNegocioException("No puede quitarse a sí mismo el rol Administrador ni desactivar su propio usuario.");
        }
        if ((quitaAdmin || !d.Activo) && EsUltimoAdmin(anterior))
        {
            throw new ReglaNegocioException("Debe existir al menos un Administrador activo en el sistema.");
        }

        Conexion.Transaccion(() =>
        {
            var antes = Instantanea(id);
            var cambios = new Dictionary<string, object?>
            {
                ["nombre"] = d.Nombre, ["apellido"] = d.Apellido, ["usuario"] = d.Usuario,
                ["email"] = d.Email, ["activo"] = d.Activo, ["updated_by"] = Auth.Id
            };
            if (d.Contrasena != "")
            {
                cambios["password_hash"] = _hashContrasenas.Transformar(d.Contrasena);
            }
            _usuarios.Actualizar(id, cambios);
            _usuarios.AsignarRoles(id, d.Roles, Auth.Id!.Value);
            var despues = Instantanea(id);
            if (d.Contrasena != "")
            {
                despues["contrasena_cambiada"] = true;
            }
            Auditoria.Registrar("usuarios", id, Auditoria.ActualizarAccion, antes, despues);
        });
    }

    /// <summary>Activa o desactiva (borrado lógico). Devuelve el nuevo estado.</summary>
    public bool CambiarEstado(int id)
    {
        var usuario = Obtener(id);
        var nuevo = !usuario.Activo;
        if (id == Auth.Id)
        {
            throw new ReglaNegocioException("No puede desactivar su propio usuario.");
        }
        if (!nuevo && EsUltimoAdmin(usuario))
        {
            throw new ReglaNegocioException("No puede desactivar al último Administrador activo.");
        }
        Conexion.Transaccion(() =>
        {
            _usuarios.Actualizar(id, new Dictionary<string, object?> { ["activo"] = nuevo, ["updated_by"] = Auth.Id });
            Auditoria.Registrar("usuarios", id, Auditoria.ActualizarAccion,
                new Dictionary<string, object?> { ["activo"] = usuario.Activo ? 1 : 0 },
                new Dictionary<string, object?> { ["activo"] = nuevo ? 1 : 0 });
        });
        return nuevo;
    }

    /// <summary>Elimina SOLO si el usuario no tiene ninguna actividad registrada.</summary>
    public void Eliminar(int id)
    {
        var usuario = Obtener(id);
        if (id == Auth.Id)
        {
            throw new ReglaNegocioException("No puede eliminar su propio usuario.");
        }
        var total = _usuarios.ContarActividad(id).Values.Sum();
        if (total > 0)
        {
            throw new ReglaNegocioException(
                $"El usuario {usuario.Login} tiene {total} registro(s) de actividad, por lo que no puede eliminarse " +
                "(se perdería la trazabilidad). Puede desactivarlo en su lugar.");
        }
        Conexion.Transaccion(() =>
        {
            var antes = Instantanea(id);
            _usuarios.Eliminar(id);
            Auditoria.Registrar("usuarios", id, Auditoria.Eliminar, antes, null);
        });
    }

    public (Dictionary<string, long> Conteo, List<RegistroAuditoria> Recientes) Actividad(int id) =>
        (_usuarios.ContarActividad(id), _usuarios.ActividadReciente(id, 12));

    private static Datos Limpiar(Entrada e) => new(
        Validador.Texto(e["nombre"], 80),
        Validador.Texto(e["apellido"], 80),
        Validador.Texto(e["usuario"], 30).ToLowerInvariant(),
        Validador.Email(e["email"]),
        e["contrasena"],
        e["confirmar"],
        Validador.Booleano(e.Tiene("activo") ? e["activo"] : "0"),
        Validador.ListaIds(e.Lista("roles")));

    private void Validar(Datos d, int? id)
    {
        var reglaContrasena = id == null || d.Contrasena != "" ? "requerido|contrasena_segura|max:72" : "max:72";
        var v = new Validador(new Dictionary<string, object?>
            {
                ["nombre"] = d.Nombre, ["apellido"] = d.Apellido, ["usuario"] = d.Usuario, ["email"] = d.Email,
                ["contrasena"] = d.Contrasena, ["confirmar"] = d.Confirmar
            })
            .Regla("nombre", "requerido|nombre|min:2|max:80", "Nombre")
            .Regla("apellido", "requerido|nombre|min:2|max:80", "Apellido")
            .Regla("usuario", "requerido|usuario|min:4|max:30", "Usuario")
            .Regla("email", "requerido|email|max:120", "Correo")
            .Regla("contrasena", reglaContrasena, "Contraseña");

        if (d.Contrasena != "")
        {
            v.Regla("confirmar", "requerido|igual:contrasena", "Confirmación de contraseña");
        }
        if (d.Usuario != "" && _usuarios.Existe("usuario", d.Usuario, id))
        {
            v.AgregarError("usuario", "Ese nombre de usuario ya está registrado.");
        }
        if (d.Email != "" && _usuarios.Existe("email", d.Email, id))
        {
            v.AgregarError("email", "Ese correo ya está registrado.");
        }
        if (d.Roles.Count == 0)
        {
            v.AgregarError("roles", "Asigne al menos un rol al usuario.");
        }
        else if (!_roles.ExistenIds(d.Roles))
        {
            v.AgregarError("roles", "Uno de los roles seleccionados no existe.");
        }
        v.ValidarOFallar();
    }

    private bool IncluyeRolAdmin(List<int> rolIds) => rolIds.Any(id => _roles.BuscarPorId(id)?.Nombre == RolAdmin);

    private bool EsUltimoAdmin(Usuario usuario) =>
        usuario.RolesAsignados.Any(r => r.Nombre == RolAdmin) && usuario.Activo && _usuarios.ContarConRol(RolAdmin) <= 1;

    private Dictionary<string, object?> Instantanea(int id)
    {
        var u = _usuarios.BuscarPorId(id);
        return new Dictionary<string, object?>
        {
            ["nombre"] = u?.Nombre,
            ["apellido"] = u?.Apellido,
            ["usuario"] = u?.Login,
            ["email"] = u?.Email,
            ["activo"] = u == null ? null : (u.Activo ? 1 : 0),
            ["roles"] = _usuarios.RolesDe(id).Select(r => r.Nombre).ToList()
        };
    }
}
