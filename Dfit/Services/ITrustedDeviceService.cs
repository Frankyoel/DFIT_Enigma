using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;

namespace Dfit.Services
{
    /// <summary>
    /// Gestiona la confianza criptográfica de navegadores y dispositivos de usuario
    /// mediante cookies HttpOnly seguras y persistencia hash en Firestore.
    /// </summary>
    public interface ITrustedDeviceService
    {
        Task<bool> EsDispositivoConfiableAsync(HttpContext context);
        Task RegistrarDispositivoConfiableAsync(HttpContext context, string? userId = null);
        Task RenovarAccesoDispositivoAsync(HttpContext context);
        Task RevocarDispositivoActualAsync(HttpContext context);
    }
}
