using System.Text.RegularExpressions;
using SistemaFinanciero.Core;
using SistemaFinanciero.Entidades;
using SistemaFinanciero.Modelos;

namespace SistemaFinanciero.Servicios;

/// <summary>
/// CAPA DE NEGOCIO: catálogo de cuentas.
/// Cada cuenta guarda qué usuario la registró y cuándo (created_by / created_at),
/// y cada cambio queda en la bitácora de auditoría.
/// </summary>
public sealed class CuentaServicio
{
    private readonly CuentaModelo _cuentas = new();

    public List<Cuenta> Listar(Entrada filtros)
    {
        var clase = Validador.Entero(filtros["clase"]);
        var estado = filtros["estado"];
        return _cuentas.Listar(
            Validador.Texto(filtros["buscar"], 60),
            clase is >= 1 and <= 7 ? clase : null,
            estado == "activas" ? 1 : estado == "inactivas" ? 0 : null);
    }

    public Cuenta Obtener(int id)
    {
        var cuenta = _cuentas.BuscarPorId(id) ?? throw new NoEncontradoException("La cuenta no existe.");
        cuenta.Movimientos = _cuentas.ContarMovimientos(id);
        cuenta.Hijas = _cuentas.ContarHijas(id);
        return cuenta;
    }

    public List<ClaseCuenta> Clases() => _cuentas.Clases();

    public List<Cuenta> Grupos() => _cuentas.Grupos();

    public int Crear(Entrada entrada)
    {
        var d = Limpiar(entrada);
        Validar(d, null);
        return Conexion.Transaccion(() =>
        {
            d.CreatedBy = Auth.Id!.Value;
            var id = _cuentas.Crear(d);
            Auditoria.Registrar("cuentas", id, Auditoria.Insertar, null, _cuentas.Instantanea(id));
            return id;
        });
    }

    public void Actualizar(int id, Entrada entrada)
    {
        var actual = Obtener(id);
        var d = Limpiar(entrada);
        Validar(d, id);
        if (actual.Movimientos > 0)
        {
            if (d.Codigo != actual.Codigo)
            {
                throw new ReglaNegocioException("La cuenta ya tiene movimientos en el Diario General; no se puede cambiar su código.");
            }
            if (!d.AceptaMovimientos)
            {
                throw new ReglaNegocioException("La cuenta ya tiene movimientos; no puede convertirse en cuenta de grupo.");
            }
        }
        if (actual.Hijas > 0 && d.AceptaMovimientos)
        {
            throw new ReglaNegocioException("La cuenta tiene subcuentas; debe seguir siendo una cuenta de grupo.");
        }
        Conexion.Transaccion(() =>
        {
            var antes = _cuentas.Instantanea(id);
            d.UpdatedBy = Auth.Id;
            _cuentas.Actualizar(id, d);
            Auditoria.Registrar("cuentas", id, Auditoria.ActualizarAccion, antes, _cuentas.Instantanea(id));
        });
    }

    public bool CambiarEstado(int id)
    {
        var cuenta = Obtener(id);
        var nuevo = !cuenta.Activo;
        Conexion.Transaccion(() =>
        {
            _cuentas.CambiarEstado(id, nuevo, Auth.Id!.Value);
            Auditoria.Registrar("cuentas", id, Auditoria.ActualizarAccion,
                new Dictionary<string, object?> { ["activo"] = cuenta.Activo ? 1 : 0 },
                new Dictionary<string, object?> { ["activo"] = nuevo ? 1 : 0 });
        });
        return nuevo;
    }

    public void Eliminar(int id)
    {
        var cuenta = Obtener(id);
        if (cuenta.Movimientos > 0)
        {
            throw new ReglaNegocioException(
                $"La cuenta {cuenta.Codigo} tiene {cuenta.Movimientos} movimiento(s) en el Diario General y no puede eliminarse. Puede desactivarla.");
        }
        if (cuenta.Hijas > 0)
        {
            throw new ReglaNegocioException($"La cuenta {cuenta.Codigo} tiene subcuentas; elimínelas o muévalas primero.");
        }
        Conexion.Transaccion(() =>
        {
            var antes = _cuentas.Instantanea(id);
            _cuentas.Eliminar(id);
            Auditoria.Registrar("cuentas", id, Auditoria.Eliminar, antes, null);
        });
    }

    private static Cuenta Limpiar(Entrada e)
    {
        var codigo = Regex.Replace(Validador.Texto(e["codigo"], 20), @"\D", "");
        var padre = Validador.Entero(e["padre_id"]);
        var descripcion = Validador.Texto(e["descripcion"], 255);
        return new Cuenta
        {
            Codigo = codigo,
            Nombre = Validador.Texto(e["nombre"], 120),
            ClaseId = codigo != "" ? codigo[0] - '0' : 0,
            Naturaleza = Validador.Texto(e["naturaleza"], 10).ToUpperInvariant(),
            PadreId = padre is > 0 ? padre : null,
            AceptaMovimientos = Validador.Booleano(e["acepta_movimientos"]),
            Descripcion = descripcion == "" ? null : descripcion,
            Activo = Validador.Booleano(e["activo"])
        };
    }

    private void Validar(Cuenta d, int? id)
    {
        var v = new Validador(new Dictionary<string, object?>
            {
                ["codigo"] = d.Codigo, ["nombre"] = d.Nombre, ["naturaleza"] = d.Naturaleza, ["descripcion"] = d.Descripcion
            })
            .Regla("codigo", "requerido|codigo_cuenta|max:20", "Código")
            .Regla("nombre", "requerido|min:3|max:120", "Nombre")
            .Regla("naturaleza", "requerido|en:DEUDORA,ACREEDORA", "Naturaleza")
            .Regla("descripcion", "max:255", "Descripción");

        if (d.Codigo != "" && _cuentas.ExisteCodigo(d.Codigo, id))
        {
            v.AgregarError("codigo", "Ya existe una cuenta con ese código.");
        }
        if (d.PadreId != null)
        {
            var padre = _cuentas.BuscarPorId(d.PadreId.Value);
            if (padre == null)
                v.AgregarError("padre_id", "La cuenta superior no existe.");
            else if (id != null && padre.Id == id)
                v.AgregarError("padre_id", "Una cuenta no puede ser su propia cuenta superior.");
            else if (padre.AceptaMovimientos)
                v.AgregarError("padre_id", "La cuenta superior debe ser una cuenta de grupo.");
            else if (!d.Codigo.StartsWith(padre.Codigo) || d.Codigo.Length <= padre.Codigo.Length)
                v.AgregarError("codigo", $"El código debe comenzar con el de la cuenta superior ({padre.Codigo}) y ser más largo.");
        }
        else if (d.Codigo.Length > 1)
        {
            v.AgregarError("padre_id", "Seleccione la cuenta superior (solo las cuentas de un dígito no tienen superior).");
        }
        v.ValidarOFallar();
    }
}
