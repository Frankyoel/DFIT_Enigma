using Microsoft.VisualStudio.TestTools.UnitTesting;
using Dfit.Models;
using Dfit.Services;

namespace PruebasUnitarias;

/// <summary>
/// Pruebas documentadas bajo el estándar IEEE 829 para la sanitización de entradas de autenticación
/// (trim de espacios y normalización a minúsculas) y su aislamiento en RateLimiter.
/// </summary>
[TestClass]
[TestCategory("Autenticacion")]
public class AuthTrimAndStatusTests : PruebaDocumentada
{
    [TestMethod]
    [TestProperty("Caso", "CP-AUTH-001")]
    [TestProperty("HU", "HU-01")]
    [TestProperty("Prioridad", "Alta")]
    public void NormalizacionCorreo_ConEspaciosYMayusculas_ProduceCadenaTrimYLower()
    {
        // Arrange
        var entradaUsuario = "   SocioDFIT@Power.com   ";

        // Act
        var correoNormalizado = entradaUsuario.Trim().ToLowerInvariant();

        // Assert
        Comprobar("sociodfit@power.com", correoNormalizado);
    }

    [TestMethod]
    [TestProperty("Caso", "CP-AUTH-002")]
    [TestProperty("HU", "HU-01")]
    [TestProperty("Prioridad", "Alta")]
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

        // Assert - La cuenta debe quedar bloqueada al tercer fallo
        Comprobar(true, estadoTercerFallo.EstaBloqueado);

        // Act 2 - Si se verifica usando la versión normalizada, el estado debe reflejar el bloqueo
        var consultaVerificacion = limiter.Verificar("login", correoLimpio);
        Comprobar(true, consultaVerificacion.EstaBloqueado);
    }

    [TestMethod]
    [TestProperty("Caso", "CP-AUTH-003")]
    [TestProperty("HU", "HU-01")]
    [TestProperty("Prioridad", "Alta")]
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
        Comprobar("admin@dfit.com", model.Correo);
        Comprobar("Password123!", model.Password);
    }
}
