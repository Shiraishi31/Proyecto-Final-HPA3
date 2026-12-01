using System.Text.RegularExpressions;
using SistemaFinanciero.Core;
using SistemaFinanciero.Entidades;
using SistemaFinanciero.Modelos;

namespace SistemaFinanciero.Servicios;

/// <summary>
/// CAPA DE NEGOCIO: transacciones del Diario General.
///  - Se guarda qué usuario registra cada transacción (created_by).
///  - Partida doble: el total del debe debe ser igual al del haber.
///  - Las transacciones NO se eliminan: se anulan indicando el motivo.
/// </summary>
public sealed class AsientoServicio
{
    public const int PorPagina = 15;
    private readonly AsientoModelo _asientos = new();
    private readonly CuentaModelo _cuentas = new();
    private readonly PeriodoModelo _periodos = new();

    private sealed record Cabecera(string Fecha, string Concepto, string? Referencia, long TotalDebe, long TotalHaber);
    private sealed record Linea(int CuentaId, string? Descripcion, long Debe, long Haber, bool DebeValido, bool HaberValido);

    public Paginado<Asiento> Listar(Entrada e)
    {
        var filtros = new Dictionary<string, string>
        {
            ["desde"] = Validador.EsFecha(e["desde"]) ? e["desde"] : "",
            ["hasta"] = Validador.EsFecha(e["hasta"]) ? e["hasta"] : "",
            ["estado"] = e["estado"] is "REGISTRADO" or "ANULADO" ? e["estado"] : "",
            ["buscar"] = Validador.Texto(e["buscar"], 60)
        };
        var total = _asientos.ContarFiltrados(filtros);
        var (pagina, paginas) = Paginado<Asiento>.Calcular(total, PorPagina, e["pagina"]);
        return new Paginado<Asiento>
        {
            Filtros = filtros, Items = _asientos.Listar(filtros, pagina, PorPagina), Total = total, Pagina = pagina, Paginas = paginas
        };
    }

    public Asiento Obtener(int id)
    {
        var asiento = _asientos.BuscarPorId(id) ?? throw new NoEncontradoException("El asiento no existe.");
        asiento.Lineas = _asientos.Detalles(id);
        return asiento;
    }

    public List<Cuenta> CuentasDisponibles() => _cuentas.ParaMovimientos();

    public (int Id, int Numero, string? Advertencia) Crear(Entrada entrada)
    {
        var (cabecera, lineas) = Normalizar(entrada);
        Validar(cabecera, lineas);
        var (id, numero) = Conexion.Transaccion(() =>
        {
            var numero = _asientos.SiguienteNumero();
            var id = _asientos.Crear(numero, cabecera.Fecha, cabecera.Concepto, cabecera.Referencia,
                                     Dinero.AMonto(cabecera.TotalDebe), Dinero.AMonto(cabecera.TotalHaber), Auth.Id!.Value);
            InsertarLineas(id, lineas);
            Auditoria.Registrar("asientos", id, Auditoria.Insertar, null, Instantanea(id));
            return (id, numero);
        });
        return (id, numero, AdvertenciaPeriodos(cabecera.Fecha));
    }

    public string? Actualizar(int id, Entrada entrada)
    {
        var actual = Obtener(id);
        if (actual.Estado != "REGISTRADO")
        {
            throw new ReglaNegocioException("Un asiento anulado no puede modificarse.");
        }
        var (cabecera, lineas) = Normalizar(entrada);
        Validar(cabecera, lineas);
        Conexion.Transaccion(() =>
        {
            var antes = Instantanea(id);
            _asientos.Actualizar(id, cabecera.Fecha, cabecera.Concepto, cabecera.Referencia,
                                 Dinero.AMonto(cabecera.TotalDebe), Dinero.AMonto(cabecera.TotalHaber), Auth.Id!.Value);
            _asientos.EliminarDetalles(id);
            InsertarLineas(id, lineas);
            Auditoria.Registrar("asientos", id, Auditoria.ActualizarAccion, antes, Instantanea(id));
        });
        var fechaActual = actual.Fecha.ToString("yyyy-MM-dd");
        return AdvertenciaPeriodos(string.CompareOrdinal(fechaActual, cabecera.Fecha) < 0 ? fechaActual : cabecera.Fecha);
    }

    /// <summary>Anula el asiento (no lo borra) y guarda el motivo, quién y cuándo.</summary>
    public string? Anular(int id, string motivoEntrada)
    {
        var asiento = Obtener(id);
        if (asiento.Estado == "ANULADO")
        {
            throw new ReglaNegocioException("El asiento ya estaba anulado.");
        }
        var motivo = Validador.Texto(motivoEntrada, 255);
        new Validador(new Dictionary<string, object?> { ["motivo"] = motivo })
            .Regla("motivo", "requerido|min:10|max:255", "Motivo de la anulación")
            .ValidarOFallar();

        Conexion.Transaccion(() =>
        {
            var antes = Instantanea(id);
            _asientos.Anular(id, motivo, Auth.Id!.Value);
            var despues = new Dictionary<string, object?>(antes) { ["estado"] = "ANULADO", ["motivo_anulacion"] = motivo };
            Auditoria.Registrar("asientos", id, Auditoria.Anular, antes, despues);
        });
        return AdvertenciaPeriodos(asiento.Fecha.ToString("yyyy-MM-dd"));
    }

    private void InsertarLineas(int asientoId, List<Linea> lineas)
    {
        for (var i = 0; i < lineas.Count; i++)
        {
            var l = lineas[i];
            _asientos.InsertarDetalle(asientoId, i + 1, l.CuentaId, l.Descripcion, Dinero.AMonto(l.Debe), Dinero.AMonto(l.Haber));
        }
    }

    /// <summary>Lee la cabecera y las líneas (campos repetidos lineas_cuenta, lineas_debe...).</summary>
    private static (Cabecera, List<Linea>) Normalizar(Entrada e)
    {
        var referencia = Validador.Texto(e["referencia"], 60);
        var cuentas = e.Lista("lineas_cuenta");
        var descripciones = e.Lista("lineas_descripcion");
        var debes = e.Lista("lineas_debe");
        var haberes = e.Lista("lineas_haber");
        var lineas = new List<Linea>();
        var filas = new[] { cuentas.Length, descripciones.Length, debes.Length, haberes.Length }.Max();
        for (var i = 0; i < filas; i++)
        {
            var cuenta = Validador.Entero(cuentas.ElementAtOrDefault(i));
            var debe = Validador.Decimal(debes.ElementAtOrDefault(i));
            var haber = Validador.Decimal(haberes.ElementAtOrDefault(i));
            var descripcion = Validador.Texto(descripciones.ElementAtOrDefault(i), 255);
            if (cuenta is null or 0 && debe == "" && haber == "" && descripcion == "")
            {
                continue; // fila vacía
            }
            debe = debe == "" ? "0" : debe;
            haber = haber == "" ? "0" : haber;
            lineas.Add(new Linea(cuenta ?? 0, descripcion == "" ? null : descripcion,
                                 Dinero.ACentavos(debe), Dinero.ACentavos(haber),
                                 Regex.IsMatch(debe, @"^\d{1,13}(\.\d{1,2})?$"), Regex.IsMatch(haber, @"^\d{1,13}(\.\d{1,2})?$")));
        }
        var cabecera = new Cabecera(Validador.Texto(e["fecha"], 10), Validador.Texto(e["concepto"], 255),
                                    referencia == "" ? null : referencia, lineas.Sum(l => l.Debe), lineas.Sum(l => l.Haber));
        return (cabecera, lineas);
    }

    private void Validar(Cabecera c, List<Linea> lineas)
    {
        var v = new Validador(new Dictionary<string, object?> { ["fecha"] = c.Fecha, ["concepto"] = c.Concepto, ["referencia"] = c.Referencia })
            .Regla("fecha", "requerido|fecha", "Fecha")
            .Regla("concepto", "requerido|min:5|max:255", "Concepto")
            .Regla("referencia", "max:60", "Referencia");

        var errores = new List<string>();
        if (lineas.Count < 2)
        {
            errores.Add("El asiento debe tener al menos dos líneas (partida doble).");
        }
        var cuentas = _cuentas.PorIds(lineas.Select(l => l.CuentaId).Where(id => id > 0).Distinct().ToList());
        for (var i = 0; i < lineas.Count; i++)
        {
            var n = i + 1;
            var l = lineas[i];
            var cuenta = cuentas.GetValueOrDefault(l.CuentaId);
            if (cuenta == null)
                errores.Add($"Línea {n}: seleccione una cuenta válida.");
            else if (!cuenta.Activo || !cuenta.AceptaMovimientos)
                errores.Add($"Línea {n}: la cuenta {cuenta.Codigo} está inactiva o es de grupo.");
            else if (!l.DebeValido || !l.HaberValido)
                errores.Add($"Línea {n}: los montos deben ser números positivos con máximo 2 decimales.");
            else if (l.Debe > 0 == l.Haber > 0)
                errores.Add($"Línea {n}: registre el monto en el debe o en el haber (solo en uno).");
        }
        if (lineas.Count >= 2 && c.TotalDebe != c.TotalHaber)
        {
            errores.Add($"El asiento no cuadra: debe = {Dinero.Formatear(c.TotalDebe)} y haber = {Dinero.Formatear(c.TotalHaber)}. " +
                        $"La diferencia es {Dinero.Formatear(Math.Abs(c.TotalDebe - c.TotalHaber))}.");
        }
        if (lineas.Count >= 2 && c.TotalDebe == 0)
        {
            errores.Add("El total del asiento debe ser mayor que cero.");
        }
        if (errores.Count > 0)
        {
            v.AgregarError("lineas", string.Join("\n", errores));
        }
        v.ValidarOFallar();
    }

    private string? AdvertenciaPeriodos(string fecha)
    {
        var afectados = _periodos.AutorizadosAfectadosPor(fecha);
        if (afectados.Count == 0) return null;
        var nombres = string.Join(", ", afectados.Select(p => p.Nombre));
        return $"Este cambio afecta informes ya autorizados ({nombres}). Desde ahora aparecerán como Falta por permiso " +
               "hasta que el Gerente Financiero los revise y vuelva a autorizar.";
    }

    private Dictionary<string, object?> Instantanea(int id)
    {
        var a = _asientos.BuscarPorId(id);
        return new Dictionary<string, object?>
        {
            ["numero"] = a?.Numero,
            ["fecha"] = a?.Fecha.ToString("yyyy-MM-dd"),
            ["concepto"] = a?.Concepto,
            ["referencia"] = a?.Referencia,
            ["estado"] = a?.Estado,
            ["total_debe"] = a?.TotalDebe.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture),
            ["total_haber"] = a?.TotalHaber.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture),
            ["lineas"] = _asientos.Detalles(id).Select(l => new Dictionary<string, object?>
            {
                ["cuenta"] = $"{l.CuentaCodigo} {l.CuentaNombre}",
                ["debe"] = l.Debe.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture),
                ["haber"] = l.Haber.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)
            }).ToList()
        };
    }
}
