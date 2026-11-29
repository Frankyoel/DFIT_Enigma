using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Dfit.Services
{
    /// <summary>
    /// Validador de desafíos Cloudflare Turnstile mediante la API oficial siteverify.
    /// </summary>
    public class TurnstileCaptchaValidatorService : ICaptchaValidatorService
    {
        private const string VerifyEndpoint = "https://challenges.cloudflare.com/turnstile/v0/siteverify";
        private readonly HttpClient _httpClient;
        private readonly IWebHostEnvironment _env;
        private readonly ILogger<TurnstileCaptchaValidatorService> _logger;
        private readonly string _siteKey;
        private readonly string _secretKey;

        public string SiteKey => _siteKey;

        public TurnstileCaptchaValidatorService(
            HttpClient httpClient,
            IWebHostEnvironment env,
            ILogger<TurnstileCaptchaValidatorService> logger)
        {
            _httpClient = httpClient;
            _env = env;
            _logger = logger;

            // Claves configuradas por variables de entorno (.env o Render)
            _siteKey = Environment.GetEnvironmentVariable("TURNSTILE_SITE_KEY") ?? string.Empty;
            _secretKey = Environment.GetEnvironmentVariable("TURNSTILE_SECRET_KEY") ?? string.Empty;
        }

        public async Task<bool> ValidarTokenAsync(string? token, string? ipCliente = null)
        {
            // 1. Bypass exclusivo para entornos de desarrollo local y pruebas automatizadas
            if (_env.IsDevelopment())
            {
                var bypassDev = Environment.GetEnvironmentVariable("CAPTCHA_BYPASS_DEV");
                if (string.Equals(bypassDev, "true", StringComparison.OrdinalIgnoreCase))
                {
                    _logger.LogInformation("[Turnstile] Bypass de desarrollo activo (CAPTCHA_BYPASS_DEV=true). Aprobando token.");
                    return true;
                }

                // Clave dummy oficial de pruebas o ausencia de configuración local en desarrollo
                if (token == "dummy-test-token" || token == "1x00000000000000000000AA")
                {
                    _logger.LogInformation("[Turnstile] Token dummy de testing detectado en ambiente de desarrollo.");
                    return true;
                }

                if (string.IsNullOrWhiteSpace(_secretKey))
                {
                    _logger.LogWarning("[Turnstile] Advertencia: TURNSTILE_SECRET_KEY no configurada en desarrollo. Aprobando por fallback local.");
                    return true;
                }
            }

            // 2. Validación estricta en producción
            if (string.IsNullOrWhiteSpace(token))
            {
                _logger.LogWarning("[Turnstile] Token de verificación vacío o no enviado.");
                return false;
            }

            if (string.IsNullOrWhiteSpace(_secretKey))
            {
                _logger.LogError("[Turnstile] ERROR CRÍTICO: TURNSTILE_SECRET_KEY no está configurada en el servidor.");
                return false;
            }

            try
            {
                var postParams = new List<KeyValuePair<string, string>>
                {
                    new("secret", _secretKey),
                    new("response", token.Trim())
                };

                if (!string.IsNullOrWhiteSpace(ipCliente))
                {
                    postParams.Add(new("remoteip", ipCliente.Trim()));
                }

                using var requestContent = new FormUrlEncodedContent(postParams);
                var response = await _httpClient.PostAsync(VerifyEndpoint, requestContent);

                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogError("[Turnstile] Error HTTP {StatusCode} al contactar Cloudflare Turnstile API.", response.StatusCode);
                    return false;
                }

                var responseBody = await response.Content.ReadAsStringAsync();
                var result = JsonSerializer.Deserialize<TurnstileVerifyResponse>(responseBody);

                if (result == null || !result.Success)
                {
                    _logger.LogWarning("[Turnstile] Verificación rechazada por Cloudflare. Errores: {Errors}",
                        result?.ErrorCodes != null ? string.Join(", ", result.ErrorCodes) : "Respuesta nula");
                    return false;
                }

                _logger.LogInformation("[Turnstile] Verificación exitosa para hostname: {Hostname}", result.Hostname);
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[Turnstile] Excepción al validar token contra Cloudflare API.");
                return false;
            }
        }

        private sealed class TurnstileVerifyResponse
        {
            [JsonPropertyName("success")]
            public bool Success { get; set; }

            [JsonPropertyName("error-codes")]
            public List<string>? ErrorCodes { get; set; }

            [JsonPropertyName("challenge_ts")]
            public string? ChallengeTs { get; set; }

            [JsonPropertyName("hostname")]
            public string? Hostname { get; set; }
        }
    }
}
