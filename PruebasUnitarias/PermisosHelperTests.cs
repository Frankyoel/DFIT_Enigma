using System.Security.Claims;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Dfit.Utils;

namespace PruebasUnitarias;

/// <summary>
/// Pruebas documentadas bajo el estándar IEEE 829 para los métodos de extensión de
/// autorización y validación de roles en PermisosHelper (RBAC).
/// </summary>
[TestClass]
[TestCategory("Permisos")]
public class PermisosHelperTests : PruebaDocumentada
{
    [TestMethod]
    [TestProperty("Caso", "CP-PERM-001")]
    [TestProperty("HU", "HU-01")]
    [TestProperty("Prioridad", "Alta")]
    public void EsAdmin_UsuarioConRolAdmin_RetornaTrue()
    {
        // Arrange
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, "admin-123"),
            new Claim(ClaimTypes.Role, "Admin")
        };
        var identity = new ClaimsIdentity(claims, "TestAuth");
        var principal = new ClaimsPrincipal(identity);

        // Act
        var resultado = principal.EsAdmin();

        // Assert
        Comprobar(true, resultado);
    }

    [TestMethod]
    [TestProperty("Caso", "CP-PERM-002")]
    [TestProperty("HU", "HU-01")]
    [TestProperty("Prioridad", "Alta")]
    public void EsAdmin_UsuarioConRolSocio_RetornaFalse()
    {
        // Arrange
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, "socio-123"),
            new Claim(ClaimTypes.Role, "Usuario")
        };
        var identity = new ClaimsIdentity(claims, "TestAuth");
        var principal = new ClaimsPrincipal(identity);

        // Act
        var resultado = principal.EsAdmin();

        // Assert
        Comprobar(false, resultado);
    }

    [TestMethod]
    [TestProperty("Caso", "CP-PERM-003")]
    [TestProperty("HU", "HU-01")]
    [TestProperty("Prioridad", "Alta")]
    public void EsAdminOPropietario_AdminAccediendoAOtroUsuario_RetornaTrue()
    {
        // Arrange
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, "admin-001"),
            new Claim(ClaimTypes.Role, "Admin")
        };
        var identity = new ClaimsIdentity(claims, "TestAuth");
        var principal = new ClaimsPrincipal(identity);

        // Act
        var resultado = principal.EsAdminOPropietario("socio-456");

        // Assert
        Comprobar(true, resultado);
    }

    [TestMethod]
    [TestProperty("Caso", "CP-PERM-004")]
    [TestProperty("HU", "HU-01")]
    [TestProperty("Prioridad", "Alta")]
    public void EsAdminOPropietario_SocioAccediendoASuPropioRecurso_RetornaTrue()
    {
        // Arrange
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, "socio-123"),
            new Claim(ClaimTypes.Role, "Usuario")
        };
        var identity = new ClaimsIdentity(claims, "TestAuth");
        var principal = new ClaimsPrincipal(identity);

        // Act
        var resultado = principal.EsAdminOPropietario("socio-123");

        // Assert
        Comprobar(true, resultado);
    }

    [TestMethod]
    [TestProperty("Caso", "CP-PERM-005")]
    [TestProperty("HU", "HU-01")]
    [TestProperty("Prioridad", "Alta")]
    public void EsAdminOPropietario_SocioIntentandoAccederARecursoAjeno_RetornaFalse()
    {
        // Arrange
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, "socio-123"),
            new Claim(ClaimTypes.Role, "Usuario")
        };
        var identity = new ClaimsIdentity(claims, "TestAuth");
        var principal = new ClaimsPrincipal(identity);

        // Act
        var resultado = principal.EsAdminOPropietario("socio-999");

        // Assert
        Comprobar(false, resultado);
    }

    [TestMethod]
    [TestProperty("Caso", "CP-PERM-006")]
    [TestProperty("HU", "HU-01")]
    [TestProperty("Prioridad", "Media")]
    public void EsAdminOPropietario_UsuarioNulo_RetornaFalse()
    {
        // Arrange
        ClaimsPrincipal? principal = null;

        // Act
        var resultado = principal.EsAdminOPropietario("socio-123");

        // Assert
        Comprobar(false, resultado);
    }

    [TestMethod]
    [TestProperty("Caso", "CP-PERM-007")]
    [TestProperty("HU", "HU-01")]
    [TestProperty("Prioridad", "Alta")]
    public void ObtenerUsuarioId_RetornaIdentificadorCorrecto()
    {
        // Arrange
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, "usuario-abc")
        };
        var identity = new ClaimsIdentity(claims, "TestAuth");
        var principal = new ClaimsPrincipal(identity);

        // Act
        var id = principal.ObtenerUsuarioId();

        // Assert
        Comprobar("usuario-abc", id);
    }

    [TestMethod]
    [TestProperty("Caso", "CP-PERM-008")]
    [TestProperty("HU", "HU-01")]
    [TestProperty("Prioridad", "Alta")]
    public void EsRecepcionista_UsuarioConRolRecepcionista_RetornaTrue()
    {
        // Arrange
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, "recep-01"),
            new Claim(ClaimTypes.Role, "Recepcionista")
        };
        var identity = new ClaimsIdentity(claims, "TestAuth");
        var principal = new ClaimsPrincipal(identity);

        // Act
        var resultado = principal.EsRecepcionista();

        // Assert
        Comprobar(true, resultado);
    }

    [TestMethod]
    [TestProperty("Caso", "CP-PERM-009")]
    [TestProperty("HU", "HU-01")]
    [TestProperty("Prioridad", "Alta")]
    public void EsRecepcionista_UsuarioConRolAdmin_RetornaFalse()
    {
        // Arrange
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, "admin-01"),
            new Claim(ClaimTypes.Role, "Admin")
        };
        var identity = new ClaimsIdentity(claims, "TestAuth");
        var principal = new ClaimsPrincipal(identity);

        // Act
        var resultado = principal.EsRecepcionista();

        // Assert
        Comprobar(false, resultado);
    }

    [TestMethod]
    [TestProperty("Caso", "CP-PERM-010")]
    [TestProperty("HU", "HU-01")]
    [TestProperty("Prioridad", "Alta")]
    public void EsAdminORecepcionista_RolRecepcionistaOAdmin_RetornaTrue()
    {
        // Arrange
        var identityAdmin = new ClaimsIdentity(new[] { new Claim(ClaimTypes.Role, "Admin") }, "TestAuth");
        var principalAdmin = new ClaimsPrincipal(identityAdmin);

        var identityRecep = new ClaimsIdentity(new[] { new Claim(ClaimTypes.Role, "Recepcionista") }, "TestAuth");
        var principalRecep = new ClaimsPrincipal(identityRecep);

        var identityUsuario = new ClaimsIdentity(new[] { new Claim(ClaimTypes.Role, "Usuario") }, "TestAuth");
        var principalUsuario = new ClaimsPrincipal(identityUsuario);

        // Act & Assert
        Comprobar(true, principalAdmin.EsAdminORecepcionista());
        Comprobar(true, principalRecep.EsAdminORecepcionista());
        Comprobar(false, principalUsuario.EsAdminORecepcionista());
    }

    [TestMethod]
    [TestProperty("Caso", "CP-PERM-011")]
    [TestProperty("HU", "HU-01")]
    [TestProperty("Prioridad", "Alta")]
    public void EsAdminOPropietario_RecepcionistaAccediendoAOtroUsuario_RetornaTrue()
    {
        // Arrange
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, "recep-01"),
            new Claim(ClaimTypes.Role, "Recepcionista")
        };
        var identity = new ClaimsIdentity(claims, "TestAuth");
        var principal = new ClaimsPrincipal(identity);

        // Act
        var resultado = principal.EsAdminOPropietario("socio-777");

        // Assert
        Comprobar(true, resultado);
    }
}
