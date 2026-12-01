using SistemaFinanciero.Entidades;

namespace SistemaFinanciero.ModelosVista;

// Datos que cada controlador le pasa a su vista (página).

public sealed record UsuariosIndexVM(List<Usuario> Usuarios, string Buscar, string Estado);
public sealed record UsuarioVerVM(Usuario Usuario, Dictionary<string, long> Conteo, List<RegistroAuditoria> Recientes);
public sealed record UsuarioFormVM(Usuario? Usuario, List<Rol> Roles);

public sealed record RolFormVM(Rol? Rol, List<Modulo> Modulos);

public sealed record CuentasIndexVM(List<Cuenta> Cuentas, List<ClaseCuenta> Clases, string Buscar, string Clase, string Estado);
public sealed record CuentaFormVM(Cuenta? Cuenta, List<ClaseCuenta> Clases, List<Cuenta> Grupos, List<RegistroAuditoria> Historial);

public sealed record AsientoFormVM(Asiento? Asiento, List<Cuenta> Cuentas);
public sealed record AsientoVerVM(Asiento Asiento, List<RegistroAuditoria> Historial);

public sealed record InformesVM(List<Periodo> Periodos, Periodo? Periodo, DiarioGeneral? Diario,
                                EstadoResultados? Resultados, BalanceGeneral? Balance, Verificacion? Integridad);

public sealed record CierreIndexVM(List<Periodo> Periodos, bool PuedeAutorizar, string RolAutorizador);
public sealed record CierreDetalleVM(Periodo Periodo, Verificacion Verificacion, List<Cierre> Historial, ResumenCierre Resumen, bool PuedeAutorizar);
public sealed record CierreAutorizarVM(Periodo Periodo, ResumenCierre Resumen, Verificacion Verificacion, bool PuedeAutorizar,
                                       string RolAutorizador, string Declaracion);

public sealed record ErrorVM(int Codigo, string Titulo, string Mensaje, string? Referencia, string? Detalle);
