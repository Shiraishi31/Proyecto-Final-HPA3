using Microsoft.AspNetCore.Mvc;
using SistemaFinanciero.Servicios;

namespace SistemaFinanciero.Controllers;

/// <summary>Bitácora de auditoría (solo lectura).</summary>
public sealed class AuditoriaController : ControladorBase
{
    private readonly AuditoriaServicio _servicio = new();

    public IActionResult Index()
    {
        Requerir("auditoria");
        return Vista("Bitácora de auditoría", _servicio.Listar(Consulta()));
    }

    public IActionResult Ver(long id)
    {
        Requerir("auditoria");
        if (id < 1) throw new Core.NoEncontradoException();
        return Vista("Registro de auditoría", _servicio.Obtener(id));
    }
}
