namespace SistemaFinanciero.Interfaces;

/// <summary>
/// CONTRATO (interfaz) que unifica los servicios criptográficos de la aplicación.
/// El hash de contraseñas (bcrypt), el hash de integridad (SHA-256) y la firma digital
/// (RSA-SHA256) lo implementan, así la lógica de negocio no depende del algoritmo:
/// se puede cambiar por uno más robusto sin tocar el resto del sistema.
/// </summary>
public interface IServicioCriptografico
{
    /// <summary>Transforma los datos (hash o firma) y devuelve el resultado en texto.</summary>
    string Transformar(string datos);

    /// <summary>Comprueba que el resultado corresponde a esos datos.</summary>
    bool Verificar(string datos, string resultado);

    /// <summary>Nombre del algoritmo, para mostrarlo o registrarlo.</summary>
    string Algoritmo();
}
