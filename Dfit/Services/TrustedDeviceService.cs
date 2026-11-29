using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Dfit.Models;
using Dfit.Utils;
using Google.Cloud.Firestore;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Dfit.Services
{
    public class TrustedDeviceService : ITrustedDeviceService
    {
        public const string CookieName = "DFIT_TRUSTED_DEVICE";
        public const int DiasVigencia = 60;
        private const string ColeccionFirestore = "DispositivosConfiables";

        private readonly FirestoreDb _db;
        private readonly IWebHostEnvironment _env;
        private readonly ILogger<TrustedDeviceService> _logger;

        public TrustedDeviceService(
            FirestoreDb db,
            IWebHostEnvironment env,
            ILogger<TrustedDeviceService> logger)
        {
            _db = db;
            _env = env;
            _logger = logger;
        }

        public async Task<bool> EsDispositivoConfiableAsync(HttpContext context)
        {
            if (context == null) return false;

            if (!context.Request.Cookies.TryGetValue(CookieName, out var cookieVal) || string.IsNullOrWhiteSpace(cookieVal))
            {
                return false;
            }

            var partes = cookieVal.Split('.', 2);
            if (partes.Length != 2)
            {
                _logger.LogWarning("[TrustedDevice] Cookie con formato inválido.");
                return false;
            }

            var deviceId = partes[0].Trim();
            var rawToken = partes[1].Trim();

            if (string.IsNullOrEmpty(deviceId) || string.IsNullOrEmpty(rawToken))
            {
                return false;
            }

            try
            {
                // Consulta óptima directa por ID de documento sin queries ni índices compuestos
                var docRef = _db.Collection(ColeccionFirestore).Document(deviceId);
                var snapshot = await docRef.GetSnapshotAsync();

                if (!snapshot.Exists)
                {
                    _logger.LogInformation("[TrustedDevice] Dispositivo {DeviceId} no registrado en Firestore.", deviceId);
                    return false;
                }

                var data = snapshot.ConvertTo<DispositivoConfiable>();

                if (data.Revocado)
                {
                    _logger.LogWarning("[TrustedDevice] Dispositivo {DeviceId} ha sido revocado.", deviceId);
                    return false;
                }

                if (data.FechaExpiracionUtc <= DateTime.UtcNow)
                {
                    _logger.LogInformation("[TrustedDevice] Dispositivo {DeviceId} ha expirado.", deviceId);
                    return false;
                }

                var hashCalculado = CalcularSha256(rawToken);
                var hashValido = CryptographicOperations.FixedTimeEquals(
                    Encoding.UTF8.GetBytes(data.TokenHash.ToLowerInvariant()),
                    Encoding.UTF8.GetBytes(hashCalculado.ToLowerInvariant())
                );

                if (!hashValido)
                {
                    _logger.LogWarning("[TrustedDevice] Hash de token no coincide para dispositivo {DeviceId}.", deviceId);
                    return false;
                }

                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[TrustedDevice] Error al verificar dispositivo {DeviceId}.", deviceId);
                return false;
            }
        }

        public async Task RegistrarDispositivoConfiableAsync(HttpContext context, string? userId = null)
        {
            if (context == null) return;

            var deviceId = Guid.NewGuid().ToString("N");
            var tokenBytes = RandomNumberGenerator.GetBytes(32);
            var rawToken = Convert.ToHexString(tokenBytes).ToLowerInvariant();
            var tokenHash = CalcularSha256(rawToken);

            var ip = IpHelper.ObtenerIpCliente(context);
            var userAgent = context.Request.Headers.UserAgent.ToString();
            var ahora = DateTime.UtcNow;
            var expira = ahora.AddDays(DiasVigencia);

            var dispositivo = new DispositivoConfiable
            {
                Id = deviceId,
                TokenHash = tokenHash,
                UltimoUserId = userId,
                UltimaIp = ip,
                UserAgent = userAgent,
                FechaCreacionUtc = ahora,
                FechaExpiracionUtc = expira,
                UltimoAccesoUtc = ahora,
                Revocado = false
            };

            try
            {
                // Guardar en Firestore colección DispositivosConfiables con ID = deviceId
                await _db.Collection(ColeccionFirestore).Document(deviceId).SetAsync(dispositivo);

                EmitirCookie(context, deviceId, rawToken, expira);
                _logger.LogInformation("[TrustedDevice] Dispositivo {DeviceId} registrado con éxito (vigencia {Dias} días).", deviceId, DiasVigencia);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[TrustedDevice] Error al registrar dispositivo confiable {DeviceId}.", deviceId);
            }
        }

        public async Task RenovarAccesoDispositivoAsync(HttpContext context)
        {
            if (context == null) return;

            if (!context.Request.Cookies.TryGetValue(CookieName, out var cookieVal) || string.IsNullOrWhiteSpace(cookieVal))
            {
                return;
            }

            var partes = cookieVal.Split('.', 2);
            if (partes.Length != 2) return;

            var deviceId = partes[0].Trim();
            var rawToken = partes[1].Trim();

            try
            {
                var ahora = DateTime.UtcNow;
                var nuevaExpiracion = ahora.AddDays(DiasVigencia);
                var ip = IpHelper.ObtenerIpCliente(context);

                var docRef = _db.Collection(ColeccionFirestore).Document(deviceId);
                await docRef.UpdateAsync(new Dictionary<string, object>
                {
                    { nameof(DispositivoConfiable.UltimoAccesoUtc), ahora },
                    { nameof(DispositivoConfiable.FechaExpiracionUtc), nuevaExpiracion },
                    { nameof(DispositivoConfiable.UltimaIp), ip }
                });

                EmitirCookie(context, deviceId, rawToken, nuevaExpiracion);
                _logger.LogInformation("[TrustedDevice] Renovada vigencia (Sliding Expiration) de dispositivo {DeviceId}.", deviceId);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "[TrustedDevice] No se pudo renovar dispositivo {DeviceId}.", deviceId);
            }
        }

        public async Task RevocarDispositivoActualAsync(HttpContext context)
        {
            if (context == null) return;

            if (context.Request.Cookies.TryGetValue(CookieName, out var cookieVal) && !string.IsNullOrWhiteSpace(cookieVal))
            {
                var partes = cookieVal.Split('.', 2);
                if (partes.Length == 2)
                {
                    var deviceId = partes[0].Trim();
                    try
                    {
                        var docRef = _db.Collection(ColeccionFirestore).Document(deviceId);
                        await docRef.UpdateAsync(nameof(DispositivoConfiable.Revocado), true);
                        _logger.LogInformation("[TrustedDevice] Dispositivo {DeviceId} revocado.", deviceId);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "[TrustedDevice] Error al marcar como revocado dispositivo {DeviceId}.", deviceId);
                    }
                }
            }

            // Eliminar cookie del cliente
            context.Response.Cookies.Delete(CookieName);
        }

        private void EmitirCookie(HttpContext context, string deviceId, string rawToken, DateTime expiracionUtc)
        {
            var cookieOptions = new CookieOptions
            {
                HttpOnly = true,
                Secure = _env.IsDevelopment() ? context.Request.IsHttps : true,
                SameSite = SameSiteMode.Lax,
                Expires = new DateTimeOffset(expiracionUtc)
            };

            context.Response.Cookies.Append(CookieName, $"{deviceId}.{rawToken}", cookieOptions);
        }

        private static string CalcularSha256(string entrada)
        {
            var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(entrada));
            return Convert.ToHexString(bytes).ToLowerInvariant();
        }
    }
}
