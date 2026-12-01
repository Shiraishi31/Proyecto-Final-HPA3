using SistemaFinanciero.Core;
using SistemaFinanciero.Entidades;
using SistemaFinanciero.Modelos;

namespace SistemaFinanciero.Servicios;

/// <summary>
/// CAPA DE NEGOCIO: roles y su alcance (qué puede ver, crear, editar o eliminar en cada módulo).
/// </summary>
public sealed class RolServicio
{
    public static readonly string[] Acciones = { "ver", "crear", "editar", "eliminar" };
    private const string RolAdmin = "Administrador";
    private readonly RolModelo _roles = new();

    private sealed record Datos(string Nombre, string Descripcion, Dictionary<int, PermisoModulo> Permisos);

    public List<Rol> Listar() => _roles.Listar();

    public List<Modulo> Modulos() => _roles.Modulos();

    public Rol Obtener(int id)
    {
        var rol = _roles.BuscarPorId(id) ?? throw new NoEncontradoException("El rol no existe.");
        rol.Permisos = _roles.Permisos(id);
        rol.TotalUsuarios = _roles.ContarUsuarios(id);
        return rol;
    }

    public int Crear(Entrada entrada)
    {
        var d = Limpiar(entrada);
        Validar(d, null);
        return Conexion.Transaccion(() =>
        {
            var id = _roles.Crear(d.Nombre, d.Descripcion, Auth.Id!.Value);
            _roles.GuardarPermisos(id, d.Permisos);
            Auditoria.Registrar("roles", id, Auditoria.Insertar, null, Instantanea(id));
            return id;
        });
    }

    public void Actualizar(int id, Entrada entrada)
    {
        var rol = Obtener(id);
        var d = Limpiar(entrada);
        if (rol.EsSistema)
        {
            d = d with { Nombre = rol.Nombre }; // el nombre de los roles del sistema no cambia
        }
        if (rol.Nombre == RolAdmin)
        {
            d = d with { Permisos = PermisosCompletos() }; // el Administrador siempre tiene control total
        }
        Validar(d, id);
        Conexion.Transaccion(() =>
        {
            var antes = Instantanea(id);
            _roles.Actualizar(id, d.Nombre, d.Descripcion, Auth.Id!.Value);
            _roles.GuardarPermisos(id, d.Permisos);
            Auditoria.Registrar("roles", id, Auditoria.ActualizarAccion, antes, Instantanea(id));
        });
    }

    public void Eliminar(int id)
    {
        var rol = Obtener(id);
        if (rol.EsSistema)
        {
            throw new ReglaNegocioException($"El rol {rol.Nombre} es un rol del sistema y no puede eliminarse.");
        }
        if (rol.TotalUsuarios > 0)
        {
            throw new ReglaNegocioException($"El rol {rol.Nombre} está asignado a {rol.TotalUsuarios} usuario(s). Quíteselo antes de eliminarlo.");
        }
        Conexion.Transaccion(() =>
        {
            var antes = Instantanea(id);
            _roles.Eliminar(id);
            Auditoria.Registrar("roles", id, Auditoria.Eliminar, antes, null);
        });
    }

    /// <summary>Lee la matriz de casillas permisos[idModulo][accion] del formulario.</summary>
    private Datos Limpiar(Entrada e)
    {
        var permisos = new Dictionary<int, PermisoModulo>();
        foreach (var modulo in _roles.Modulos())
        {
            bool Marcado(string accion) => Validador.Booleano(e[$"permisos[{modulo.Id}][{accion}]"]);
            var p = new PermisoModulo
            {
                ModuloId = modulo.Id,
                Ver = Marcado("ver"), Crear = Marcado("crear"), Editar = Marcado("editar"), Eliminar = Marcado("eliminar")
            };
            if (p.Crear || p.Editar || p.Eliminar)
            {
                p.Ver = true; // para crear, editar o eliminar hay que poder ver
            }
            permisos[modulo.Id] = p;
        }
        return new Datos(Validador.Texto(e["nombre"], 60), Validador.Texto(e["descripcion"], 255), permisos);
    }

    private void Validar(Datos d, int? id)
    {
        var v = new Validador(new Dictionary<string, object?> { ["nombre"] = d.Nombre, ["descripcion"] = d.Descripcion })
            .Regla("nombre", "requerido|min:3|max:60", "Nombre del rol")
            .Regla("descripcion", "max:255", "Descripción");
        if (d.Nombre != "" && _roles.ExisteNombre(d.Nombre, id))
        {
            v.AgregarError("nombre", "Ya existe un rol con ese nombre.");
        }
        if (!d.Permisos.Values.Any(p => p.Ver))
        {
            v.AgregarError("permisos", "Marque al menos un módulo que el rol pueda ver.");
        }
        v.ValidarOFallar();
    }

    private Dictionary<int, PermisoModulo> PermisosCompletos() => _roles.Modulos().ToDictionary(m => m.Id, m =>
        new PermisoModulo { ModuloId = m.Id, Ver = true, Crear = true, Editar = true, Eliminar = true });

    private Dictionary<string, object?> Instantanea(int id)
    {
        var rol = _roles.BuscarPorId(id);
        var claves = _roles.Modulos().ToDictionary(m => m.Id, m => m.Clave);
        var permisos = _roles.Permisos(id).ToDictionary(
            p => claves.GetValueOrDefault(p.Key, p.Key.ToString()),
            p => string.Join(",", new[] { ("ver", p.Value.Ver), ("crear", p.Value.Crear), ("editar", p.Value.Editar), ("eliminar", p.Value.Eliminar) }
                .Where(a => a.Item2).Select(a => a.Item1)));
        return new Dictionary<string, object?> { ["nombre"] = rol?.Nombre, ["descripcion"] = rol?.Descripcion, ["permisos"] = permisos };
    }
}
