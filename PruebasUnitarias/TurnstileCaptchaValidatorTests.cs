using System;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Dfit.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace PruebasUnitarias
{
    [TestClass]
    [TestCategory("SeguridadCaptcha")]
    public class TurnstileCaptchaValidatorTests : PruebaDocumentada
    {
        private sealed class DummyWebEnvironment : IWebHostEnvironment
        {
            public string EnvironmentName { get; set; } = "Development";
            public string ApplicationName { get; set; } = "Dfit";
            public string WebRootPath { get; set; } = string.Empty;
            public IFileProvider WebRootFileProvider { get; set; } = null!;
            public string ContentRootPath { get; set; } = string.Empty;
            public IFileProvider ContentRootFileProvider { get; set; } = null!;
        }

        private sealed class MockHttpMessageHandler : HttpMessageHandler
        {
            private readonly Func<HttpRequestMessage, HttpResponseMessage> _handler;

            public MockHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> handler)
            {
                _handler = handler;
            }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                return Task.FromResult(_handler(request));
            }
        }

        [TestMethod]
        [TestProperty("Caso", "CP-CAPTCHA-001")]

        [TestProperty("HU", "HU-01")]

        [TestProperty("Prioridad", "Alta")]
        public async Task ValidarToken_TokenNuloEnProduccion_RetornaFalse()
        {
            var env = new DummyWebEnvironment { EnvironmentName = "Production" };
            var handler = new MockHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK));
            var client = new HttpClient(handler);
            var service = new TurnstileCaptchaValidatorService(client, env, NullLogger<TurnstileCaptchaValidatorService>.Instance);

            var resultado = await service.ValidarTokenAsync(null);

            Comprobar(false, resultado);
        }

        [TestMethod]
        [TestProperty("Caso", "CP-CAPTCHA-002")]

        [TestProperty("HU", "HU-01")]

        [TestProperty("Prioridad", "Alta")]
        public async Task ValidarToken_TokenVacioEnProduccion_RetornaFalse()
        {
            var env = new DummyWebEnvironment { EnvironmentName = "Production" };
            var handler = new MockHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK));
            var client = new HttpClient(handler);
            var service = new TurnstileCaptchaValidatorService(client, env, NullLogger<TurnstileCaptchaValidatorService>.Instance);

            var resultado = await service.ValidarTokenAsync("   ");

            Comprobar(false, resultado);
        }

        [TestMethod]
        [TestProperty("Caso", "CP-CAPTCHA-003")]

        [TestProperty("HU", "HU-01")]

        [TestProperty("Prioridad", "Alta")]
        public async Task ValidarToken_BypassDevHabilitadoEnDesarrollo_RetornaTrue()
        {
            var variablePrevia = Environment.GetEnvironmentVariable("CAPTCHA_BYPASS_DEV");
            try
            {
                Environment.SetEnvironmentVariable("CAPTCHA_BYPASS_DEV", "true");
                var env = new DummyWebEnvironment { EnvironmentName = "Development" };
                var handler = new MockHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError));
                var client = new HttpClient(handler);
                var service = new TurnstileCaptchaValidatorService(client, env, NullLogger<TurnstileCaptchaValidatorService>.Instance);

                var resultado = await service.ValidarTokenAsync("token-cualquiera");

                Comprobar(true, resultado);
            }
            finally
            {
                Environment.SetEnvironmentVariable("CAPTCHA_BYPASS_DEV", variablePrevia);
            }
        }

        [TestMethod]
        [TestProperty("Caso", "CP-CAPTCHA-004")]

        [TestProperty("HU", "HU-01")]

        [TestProperty("Prioridad", "Alta")]
        public async Task ValidarToken_TokenDummyOficialEnDesarrollo_RetornaTrue()
        {
            var env = new DummyWebEnvironment { EnvironmentName = "Development" };
            var handler = new MockHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.BadRequest));
            var client = new HttpClient(handler);
            var service = new TurnstileCaptchaValidatorService(client, env, NullLogger<TurnstileCaptchaValidatorService>.Instance);

            var resultadoDummy = await service.ValidarTokenAsync("dummy-test-token");
            var resultadoAlwaysPass = await service.ValidarTokenAsync("1x00000000000000000000AA");

            Comprobar(true, resultadoDummy);
            Comprobar(true, resultadoAlwaysPass);
        }

        [TestMethod]
        [TestProperty("Caso", "CP-CAPTCHA-005")]

        [TestProperty("HU", "HU-01")]

        [TestProperty("Prioridad", "Alta")]
        public async Task ValidarToken_RespuestaExitosaCloudflare_RetornaTrue()
        {
            var env = new DummyWebEnvironment { EnvironmentName = "Production" };
            var jsonRespuesta = "{\"success\": true, \"hostname\": \"dfitpower.com\"}";
            var handler = new MockHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(jsonRespuesta, Encoding.UTF8, "application/json")
            });
            var client = new HttpClient(handler);

            var variablePrevia = Environment.GetEnvironmentVariable("TURNSTILE_SECRET_KEY");
            try
            {
                Environment.SetEnvironmentVariable("TURNSTILE_SECRET_KEY", "secret-test-key");
                var service = new TurnstileCaptchaValidatorService(client, env, NullLogger<TurnstileCaptchaValidatorService>.Instance);

                var resultado = await service.ValidarTokenAsync("valid-turnstile-token", "190.235.10.20");

                Comprobar(true, resultado);
            }
            finally
            {
                Environment.SetEnvironmentVariable("TURNSTILE_SECRET_KEY", variablePrevia);
            }
        }

        [TestMethod]
        [TestProperty("Caso", "CP-CAPTCHA-006")]

        [TestProperty("HU", "HU-01")]

        [TestProperty("Prioridad", "Alta")]
        public async Task ValidarToken_RespuestaFallidaCloudflare_RetornaFalse()
        {
            var env = new DummyWebEnvironment { EnvironmentName = "Production" };
            var jsonRespuesta = "{\"success\": false, \"error-codes\": [\"invalid-input-response\"]}";
            var handler = new MockHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(jsonRespuesta, Encoding.UTF8, "application/json")
            });
            var client = new HttpClient(handler);

            var variablePrevia = Environment.GetEnvironmentVariable("TURNSTILE_SECRET_KEY");
            try
            {
                Environment.SetEnvironmentVariable("TURNSTILE_SECRET_KEY", "secret-test-key");
                var service = new TurnstileCaptchaValidatorService(client, env, NullLogger<TurnstileCaptchaValidatorService>.Instance);

                var resultado = await service.ValidarTokenAsync("token-invalido");

                Comprobar(false, resultado);
            }
            finally
            {
                Environment.SetEnvironmentVariable("TURNSTILE_SECRET_KEY", variablePrevia);
            }
        }
    }
}
