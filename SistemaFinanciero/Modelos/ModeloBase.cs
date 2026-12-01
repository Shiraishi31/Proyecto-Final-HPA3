using System.Collections.Concurrent;
using System.Data.Common;
using System.Globalization;
using System.Reflection;
using System.Text;
using SistemaFinanciero.Core;

namespace SistemaFinanciero.Modelos;

/// <summary>Indica a qué columna de la base de datos corresponde una propiedad (si el nombre no coincide).</summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class ColumnaAttribute : Attribute
{
    public ColumnaAttribute(string nombre) => Nombre = nombre;
    public string Nombre { get; }
}

/// <summary>
/// CAPA DE DATOS: base de todos los modelos. Ejecuta consultas preparadas con la
/// conexión única (clase Conexion) y convierte cada fila en un objeto C#
/// (la columna created_by se guarda en la propiedad CreatedBy, etc.).
/// </summary>
public abstract class ModeloBase
{
    private static readonly ConcurrentDictionary<Type, Dictionary<string, PropertyInfo>> Mapas = new();

    protected List<T> Todos<T>(string sql, params object?[] parametros) where T : new()
    {
        using var comando = Conexion.Comando(sql, parametros);
        using var lector = comando.ExecuteReader();
        var lista = new List<T>();
        while (lector.Read())
        {
            lista.Add(Mapear<T>(lector));
        }
        return lista;
    }

    protected T? Uno<T>(string sql, params object?[] parametros) where T : class, new() =>
        Todos<T>(sql, parametros).FirstOrDefault();

    /// <summary>Filas como diccionarios columna → valor (para guardar copias en la bitácora).</summary>
    protected List<Dictionary<string, object?>> Filas(string sql, params object?[] parametros)
    {
        using var comando = Conexion.Comando(sql, parametros);
        using var lector = comando.ExecuteReader();
        var lista = new List<Dictionary<string, object?>>();
        while (lector.Read())
        {
            var fila = new Dictionary<string, object?>();
            for (var i = 0; i < lector.FieldCount; i++)
            {
                fila[lector.GetName(i)] = ValorSimple(lector.GetValue(i));
            }
            lista.Add(fila);
        }
        return lista;
    }

    protected object? Valor(string sql, params object?[] parametros)
    {
        using var comando = Conexion.Comando(sql, parametros);
        var valor = comando.ExecuteScalar();
        return valor is DBNull ? null : valor;
    }

    protected long Contar(string sql, params object?[] parametros) =>
        Convert.ToInt64(Valor(sql, parametros) ?? 0L, CultureInfo.InvariantCulture);

    protected int Ejecutar(string sql, params object?[] parametros)
    {
        using var comando = Conexion.Comando(sql, parametros);
        return comando.ExecuteNonQuery();
    }

    /// <summary>Ejecuta un INSERT y devuelve el ID generado.</summary>
    protected int Insertar(string sql, params object?[] parametros)
    {
        Ejecutar(sql, parametros);
        return (int)Contar("SELECT LAST_INSERT_ID()");
    }

    /// <summary>"?, ?, ?" para una lista de valores (consultas con IN).</summary>
    protected static string Marcadores(int cantidad) => string.Join(", ", Enumerable.Repeat("?", Math.Max(1, cantidad)));

    // ------------------------------------------------------------------
    // Conversión fila -> objeto
    // ------------------------------------------------------------------

    private static T Mapear<T>(DbDataReader lector) where T : new()
    {
        var mapa = Mapas.GetOrAdd(typeof(T), CrearMapa);
        var objeto = new T();
        for (var i = 0; i < lector.FieldCount; i++)
        {
            if (!mapa.TryGetValue(Normalizar(lector.GetName(i)), out var propiedad)) continue;
            var valor = lector.GetValue(i);
            if (valor is DBNull) continue;
            propiedad.SetValue(objeto, Convertir(valor, propiedad.PropertyType));
        }
        return objeto;
    }

    private static Dictionary<string, PropertyInfo> CrearMapa(Type tipo)
    {
        var mapa = new Dictionary<string, PropertyInfo>();
        foreach (var p in tipo.GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => p.CanWrite))
        {
            var columna = p.GetCustomAttribute<ColumnaAttribute>()?.Nombre ?? p.Name;
            mapa[Normalizar(columna)] = p;
        }
        return mapa;
    }

    private static string Normalizar(string nombre) => nombre.Replace("_", "").ToLowerInvariant();

    private static object? Convertir(object valor, Type destino)
    {
        var tipo = Nullable.GetUnderlyingType(destino) ?? destino;
        if (valor is byte[] bytes && tipo == typeof(string)) return Encoding.UTF8.GetString(bytes);
        if (tipo == typeof(string)) return Convert.ToString(valor, CultureInfo.InvariantCulture);
        if (tipo == typeof(bool)) return valor is bool b ? b : Convert.ToInt64(valor, CultureInfo.InvariantCulture) != 0;
        if (tipo == typeof(DateTime)) return valor is DateTime d ? d : DateTime.Parse(Convert.ToString(valor, CultureInfo.InvariantCulture)!, CultureInfo.InvariantCulture);
        return Convert.ChangeType(valor, tipo, CultureInfo.InvariantCulture);
    }

    private static object? ValorSimple(object valor) => valor switch
    {
        DBNull => null,
        byte[] b => Encoding.UTF8.GetString(b),
        DateTime d => d.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
        bool b => b ? 1 : 0,
        decimal m => m.ToString("0.00", CultureInfo.InvariantCulture),
        _ => valor
    };
}
