using System.Text.Json.Nodes;
using SistemaFinanciero.Core;
using SistemaFinanciero.Entidades;
using SistemaFinanciero.Interfaces;
using SistemaFinanciero.Modelos;
using SistemaFinanciero.Seguridad;

namespace SistemaFinanciero.Servicios;

/// <summary>
/// CAPA DE NEGOCIO: cierre del período y firma digital del Gerente Financiero.
///  - Autorizar: arma el JSON de cada informe, calcula su huella SHA-256 y lo firma con RSA.
///  - Verificar: vuelve a armar el JSON con los datos actuales y comprueba la firma;
///    si algún dato cambió, el informe queda en "Falta por permiso".
/// </summary>
public sealed class CierreServicio
{
    public const string SinAutorizar = "SIN_AUTORIZAR";
    public const string Valido = "VALIDO";
    public const string Alterado = "ALTERADO";
    public const string Declaracion = "Declaro que he revisado los informes del período y que la información presentada es veraz y completa.";

    private readonly PeriodoModelo _periodos = new();
    private readonly CierreModelo _cierres = new();
    private readonly UsuarioModelo _usuarios = new();
    private readonly InformeServicio _informes = new();
    private readonly GestorCertificados _certificados = new();
    private readonly IServicioCriptografico _hashContrasenas = new ServicioHashContrasena();
    private readonly IServicioCriptografico _hashIntegridad = new ServicioHashIntegridad();

    public static string RolAutorizador() => Configuracion.Texto("Firma:RolAutorizador", "Gerente Financiero");

    public bool PuedeAutorizar() => Auth.Puede("cierre", "crear") && Auth.TieneRol(RolAutorizador());

    public List<Periodo> ListarPeriodos()
    {
        var periodos = _periodos.Listar();
        foreach (var p in periodos)
        {
            var verificacion = Verificar(p);
            p.Integridad = verificacion.Estado;
            p.CierreVigente = verificacion.Cierre;
        }
        return periodos;
    }

    public Periodo Periodo(int id) => _periodos.BuscarPorId(id) ?? throw new NoEncontradoException("El período no existe.");

    public int CrearPeriodo(Entrada e)
    {
        var d = new Dictionary<string, object?>
        {
            ["nombre"] = Validador.Texto(e["nombre"], 60),
            ["fecha_inicio"] = Validador.Texto(e["fecha_inicio"], 10),
            ["fecha_fin"] = Validador.Texto(e["fecha_fin"], 10)
        };
        var v = new Validador(d)
            .Regla("nombre", "requerido|min:3|max:60", "Nombre del período")
            .Regla("fecha_inicio", "requerido|fecha", "Fecha de inicio")
            .Regla("fecha_fin", "requerido|fecha|fecha_desde:fecha_inicio", "Fecha de fin");
        if (v.Validar() && _periodos.HaySolapamiento((string)d["fecha_inicio"]!, (string)d["fecha_fin"]!))
        {
            v.AgregarError("fecha_inicio", "Las fechas se cruzan con otro período existente.");
        }
        v.ValidarOFallar();
        return Conexion.Transaccion(() =>
        {
            var id = _periodos.Crear((string)d["nombre"]!, (string)d["fecha_inicio"]!, (string)d["fecha_fin"]!, Auth.Id!.Value);
            Auditoria.Registrar("periodos", id, Auditoria.Insertar, null, new Dictionary<string, object?>(d) { ["estado"] = "ABIERTO" });
            return id;
        });
    }

    public ResumenCierre Resumen(Periodo periodo)
    {
        var diario = _informes.Diario(periodo);
        return new ResumenCierre
        {
            Registrados = diario.Registrados,
            Anulados = diario.Anulados,
            TotalMovimiento = diario.TotalDebe,
            Resultados = _informes.Resultados(periodo),
            Balance = _informes.Balance(periodo)
        };
    }

    /// <summary>El Gerente Financiero autoriza el período: se firman digitalmente los tres informes.</summary>
    public void Autorizar(int periodoId, string contrasena, string aceptaDeclaracion)
    {
        if (!PuedeAutorizar())
        {
            throw new AccesoDenegadoException($"Solo un usuario con el rol {RolAutorizador()} puede autorizar el cierre.");
        }
        var periodo = Periodo(periodoId);
        var v = new Validador(new Dictionary<string, object?> { ["contrasena"] = contrasena ?? "", ["declaracion"] = aceptaDeclaracion })
            .Regla("contrasena", "requerido", "Contraseña")
            .Regla("declaracion", "aceptado", "la declaración de veracidad");
        if (!string.IsNullOrEmpty(contrasena))
        {
            var usuarioActual = _usuarios.BuscarPorId(Auth.Id!.Value);
            if (usuarioActual == null || !_hashContrasenas.Verificar(contrasena, usuarioActual.PasswordHash))
            {
                Auditoria.Registrar("periodos", periodoId, Auditoria.LoginFallido, null,
                    new Dictionary<string, object?> { ["motivo"] = "Contraseña incorrecta al autorizar cierre" });
                v.AgregarError("contrasena", "La contraseña no es correcta.");
            }
        }
        v.ValidarOFallar();

        var resumen = Resumen(periodo);
        if (resumen.Registrados == 0)
        {
            throw new ReglaNegocioException("El período no tiene transacciones registradas; no hay nada que autorizar.");
        }
        if (!resumen.Balance.Cuadra)
        {
            throw new ReglaNegocioException("No se puede autorizar: el Balance General no cuadra (Activo ≠ Pasivo + Patrimonio).");
        }
        if (Verificar(periodo).Estado == Valido)
        {
            throw new ReglaNegocioException("Este período ya está autorizado y sus datos no han cambiado desde la firma.");
        }

        var usuario = _usuarios.BuscarPorId(Auth.Id!.Value)!;
        var certificado = _certificados.DeUsuario(usuario);
        IServicioCriptografico firmador = new ServicioFirmaDigital(certificado.CertificadoPem, certificado.LlavePem, certificado.Frase);

        Conexion.Transaccion(() =>
        {
            _cierres.MarcarReemplazados(periodo.Id);
            var cierreId = _cierres.Crear(periodo.Id, Auth.Id!.Value, certificado.Id, Declaracion, Contexto.Ip);
            var hashes = new Dictionary<string, object?>();
            foreach (var (informe, _) in InformeServicio.Informes)
            {
                var json = _informes.DatosParaFirma(informe, periodo);
                var hash = _hashIntegridad.Transformar(json);
                var firma = firmador.Transformar(json);
                _cierres.InsertarFirma(cierreId, informe, hash, firma, json);
                hashes[informe] = hash;
            }
            _periodos.CambiarEstado(periodo.Id, "AUTORIZADO");
            Auditoria.Registrar("cierres", cierreId, Auditoria.Autorizar,
                new Dictionary<string, object?> { ["estado_periodo"] = periodo.Estado },
                new Dictionary<string, object?>
                {
                    ["periodo"] = periodo.Nombre,
                    ["algoritmo"] = firmador.Algoritmo(),
                    ["certificado"] = certificado.Huella,
                    ["hashes"] = hashes,
                    ["declaracion"] = Declaracion
                });
        });
    }

    /// <summary>Verifica las tres firmas con los datos ACTUALES del período.</summary>
    public Verificacion Verificar(Periodo periodo, bool conCambios = false)
    {
        var cierre = _cierres.Vigente(periodo.Id);
        if (cierre == null)
        {
            return new Verificacion { Estado = SinAutorizar };
        }
        IServicioCriptografico verificador = new ServicioFirmaDigital(cierre.CertificadoPem);
        var firmas = _cierres.Firmas(cierre.Id);
        var resultado = new Dictionary<string, VerificacionInforme>();
        var todosValidos = true;
        foreach (var (informe, _) in InformeServicio.Informes)
        {
            var firma = firmas.GetValueOrDefault(informe);
            var actual = _informes.DatosParaFirma(informe, periodo);
            var valido = firma != null
                         && verificador.Verificar(actual, firma.Firma)
                         && _hashIntegridad.Verificar(firma.DatosJson, firma.HashSha256);
            resultado[informe] = new VerificacionInforme
            {
                Valido = valido,
                HashFirmado = firma?.HashSha256,
                HashActual = _hashIntegridad.Transformar(actual),
                Firma = firma?.Firma,
                Cambios = !valido && conCambios && firma != null ? Diferencias(firma.DatosJson, actual) : new()
            };
            todosValidos = todosValidos && valido;
        }
        return new Verificacion { Estado = todosValidos ? Valido : Alterado, Cierre = cierre, Informes = resultado };
    }

    public VerificacionUnInforme VerificarInforme(Periodo periodo, string informe)
    {
        var v = Verificar(periodo);
        if (v.Estado == SinAutorizar)
        {
            return new VerificacionUnInforme { Estado = SinAutorizar };
        }
        var detalle = v.Informes[informe];
        return new VerificacionUnInforme { Estado = detalle.Valido ? Valido : Alterado, Cierre = v.Cierre, Detalle = detalle };
    }

    public List<Cierre> Historial(int periodoId) => _cierres.Historial(periodoId);

    public CertificadoFirma CertificadoParaPdf(Cierre cierre) => _certificados.DeUsuario(_usuarios.BuscarPorId(cierre.AutorizadoPor)!);

    public CertificadoFirma CertificadoSistema() => _certificados.DelSistema();

    /// <summary>Compara el JSON firmado con el actual y devuelve los datos distintos.</summary>
    private static List<CambioFirma> Diferencias(string firmadoJson, string actualJson, int limite = 40)
    {
        var antes = Aplanar(JsonNode.Parse(firmadoJson));
        var despues = Aplanar(JsonNode.Parse(actualJson));
        var cambios = new List<CambioFirma>();
        foreach (var ruta in antes.Keys.Concat(despues.Keys).Distinct())
        {
            var a = antes.GetValueOrDefault(ruta);
            var b = despues.GetValueOrDefault(ruta);
            if (a == b) continue;
            cambios.Add(new CambioFirma(ruta, a, b));
            if (cambios.Count >= limite) break;
        }
        return cambios;
    }

    private static Dictionary<string, string?> Aplanar(JsonNode? nodo, string prefijo = "")
    {
        var plano = new Dictionary<string, string?>();
        IEnumerable<(string, JsonNode?)> hijos = nodo switch
        {
            JsonObject o => o.Select(p => (p.Key, p.Value)),
            JsonArray a => a.Select((v, i) => (i.ToString(), v)),
            _ => Array.Empty<(string, JsonNode?)>()
        };
        foreach (var (clave, valor) in hijos)
        {
            var ruta = prefijo == "" ? clave : $"{prefijo} › {clave}";
            if (valor is JsonObject or JsonArray)
            {
                foreach (var (k, v) in Aplanar(valor, ruta)) plano.TryAdd(k, v);
            }
            else
            {
                plano[ruta] = valor?.ToString();
            }
        }
        return plano;
    }
}
