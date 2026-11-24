using System.Threading.Tasks;

namespace Dfit.Services
{
    /// <summary>
    /// Contrato desacoplado para la validación de tokens de CAPTCHA contra el proveedor externo.
    /// </summary>
    public interface ICaptchaValidatorService
    {
        string SiteKey { get; }
        Task<bool> ValidarTokenAsync(string? token, string? ipCliente = null);
    }
}
