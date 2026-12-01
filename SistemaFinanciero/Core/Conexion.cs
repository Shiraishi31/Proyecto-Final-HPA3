using System.Data.Common;
using System.Text;
using MySqlConnector;

namespace SistemaFinanciero.Core;

/// <summary>
/// CLASE DE CONEXIÓN a MySQL. Abre una sola conexión por petición web (patrón Singleton
/// por petición) y la reutilizan todos los modelos. También maneja las transacciones.
/// </summary>
public static class Conexion
{
    private const string ClaveConexion = "__conexion";
    private const string ClaveTransaccion = "__transaccion";

    /// <summary>Devuelve la conexión de la petición actual (la crea la primera vez).</summary>
    public static DbConnection Obtener()
    {
        var contexto = Contexto.Actual;
        if (contexto?.Items[ClaveConexion] is DbConnection existente)
        {
            return existente;
        }
        var conexion = Crear();
        if (contexto != null)
        {
            contexto.Items[ClaveConexion] = conexion;
            contexto.Response.RegisterForDispose(conexion); // se cierra al terminar la petición
        }
        return conexion;
    }

    private static DbConnection Crear()
    {
        var cadena = new StringBuilder()
            .Append("Server=").Append(Configuracion.Texto("BaseDatos:Servidor", "127.0.0.1")).Append(';')
            .Append("Port=").Append(Configuracion.Entero("BaseDatos:Puerto", 3306)).Append(';')
            .Append("Database=").Append(Configuracion.Texto("BaseDatos:Nombre", "sistema_financiero")).Append(';')
            .Append("User ID=").Append(Configuracion.Texto("BaseDatos:Usuario", "root")).Append(';')
            .Append("Password=").Append(Configuracion.Texto("BaseDatos:Clave")).Append(';')
            .Append("CharSet=utf8mb4;AllowPublicKeyRetrieval=True;")
            .ToString();
        try
        {
            var conexion = new MySqlConnection(cadena);
            conexion.Open();
            return conexion;
        }
        catch (Exception e)
        {
            ManejadorErrores.RegistrarEnLog(e, "conexion");
            throw new ServicioNoDisponibleException(
                "No se pudo conectar a la base de datos. Verifique que MySQL esté encendido " +
                "y que los datos de la sección BaseDatos en appsettings.json sean correctos.", e);
        }
    }

    /// <summary>Transacción activa (si hay una), para asignarla a cada comando.</summary>
    public static DbTransaction? TransaccionActual => Contexto.Actual?.Items[ClaveTransaccion] as DbTransaction;

    /// <summary>
    /// Ejecuta un bloque dentro de una transacción: o se guarda todo, o no se guarda nada.
    /// </summary>
    public static T Transaccion<T>(Func<T> bloque)
    {
        if (TransaccionActual != null)
        {
            return bloque(); // ya estamos dentro de una transacción
        }
        var transaccion = Obtener().BeginTransaction();
        Contexto.Actual!.Items[ClaveTransaccion] = transaccion;
        try
        {
            var resultado = bloque();
            transaccion.Commit();
            return resultado;
        }
        catch
        {
            transaccion.Rollback();
            throw;
        }
        finally
        {
            Contexto.Actual!.Items.Remove(ClaveTransaccion);
            transaccion.Dispose();
        }
    }

    public static void Transaccion(Action bloque) => Transaccion(() => { bloque(); return true; });

    /// <summary>
    /// Crea un comando con parámetros. En el SQL se escribe "?" y aquí se convierte a @p0, @p1...
    /// (consultas preparadas: evitan la inyección SQL).
    /// </summary>
    public static DbCommand Comando(string sql, IReadOnlyList<object?>? parametros = null)
    {
        var comando = Obtener().CreateCommand();
        comando.Transaction = TransaccionActual;
        comando.CommandText = NumerarParametros(sql);
        var lista = parametros ?? Array.Empty<object?>();
        for (var i = 0; i < lista.Count; i++)
        {
            var p = comando.CreateParameter();
            p.ParameterName = "@p" + i;
            p.Value = lista[i] switch
            {
                null => DBNull.Value,
                Enum e => e.ToString(),
                var v => v
            };
            comando.Parameters.Add(p);
        }
        return comando;
    }

    private static string NumerarParametros(string sql)
    {
        var salida = new StringBuilder(sql.Length + 16);
        var n = 0;
        char? comilla = null;
        foreach (var c in sql)
        {
            if (comilla != null)
            {
                if (c == comilla) comilla = null;
                salida.Append(c);
            }
            else if (c is '\'' or '"')
            {
                comilla = c;
                salida.Append(c);
            }
            else if (c == '?')
            {
                salida.Append("@p").Append(n++);
            }
            else
            {
                salida.Append(c);
            }
        }
        return salida.ToString();
    }
}
