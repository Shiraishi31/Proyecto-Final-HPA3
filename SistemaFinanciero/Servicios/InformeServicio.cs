using System.Text.Json.Nodes;
using SistemaFinanciero.Core;
using SistemaFinanciero.Entidades;
using SistemaFinanciero.Modelos;

namespace SistemaFinanciero.Servicios;

/// <summary>
/// CAPA DE NEGOCIO: los tres informes financieros.
///  1. Diario General ............ todos los asientos del período.
///  2. Estado de Resultados ...... solo clases 4, 5, 6 y 7 (ingresos, costos y gastos).
///  3. Balance General ........... solo clases 1, 2 y 3 (saldos acumulados a la fecha de corte).
/// Todos los montos se manejan en centavos enteros (clase Dinero).
/// </summary>
public sealed class InformeServicio
{
    public static readonly (string Clave, string Nombre)[] Informes =
    {
        ("DIARIO_GENERAL", "Diario General"),
        ("ESTADO_RESULTADOS", "Estado de Resultados"),
        ("BALANCE_GENERAL", "Balance General")
    };

    public static string NombreInforme(string clave) => Informes.FirstOrDefault(i => i.Clave == clave).Nombre ?? clave;

    private readonly InformeModelo _modelo = new();
    private readonly PeriodoModelo _periodos = new();

    public List<Periodo> Periodos() => _periodos.Listar();

    public Periodo Periodo(int id) => _periodos.BuscarPorId(id) ?? throw new NoEncontradoException("El período no existe.");

    public Periodo? PeriodoActual() => _periodos.Actual();

    // ------------------------------------------------------------------
    // 1. DIARIO GENERAL
    // ------------------------------------------------------------------
    public DiarioGeneral Diario(Periodo periodo)
    {
        var asientos = _modelo.AsientosEnRango(periodo.Desde, periodo.Hasta);
        var registrados = asientos.Where(a => a.Estado == "REGISTRADO").ToList();
        return new DiarioGeneral
        {
            Asientos = asientos,
            TotalDebe = registrados.Sum(a => Dinero.ACentavos(a.TotalDebe)),
            TotalHaber = registrados.Sum(a => Dinero.ACentavos(a.TotalHaber)),
            Registrados = registrados.Count,
            Anulados = asientos.Count - registrados.Count
        };
    }

    // ------------------------------------------------------------------
    // 2. ESTADO DE RESULTADOS (clases 4, 5, 6, 7)
    // ------------------------------------------------------------------
    public EstadoResultados Resultados(Periodo periodo)
    {
        var filas = _modelo.SumasPorCuenta(periodo.Desde, periodo.Hasta, new[] { 4, 5, 6, 7 });
        var secciones = new List<SeccionResultados>
        {
            new() { Clave = "ingresos", Titulo = "Ingresos" },
            new() { Clave = "costos", Titulo = "Costos" },
            new() { Clave = "gastos", Titulo = "Gastos de operación" },
            new() { Clave = "otros_ingresos", Titulo = "Otros ingresos" },
            new() { Clave = "otros_gastos", Titulo = "Otros gastos" }
        };
        foreach (var f in filas)
        {
            var debe = Dinero.ACentavos(f.Debe);
            var haber = Dinero.ACentavos(f.Haber);
            var (clave, monto) = f.ClaseId switch
            {
                4 => ("ingresos", haber - debe),
                5 => ("costos", debe - haber),
                6 => ("gastos", debe - haber),
                _ when f.Naturaleza == "ACREEDORA" => ("otros_ingresos", haber - debe),
                _ => ("otros_gastos", debe - haber)
            };
            if (monto == 0) continue;
            var seccion = secciones.First(s => s.Clave == clave);
            seccion.Cuentas.Add(new LineaInforme(f.Codigo, f.Nombre, monto));
            seccion.Total += monto;
        }

        long Total(string clave) => secciones.First(s => s.Clave == clave).Total;
        var ingresos = Total("ingresos");
        var costos = Total("costos");
        var gastos = Total("gastos");
        var otrosNeto = Total("otros_ingresos") - Total("otros_gastos");
        var utilidadBruta = ingresos - costos;
        var utilidadOperacion = utilidadBruta - gastos;
        return new EstadoResultados
        {
            Secciones = secciones,
            Ingresos = ingresos, Costos = costos, Gastos = gastos, OtrosNeto = otrosNeto,
            UtilidadBruta = utilidadBruta, UtilidadOperacion = utilidadOperacion, UtilidadNeta = utilidadOperacion + otrosNeto
        };
    }

    // ------------------------------------------------------------------
    // 3. BALANCE GENERAL (clases 1, 2, 3)
    // ------------------------------------------------------------------
    public BalanceGeneral Balance(Periodo periodo)
    {
        var corte = periodo.Hasta;
        var filas = _modelo.SumasPorCuenta(null, corte, new[] { 1, 2, 3 });
        var bloques = new List<BloqueBalance>
        {
            new() { Clase = 1, Titulo = "Activo" },
            new() { Clase = 2, Titulo = "Pasivo" },
            new() { Clase = 3, Titulo = "Patrimonio" }
        };
        foreach (var f in filas)
        {
            var debe = Dinero.ACentavos(f.Debe);
            var haber = Dinero.ACentavos(f.Haber);
            var monto = f.ClaseId == 1 ? debe - haber : haber - debe;
            if (monto == 0) continue;
            var bloque = bloques.First(b => b.Clase == f.ClaseId);
            var codigoGrupo = f.GrupoCodigo ?? f.ClaseId.ToString();
            var grupo = bloque.Grupos.FirstOrDefault(g => (g.Codigo == "" ? f.ClaseId.ToString() : g.Codigo) == codigoGrupo);
            if (grupo == null)
            {
                grupo = new GrupoBalance { Codigo = f.GrupoCodigo ?? "", Nombre = f.GrupoNombre ?? bloque.Titulo };
                bloque.Grupos.Add(grupo);
            }
            grupo.Cuentas.Add(new LineaInforme(f.Codigo, f.Nombre, monto));
            grupo.Total += monto;
            bloque.Total += monto;
        }

        // Mientras no se hagan asientos de cierre, el resultado acumulado de las cuentas
        // de resultados forma parte del patrimonio. Sin esto, el balance NO cuadraría.
        var utilidad = ResultadoAcumulado(corte);
        var totalActivo = bloques[0].Total;
        var totalPasivo = bloques[1].Total;
        var totalPatrimonio = bloques[2].Total + utilidad;
        var diferencia = totalActivo - (totalPasivo + totalPatrimonio);
        return new BalanceGeneral
        {
            Corte = corte,
            Bloques = bloques,
            UtilidadEjercicio = utilidad,
            TotalActivo = totalActivo,
            TotalPasivo = totalPasivo,
            TotalPatrimonio = totalPatrimonio,
            TotalPasivoPatrimonio = totalPasivo + totalPatrimonio,
            Diferencia = diferencia,
            Cuadra = diferencia == 0
        };
    }

    /// <summary>Utilidad (o pérdida) acumulada hasta la fecha: suma de (haber - debe) de las clases 4 a 7.</summary>
    private long ResultadoAcumulado(string corte) =>
        _modelo.SumasPorCuenta(null, corte, new[] { 4, 5, 6, 7 }).Sum(f => Dinero.ACentavos(f.Haber) - Dinero.ACentavos(f.Debe));

    // ------------------------------------------------------------------
    // Datos que se firman (JSON canónico: claves ordenadas, montos como texto)
    // ------------------------------------------------------------------
    public string DatosParaFirma(string informe, Periodo periodo)
    {
        var datos = new SortedDictionary<string, JsonNode?>(StringComparer.Ordinal)
        {
            ["informe"] = informe,
            ["periodo"] = Objeto(("id", periodo.Id), ("desde", periodo.Desde), ("hasta", periodo.Hasta))
        };
        var detalle = informe switch
        {
            "DIARIO_GENERAL" => CanonicoDiario(Diario(periodo)),
            "ESTADO_RESULTADOS" => CanonicoResultados(Resultados(periodo)),
            "BALANCE_GENERAL" => CanonicoBalance(Balance(periodo)),
            _ => throw new ArgumentException($"Informe desconocido: {informe}")
        };
        foreach (var (clave, valor) in detalle)
        {
            datos[clave] = valor;
        }
        return Construir(datos).ToJsonString(Json.Opciones);
    }

    private static List<(string, JsonNode?)> CanonicoDiario(DiarioGeneral d)
    {
        var asientos = new List<(string, JsonNode?)>();
        foreach (var a in d.Asientos)
        {
            var lineas = a.Lineas.Select(l => ($"L{l.Linea:000}", (JsonNode?)Objeto(
                ("cuenta", $"{l.Codigo} {l.Nombre}"),
                ("descripcion", l.Descripcion ?? ""),
                ("debe", Dinero.ADecimal(Dinero.ACentavos(l.Debe))),
                ("haber", Dinero.ADecimal(Dinero.ACentavos(l.Haber)))))).ToList();
            asientos.Add(($"N{a.Numero:000000}", Objeto(
                ("fecha", a.Fecha.ToString("yyyy-MM-dd")),
                ("concepto", a.Concepto),
                ("referencia", a.Referencia ?? ""),
                ("estado", a.Estado),
                ("lineas", Objeto(lineas.ToArray())))));
        }
        return new()
        {
            ("asientos", Objeto(asientos.ToArray())),
            ("totales", Objeto(("debe", Dinero.ADecimal(d.TotalDebe)), ("haber", Dinero.ADecimal(d.TotalHaber))))
        };
    }

    private static List<(string, JsonNode?)> CanonicoResultados(EstadoResultados r)
    {
        var cuentas = r.Secciones.SelectMany(s => s.Cuentas)
            .Select(c => ($"C{c.Codigo}", (JsonNode?)Objeto(("nombre", c.Nombre), ("monto", Dinero.ADecimal(c.Monto))))).ToArray();
        return new()
        {
            ("cuentas", Objeto(cuentas)),
            ("resultados", Objeto(
                ("ingresos", Dinero.ADecimal(r.Ingresos)),
                ("costos", Dinero.ADecimal(r.Costos)),
                ("gastos", Dinero.ADecimal(r.Gastos)),
                ("otros_neto", Dinero.ADecimal(r.OtrosNeto)),
                ("utilidad_neta", Dinero.ADecimal(r.UtilidadNeta))))
        };
    }

    private static List<(string, JsonNode?)> CanonicoBalance(BalanceGeneral b)
    {
        var cuentas = b.Bloques.SelectMany(x => x.Grupos).SelectMany(g => g.Cuentas)
            .Select(c => ($"C{c.Codigo}", (JsonNode?)Objeto(("nombre", c.Nombre), ("monto", Dinero.ADecimal(c.Monto))))).ToArray();
        return new()
        {
            ("cuentas", Objeto(cuentas)),
            ("totales", Objeto(
                ("activo", Dinero.ADecimal(b.TotalActivo)),
                ("pasivo", Dinero.ADecimal(b.TotalPasivo)),
                ("patrimonio", Dinero.ADecimal(b.TotalPatrimonio)),
                ("utilidad_ejercicio", Dinero.ADecimal(b.UtilidadEjercicio))))
        };
    }

    /// <summary>Objeto JSON con las claves en orden alfabético (si está vacío se escribe []).</summary>
    private static JsonNode Objeto(params (string Clave, JsonNode? Valor)[] pares)
    {
        var ordenado = new SortedDictionary<string, JsonNode?>(StringComparer.Ordinal);
        foreach (var (clave, valor) in pares)
        {
            ordenado[clave] = valor;
        }
        return Construir(ordenado);
    }

    private static JsonNode Construir(SortedDictionary<string, JsonNode?> ordenado)
    {
        if (ordenado.Count == 0) return new JsonArray();
        var objeto = new JsonObject();
        foreach (var (clave, valor) in ordenado)
        {
            objeto[clave] = valor;
        }
        return objeto;
    }
}
