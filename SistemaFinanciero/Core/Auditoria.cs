namespace SistemaFinanciero.Core;

/// <summary>
/// BITÁCORA DE AUDITORÍA (Audit Trail): guarda quién, cuándo y cómo se hizo cada acción
/// en la tabla audit_logs, que la base de datos no deja modificar ni borrar (triggers).
/// </summary>
public static class Auditoria
{
    public const string Insertar = "INSERT";
    public const string ActualizarAccion = "UPDATE";
    public const string Eliminar = "DELETE";
    public const string Autorizar = "AUTHORIZE";
    public const string Anular = "ANULAR";
    public const string Login = "LOGIN";
    public const string Logout = "LOGOUT";
    public const string LoginFallido = "LOGIN_FALLIDO";
    public const string Exportar = "EXPORTAR";

    private static readonly string[] CamposSensibles = { "password_hash", "password", "contrasena", "confirmar", "_csrf" };

    public static void Registrar(string tabla, object? registroId, string accion,
                                 IDictionary<string, object?>? antes = null,
                                 IDictionary<string, object?>? despues = null,
                                 int? usuarioId = null)
    {
        const string sql = @"INSERT INTO audit_logs
                               (table_name, record_id, action, old_values, new_values, user_id, ip_address, user_agent)
                             VALUES (?, ?, ?, ?, ?, ?, ?, ?)";
        using var comando = Conexion.Comando(sql, new object?[]
        {
            tabla,
            registroId?.ToString(),
            accion,
            AJson(antes),
            AJson(despues),
            usuarioId ?? Auth.Id,
            Contexto.Ip,
            Contexto.Navegador
        });
        comando.ExecuteNonQuery();
    }

    private static string? AJson(IDictionary<string, object?>? datos)
    {
        if (datos == null) return null;
        var limpio = datos.Where(p => !CamposSensibles.Contains(p.Key)).ToDictionary(p => p.Key, p => p.Value);
        return Json.Texto(limpio);
    }
}
