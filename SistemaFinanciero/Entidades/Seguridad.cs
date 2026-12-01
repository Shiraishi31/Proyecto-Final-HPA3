using SistemaFinanciero.Modelos;

namespace SistemaFinanciero.Entidades;

/// <summary>Usuario administrativo (tabla usuarios).</summary>
public sealed class Usuario
{
    public int Id { get; set; }
    public string Nombre { get; set; } = "";
    public string Apellido { get; set; } = "";
    [Columna("usuario")] public string Login { get; set; } = "";
    public string Email { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public bool Activo { get; set; }
    public int IntentosFallidos { get; set; }
    public DateTime? BloqueadoHasta { get; set; }
    public DateTime? UltimoAcceso { get; set; }
    public int? CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; }
    public int? UpdatedBy { get; set; }
    public DateTime? UpdatedAt { get; set; }

    // Columnas calculadas en las consultas
    public string? Roles { get; set; }
    public string? CreadoPorNombre { get; set; }
    public string? ModificadoPorNombre { get; set; }

    /// <summary>Roles asignados (se llenan en UsuarioServicio.Obtener).</summary>
    public List<Rol> RolesAsignados { get; set; } = new();
    public List<int> RolesIds => RolesAsignados.Select(r => r.Id).ToList();

    public string NombreCompleto => $"{Nombre} {Apellido}".Trim();
}

/// <summary>Rol (tabla roles): agrupa permisos sobre los módulos.</summary>
public sealed class Rol
{
    public int Id { get; set; }
    public string Nombre { get; set; } = "";
    public string? Descripcion { get; set; }
    public bool EsSistema { get; set; }
    public int? CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; }
    public int? UpdatedBy { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public long TotalUsuarios { get; set; }
    public long TotalModulos { get; set; }

    /// <summary>Permisos por ID de módulo (se llenan en RolServicio.Obtener).</summary>
    public Dictionary<int, PermisoModulo> Permisos { get; set; } = new();
}

/// <summary>Módulo del sistema sobre el que se otorgan permisos.</summary>
public sealed class Modulo
{
    public int Id { get; set; }
    public string Clave { get; set; } = "";
    public string Nombre { get; set; } = "";
    public string? Descripcion { get; set; }
    public int Orden { get; set; }
}

/// <summary>Permisos de un rol en un módulo (tabla rol_permisos) o permisos combinados de un usuario.</summary>
public sealed class PermisoModulo
{
    public int ModuloId { get; set; }
    public string Clave { get; set; } = "";
    [Columna("puede_ver")] public bool Ver { get; set; }
    [Columna("puede_crear")] public bool Crear { get; set; }
    [Columna("puede_editar")] public bool Editar { get; set; }
    [Columna("puede_eliminar")] public bool Eliminar { get; set; }

    public bool Alguno => Ver || Crear || Editar || Eliminar;
}

/// <summary>Registro de la bitácora de auditoría (tabla audit_logs).</summary>
public sealed class RegistroAuditoria
{
    public long Id { get; set; }
    public string TableName { get; set; } = "";
    public string? RecordId { get; set; }
    public string Action { get; set; } = "";
    public string? OldValues { get; set; }
    public string? NewValues { get; set; }
    public int? UserId { get; set; }
    public string? IpAddress { get; set; }
    public string? UserAgent { get; set; }
    public DateTime CreatedAt { get; set; }
    public string? UsuarioNombre { get; set; }
    [Columna("usuario")] public string? UsuarioLogin { get; set; }

    // Se llenan en AuditoriaServicio.Obtener
    public System.Text.Json.Nodes.JsonObject? Antes { get; set; }
    public System.Text.Json.Nodes.JsonObject? Despues { get; set; }
    public List<RegistroAuditoria> Historial { get; set; } = new();
}

/// <summary>Certificado X.509 (tabla certificados).</summary>
public sealed class Certificado
{
    public int Id { get; set; }
    public string Tipo { get; set; } = "";
    public int? UsuarioId { get; set; }
    public string Sujeto { get; set; } = "";
    public string CertificadoPem { get; set; } = "";
    public string HuellaSha256 { get; set; } = "";
    public DateTime ValidoDesde { get; set; }
    public DateTime ValidoHasta { get; set; }
    public bool Activo { get; set; }
}
