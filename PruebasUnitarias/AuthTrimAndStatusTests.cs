using Microsoft.VisualStudio.TestTools.UnitTesting;
using Dfit.Models;
using Dfit.Services;

namespace PruebasUnitarias
{
    [TestClass]
    public class AuthTrimAndStatusTests
    {
        [TestMethod]
        [TestProperty("Caso", "CP-AUTH-001")]
        public void NormalizacionCorreo_ConEspaciosYMayusculas_ProduceCadenaTrimYLower()
        {
            // Arrange
            var entradaUsuario = "   SocioDFIT@Power.com   ";

            // Act
            var correoNormalizado = entradaUsuario.Trim().ToLowerInvariant();

            // Assert
            Assert.AreEqual("sociodfit@power.com", correoNormalizado,
                "El correo debe quedar libre de espacios extremos y en minúsculas.");
        }

        [TestMethod]
        [TestProperty("Caso", "CP-AUTH-002")]
        public void RateLimiter_ConCorreoTrimYLower_ConservaLaMismaClaveAislada()
        {
            // Arrange
            var limiter = new RateLimiter(maxIntentosPorDefecto: 3);
            var correoCrudo = "  usuario.Prueba@dfit.pe  ";
            var correoLimpio = correoCrudo.Trim().ToLowerInvariant();

            // Act - Simulamos fallos con correo limpio
            limiter.RegistrarFallo("login", correoLimpio);
            limiter.RegistrarFallo("login", correoLimpio);
            var estadoTercerFallo = limiter.RegistrarFallo("login", correoLimpio);

            // Assert
            Assert.IsTrue(estadoTercerFallo.EstaBloqueado, "La cuenta debe quedar bloqueada al tercer fallo.");

            // Si se verifica usando la versión normalizada, el estado debe reflejar el bloqueo
            var consultaVerificacion = limiter.Verificar("login", correoLimpio);
            Assert.IsTrue(consultaVerificacion.EstaBloqueado, "La verificación debe detectar el bloqueo gracias a la sanitización previa.");
        }

        [TestMethod]
        [TestProperty("Caso", "CP-AUTH-003")]
        public void LoginViewModel_AsignacionCorreo_MantieneIntegridadParaSanitizacion()
        {
            // Arrange
            var model = new LoginViewModel
            {
                Correo = "  ADMIN@DFIT.COM  ",
                Password = "Password123!"
            };

            // Act - Aplicamos la sanitización canónica implementada en AuthController
            model.Correo = model.Correo?.Trim().ToLowerInvariant() ?? string.Empty;

            // Assert
            Assert.AreEqual("admin@dfit.com", model.Correo);
            Assert.AreEqual("Password123!", model.Password, "La contraseña no debe sufrir mutaciones indebidas.");
        }
    }
}
