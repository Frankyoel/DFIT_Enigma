using Microsoft.AspNetCore.Mvc;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Dfit.Controllers;

namespace PruebasUnitarias
{
    [TestClass]
    public class ErrorControllerTests
    {
        [TestMethod]
        [TestProperty("Caso", "CP-ERR-001")]
        public void HttpStatusCodeHandler_ConCodigo423_RetornaVista423YMensajeBloqueo()
        {
            // Arrange
            var controller = new ErrorController();

            // Act
            var result = controller.HttpStatusCodeHandler(423) as ViewResult;

            // Assert
            Assert.IsNotNull(result, "El resultado debe ser un ViewResult.");
            Assert.AreEqual("423", result.ViewName, "El nombre de la vista debe ser '423'.");
            Assert.AreEqual(423, controller.ViewBag.StatusCode);
            StringAssert.Contains((string)controller.ViewBag.ErrorMessage, "Acceso Bloqueado Temporalmente",
                "El mensaje debe advertir sobre el bloqueo temporal.");
        }

        [TestMethod]
        [TestProperty("Caso", "CP-ERR-002")]
        public void HttpStatusCodeHandler_ConCodigo429_RetornaVista423YMensajeBloqueo()
        {
            // Arrange
            var controller = new ErrorController();

            // Act
            var result = controller.HttpStatusCodeHandler(429) as ViewResult;

            // Assert
            Assert.IsNotNull(result, "El resultado debe ser un ViewResult.");
            Assert.AreEqual("423", result.ViewName, "El código 429 debe reutilizar la vista '423' de bloqueo.");
            Assert.AreEqual(429, controller.ViewBag.StatusCode);
            StringAssert.Contains((string)controller.ViewBag.ErrorMessage, "Acceso Bloqueado",
                "El mensaje debe indicar exceso de intentos permitidos.");
        }

        [TestMethod]
        [TestProperty("Caso", "CP-ERR-003")]
        public void HttpStatusCodeHandler_ConCodigo401_RetornaVista401()
        {
            // Arrange
            var controller = new ErrorController();

            // Act
            var result = controller.HttpStatusCodeHandler(401) as ViewResult;

            // Assert
            Assert.IsNotNull(result);
            Assert.AreEqual("401", result.ViewName);
            Assert.AreEqual(401, controller.ViewBag.StatusCode);
        }

        [TestMethod]
        [TestProperty("Caso", "CP-ERR-004")]
        public void HttpStatusCodeHandler_ConCodigo403_RetornaVista403()
        {
            // Arrange
            var controller = new ErrorController();

            // Act
            var result = controller.HttpStatusCodeHandler(403) as ViewResult;

            // Assert
            Assert.IsNotNull(result);
            Assert.AreEqual("403", result.ViewName);
            Assert.AreEqual(403, controller.ViewBag.StatusCode);
        }

        [TestMethod]
        [TestProperty("Caso", "CP-ERR-005")]
        public void HttpStatusCodeHandler_ConCodigo404_RetornaVista404()
        {
            // Arrange
            var controller = new ErrorController();

            // Act
            var result = controller.HttpStatusCodeHandler(404) as ViewResult;

            // Assert
            Assert.IsNotNull(result);
            Assert.AreEqual("404", result.ViewName);
            Assert.AreEqual(404, controller.ViewBag.StatusCode);
        }

        [TestMethod]
        [TestProperty("Caso", "CP-ERR-006")]
        public void HttpStatusCodeHandler_ConCodigoDesconocido_RetornaVista500PorDefecto()
        {
            // Arrange
            var controller = new ErrorController();

            // Act
            var result = controller.HttpStatusCodeHandler(503) as ViewResult;

            // Assert
            Assert.IsNotNull(result);
            Assert.AreEqual("500", result.ViewName, "Cualquier código de servidor desconocido debe mapear a la vista 500.");
            Assert.AreEqual(503, controller.ViewBag.StatusCode);
        }
    }
}
