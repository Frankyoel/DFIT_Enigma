using Microsoft.AspNetCore.Mvc;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Dfit.Controllers;

namespace PruebasUnitarias;

/// <summary>
/// Pruebas documentadas bajo el estándar IEEE 829 para el manejo de códigos de estado HTTP
/// y redirección a vistas de error seguras (401, 403, 404, 423, 429, 500) en ErrorController.
/// </summary>
[TestClass]
[TestCategory("ErrorHandling")]
public class ErrorControllerTests : PruebaDocumentada
{
    [TestMethod]
    [TestProperty("Caso", "CP-ERR-001")]
    [TestProperty("HU", "HU-05")]
    [TestProperty("Prioridad", "Media")]
    public void HttpStatusCodeHandler_ConCodigo423_RetornaVista423YMensajeBloqueo()
    {
        // Arrange
        var controller = new ErrorController();

        // Act
        var result = controller.HttpStatusCodeHandler(423) as ViewResult;

        // Assert
        Assert.IsNotNull(result, "El resultado debe ser un ViewResult.");
        Comprobar("423", result.ViewName);
        Comprobar(423, (int)controller.ViewBag.StatusCode);
        StringAssert.Contains((string)controller.ViewBag.ErrorMessage, "Acceso Bloqueado Temporalmente");
    }

    [TestMethod]
    [TestProperty("Caso", "CP-ERR-002")]
    [TestProperty("HU", "HU-05")]
    [TestProperty("Prioridad", "Media")]
    public void HttpStatusCodeHandler_ConCodigo429_RetornaVista423YMensajeBloqueo()
    {
        // Arrange
        var controller = new ErrorController();

        // Act
        var result = controller.HttpStatusCodeHandler(429) as ViewResult;

        // Assert
        Assert.IsNotNull(result, "El resultado debe ser un ViewResult.");
        Comprobar("423", result.ViewName);
        Comprobar(429, (int)controller.ViewBag.StatusCode);
        StringAssert.Contains((string)controller.ViewBag.ErrorMessage, "Acceso Bloqueado");
    }

    [TestMethod]
    [TestProperty("Caso", "CP-ERR-003")]
    [TestProperty("HU", "HU-05")]
    [TestProperty("Prioridad", "Baja")]
    public void HttpStatusCodeHandler_ConCodigo401_RetornaVista401()
    {
        // Arrange
        var controller = new ErrorController();

        // Act
        var result = controller.HttpStatusCodeHandler(401) as ViewResult;

        // Assert
        Assert.IsNotNull(result);
        Comprobar("401", result.ViewName);
        Comprobar(401, (int)controller.ViewBag.StatusCode);
    }

    [TestMethod]
    [TestProperty("Caso", "CP-ERR-004")]
    [TestProperty("HU", "HU-05")]
    [TestProperty("Prioridad", "Baja")]
    public void HttpStatusCodeHandler_ConCodigo403_RetornaVista403()
    {
        // Arrange
        var controller = new ErrorController();

        // Act
        var result = controller.HttpStatusCodeHandler(403) as ViewResult;

        // Assert
        Assert.IsNotNull(result);
        Comprobar("403", result.ViewName);
        Comprobar(403, (int)controller.ViewBag.StatusCode);
    }

    [TestMethod]
    [TestProperty("Caso", "CP-ERR-005")]
    [TestProperty("HU", "HU-05")]
    [TestProperty("Prioridad", "Baja")]
    public void HttpStatusCodeHandler_ConCodigo404_RetornaVista404()
    {
        // Arrange
        var controller = new ErrorController();

        // Act
        var result = controller.HttpStatusCodeHandler(404) as ViewResult;

        // Assert
        Assert.IsNotNull(result);
        Comprobar("404", result.ViewName);
        Comprobar(404, (int)controller.ViewBag.StatusCode);
    }

    [TestMethod]
    [TestProperty("Caso", "CP-ERR-006")]
    [TestProperty("HU", "HU-05")]
    [TestProperty("Prioridad", "Media")]
    public void HttpStatusCodeHandler_ConCodigoDesconocido_RetornaVista500PorDefecto()
    {
        // Arrange
        var controller = new ErrorController();

        // Act
        var result = controller.HttpStatusCodeHandler(503) as ViewResult;

        // Assert
        Assert.IsNotNull(result);
        Comprobar("500", result.ViewName);
        Comprobar(503, (int)controller.ViewBag.StatusCode);
    }
}
