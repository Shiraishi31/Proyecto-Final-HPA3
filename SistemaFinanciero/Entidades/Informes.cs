namespace SistemaFinanciero.Entidades;

/// <summary>Una cuenta con su monto dentro de un informe.</summary>
public sealed record LineaInforme(string Codigo, string Nombre, long Monto);

/// <summary>Diario General de un período (todos los asientos, incluidos los anulados).</summary>
public sealed class DiarioGeneral
{
    public List<Asiento> Asientos { get; init; } = new();
    public long TotalDebe { get; init; }
    public long TotalHaber { get; init; }
    public int Registrados { get; init; }
    public int Anulados { get; init; }
}

/// <summary>Sección del Estado de Resultados (Ingresos, Costos, Gastos...).</summary>
public sealed class SeccionResultados
{
    public string Clave { get; init; } = "";
    public string Titulo { get; init; } = "";
    public List<LineaInforme> Cuentas { get; } = new();
    public long Total { get; set; }
}

/// <summary>Estado de Resultados: solo clases 4, 5, 6 y 7. Calcula la utilidad neta.</summary>
public sealed class EstadoResultados
{
    public List<SeccionResultados> Secciones { get; init; } = new();
    public long Ingresos { get; init; }
    public long Costos { get; init; }
    public long Gastos { get; init; }
    public long OtrosNeto { get; init; }
    public long UtilidadBruta { get; init; }
    public long UtilidadOperacion { get; init; }
    public long UtilidadNeta { get; init; }

    public SeccionResultados Seccion(string clave) => Secciones.First(s => s.Clave == clave);
}

/// <summary>Grupo de cuentas dentro de un bloque del Balance (ej. Activo corriente).</summary>
public sealed class GrupoBalance
{
    public string Codigo { get; init; } = "";
    public string Nombre { get; init; } = "";
    public List<LineaInforme> Cuentas { get; } = new();
    public long Total { get; set; }
}

/// <summary>Bloque del Balance: Activo, Pasivo o Patrimonio.</summary>
public sealed class BloqueBalance
{
    public int Clase { get; init; }
    public string Titulo { get; init; } = "";
    public List<GrupoBalance> Grupos { get; } = new();
    public long Total { get; set; }
}

/// <summary>Balance General: solo clases 1, 2 y 3. Debe cumplir Activo = Pasivo + Patrimonio.</summary>
public sealed class BalanceGeneral
{
    public string Corte { get; init; } = "";
    public List<BloqueBalance> Bloques { get; init; } = new();
    public long UtilidadEjercicio { get; init; }
    public long TotalActivo { get; init; }
    public long TotalPasivo { get; init; }
    public long TotalPatrimonio { get; init; }
    public long TotalPasivoPatrimonio { get; init; }
    public long Diferencia { get; init; }
    public bool Cuadra { get; init; }

    public BloqueBalance Bloque(int clase) => Bloques.First(b => b.Clase == clase);
}

/// <summary>Un dato que cambió después de la firma.</summary>
public sealed record CambioFirma(string Campo, string? Firmado, string? Actual);

/// <summary>Resultado de verificar la firma de un informe.</summary>
public sealed class VerificacionInforme
{
    public bool Valido { get; init; }
    public string? HashFirmado { get; init; }
    public string HashActual { get; init; } = "";
    public string? Firma { get; init; }
    public List<CambioFirma> Cambios { get; init; } = new();
}

/// <summary>Resultado de verificar las tres firmas de un período.</summary>
public sealed class Verificacion
{
    public string Estado { get; init; } = "SIN_AUTORIZAR";
    public Cierre? Cierre { get; init; }
    public Dictionary<string, VerificacionInforme> Informes { get; init; } = new();
}

/// <summary>Resultado de verificar un solo informe (para el PDF).</summary>
public sealed class VerificacionUnInforme
{
    public string Estado { get; init; } = "SIN_AUTORIZAR";
    public Cierre? Cierre { get; init; }
    public VerificacionInforme? Detalle { get; init; }
}

/// <summary>Resumen que ve el Gerente antes de firmar.</summary>
public sealed class ResumenCierre
{
    public int Registrados { get; init; }
    public int Anulados { get; init; }
    public long TotalMovimiento { get; init; }
    public EstadoResultados Resultados { get; init; } = new();
    public BalanceGeneral Balance { get; init; } = new();
}
