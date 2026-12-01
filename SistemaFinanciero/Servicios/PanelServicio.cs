using SistemaFinanciero.Entidades;
using SistemaFinanciero.Modelos;

namespace SistemaFinanciero.Servicios;

/// <summary>Datos que se muestran en la página de inicio.</summary>
public sealed class DatosPanel
{
    public Periodo? Periodo { get; init; }
    public EstadoResultados? Resultados { get; init; }
    public BalanceGeneral? Balance { get; init; }
    public Verificacion? Integridad { get; init; }
    public int AsientosRegistrados { get; init; }
    public int AsientosAnulados { get; init; }
    public List<Asiento> Recientes { get; init; } = new();
}

/// <summary>CAPA DE NEGOCIO: datos que se muestran en la página de inicio.</summary>
public sealed class PanelServicio
{
    public DatosPanel Datos()
    {
        var informes = new InformeServicio();
        var periodo = informes.PeriodoActual();
        var diario = periodo != null ? informes.Diario(periodo) : null;
        return new DatosPanel
        {
            Periodo = periodo,
            Resultados = periodo != null ? informes.Resultados(periodo) : null,
            Balance = periodo != null ? informes.Balance(periodo) : null,
            Integridad = periodo != null ? new CierreServicio().Verificar(periodo) : null,
            AsientosRegistrados = diario?.Registrados ?? 0,
            AsientosAnulados = diario?.Anulados ?? 0,
            Recientes = new AsientoModelo().Recientes(7)
        };
    }
}
