namespace SistemaFinanciero.Entidades;

/// <summary>Cuenta del catálogo (tabla cuentas).</summary>
public sealed class Cuenta
{
    public int Id { get; set; }
    public string Codigo { get; set; } = "";
    public string Nombre { get; set; } = "";
    public int ClaseId { get; set; }
    public string Naturaleza { get; set; } = "";
    public int? PadreId { get; set; }
    public bool AceptaMovimientos { get; set; }
    public string? Descripcion { get; set; }
    public bool Activo { get; set; }
    public int CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; }
    public int? UpdatedBy { get; set; }
    public DateTime? UpdatedAt { get; set; }

    public string? ClaseNombre { get; set; }
    public string? PadreCodigo { get; set; }
    public string? PadreNombre { get; set; }
    public string? CreadoPorNombre { get; set; }
    public string? ModificadoPorNombre { get; set; }
    public long Movimientos { get; set; }
    public long Hijas { get; set; }
}

/// <summary>Clase del catálogo: 1-3 Balance General, 4-7 Estado de Resultados.</summary>
public sealed class ClaseCuenta
{
    public int Id { get; set; }
    public string Nombre { get; set; } = "";
    public string EstadoFinanciero { get; set; } = "";
    public string Naturaleza { get; set; } = "";
}

/// <summary>Transacción del Diario General (tabla asientos). No se elimina: se anula.</summary>
public sealed class Asiento
{
    public int Id { get; set; }
    public int Numero { get; set; }
    public DateTime Fecha { get; set; }
    public string Concepto { get; set; } = "";
    public string? Referencia { get; set; }
    public decimal TotalDebe { get; set; }
    public decimal TotalHaber { get; set; }
    public string Estado { get; set; } = "REGISTRADO";
    public string? MotivoAnulacion { get; set; }
    public int? AnuladoPor { get; set; }
    public DateTime? AnuladoAt { get; set; }
    public int CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; }
    public int? UpdatedBy { get; set; }
    public DateTime? UpdatedAt { get; set; }

    public string? RegistradoPor { get; set; }
    public string? ModificadoPor { get; set; }
    public string? AnuladoPorNombre { get; set; }
    public List<AsientoDetalle> Lineas { get; set; } = new();

    public bool Anulado => Estado == "ANULADO";
}

/// <summary>Línea (debe / haber) de un asiento (tabla asiento_detalles).</summary>
public sealed class AsientoDetalle
{
    public int Id { get; set; }
    public int AsientoId { get; set; }
    public int Linea { get; set; }
    public int CuentaId { get; set; }
    public string? Descripcion { get; set; }
    public decimal Debe { get; set; }
    public decimal Haber { get; set; }
    public string? CuentaCodigo { get; set; }
    public string? CuentaNombre { get; set; }
    public string? Codigo { get; set; }
    public string? Nombre { get; set; }
}

/// <summary>Período contable que autoriza el Gerente Financiero.</summary>
public sealed class Periodo
{
    public int Id { get; set; }
    public string Nombre { get; set; } = "";
    public DateTime FechaInicio { get; set; }
    public DateTime FechaFin { get; set; }
    public string Estado { get; set; } = "ABIERTO";
    public int CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; }
    public string? CreadoPorNombre { get; set; }
    public long TotalAsientos { get; set; }

    // Se llenan en CierreServicio.ListarPeriodos
    public string Integridad { get; set; } = "SIN_AUTORIZAR";
    public Cierre? CierreVigente { get; set; }

    public string Desde => FechaInicio.ToString("yyyy-MM-dd");
    public string Hasta => FechaFin.ToString("yyyy-MM-dd");
}

/// <summary>Suma del debe y el haber de una cuenta en un rango (para los informes).</summary>
public sealed class SumaCuenta
{
    public int Id { get; set; }
    public string Codigo { get; set; } = "";
    public string Nombre { get; set; } = "";
    public int ClaseId { get; set; }
    public string Naturaleza { get; set; } = "";
    public int? PadreId { get; set; }
    public string? GrupoCodigo { get; set; }
    public string? GrupoNombre { get; set; }
    public decimal Debe { get; set; }
    public decimal Haber { get; set; }
}

/// <summary>Autorización (cierre) de un período por el Gerente Financiero.</summary>
public sealed class Cierre
{
    public int Id { get; set; }
    public int PeriodoId { get; set; }
    public int AutorizadoPor { get; set; }
    public int CertificadoId { get; set; }
    public DateTime FechaAutorizacion { get; set; }
    public string Declaracion { get; set; } = "";
    public string? IpAddress { get; set; }
    public bool Vigente { get; set; }
    public string AutorizadoPorNombre { get; set; } = "";
    public string? AutorizadoPorEmail { get; set; }
    public string CertificadoPem { get; set; } = "";
    public string HuellaSha256 { get; set; } = "";
    public string Sujeto { get; set; } = "";
    public DateTime ValidoHasta { get; set; }
}

/// <summary>Firma digital de uno de los tres informes de un cierre.</summary>
public sealed class CierreFirma
{
    public int Id { get; set; }
    public int CierreId { get; set; }
    public string Informe { get; set; } = "";
    public string HashSha256 { get; set; } = "";
    public string Firma { get; set; } = "";
    public string DatosJson { get; set; } = "";
}

/// <summary>Opción simple (id + nombre) para listas desplegables.</summary>
public sealed class Opcion
{
    public int Id { get; set; }
    public string Nombre { get; set; } = "";
}
