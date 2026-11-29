using Dfit.Models.Patterns.Strategy;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace PruebasUnitarias;

/// <summary>
/// Pruebas documentadas bajo estándar IEEE 829 para el cálculo de pagos
/// mediante el patrón de diseño Strategy (Efectivo sin recargo vs Tarjeta con recargo 5%).
/// </summary>
[TestClass]
[TestCategory("Pagos")]
public class PaymentContextTests : PruebaDocumentada
{
    [TestMethod]
    [TestProperty("Caso", "CP-PAG-001")]
    [TestProperty("HU", "HU-03")]
    [TestProperty("Prioridad", "Alta")]
    public void ExecutePayment_ConTarjeta_AplicaCincoPorCiento()
    {
        // Arrange
        var contexto = new PaymentContext();
        contexto.SetStrategy(new CardStrategy());

        // Act
        var resultado = contexto.ExecutePayment(200m);

        // Assert
        Comprobar(210m, resultado);
    }

    [TestMethod]
    [TestProperty("Caso", "CP-PAG-002")]
    [TestProperty("HU", "HU-03")]
    [TestProperty("Prioridad", "Alta")]
    public void ExecutePayment_ConEfectivo_NoAplicaRecargo()
    {
        // Arrange
        var contexto = new PaymentContext();
        contexto.SetStrategy(new CashStrategy());

        // Act
        var resultado = contexto.ExecutePayment(100m);

        // Assert
        Comprobar(100m, resultado);
    }

    [TestMethod]
    [TestProperty("Caso", "CP-PAG-003")]
    [TestProperty("HU", "HU-03")]
    [TestProperty("Prioridad", "Media")]
    public void ExecutePayment_SinEstrategia_UsaEfectivo()
    {
        // Arrange
        var contexto = new PaymentContext();

        // Act
        var resultado = contexto.ExecutePayment(200m);

        // Assert
        Comprobar(200m, resultado);
    }

    [TestMethod]
    [TestProperty("Caso", "CP-PAG-004")]
    [TestProperty("HU", "HU-03")]
    [TestProperty("Prioridad", "Alta")]
    public void ExecutePaymentForAmount_MenorA100_UsaEfectivo()
    {
        // Arrange
        var contexto = new PaymentContext();

        // Act
        var resultado = contexto.ExecutePaymentForAmount(99.99m);

        // Assert
        Comprobar(99.99m, resultado);
    }

    [TestMethod]
    [TestProperty("Caso", "CP-PAG-005")]
    [TestProperty("HU", "HU-03")]
    [TestProperty("Prioridad", "Alta")]
    public void ExecutePaymentForAmount_IgualA100_UsaEfectivo()
    {
        // Arrange
        var contexto = new PaymentContext();

        // Act
        var resultado = contexto.ExecutePaymentForAmount(100m);

        // Assert
        Comprobar(100m, resultado);
    }

    [TestMethod]
    [TestProperty("Caso", "CP-PAG-006")]
    [TestProperty("HU", "HU-03")]
    [TestProperty("Prioridad", "Alta")]
    public void ExecutePaymentForAmount_MayorA100_UsaTarjetaSinRedondeoAdicional()
    {
        // Arrange
        var contexto = new PaymentContext();

        // Act
        var resultado = contexto.ExecutePaymentForAmount(100.01m);

        // Assert
        Comprobar(105.0105m, resultado);
    }

    [TestMethod]
    [TestProperty("Caso", "CP-PAG-007")]
    [TestProperty("HU", "HU-03")]
    [TestProperty("Prioridad", "Alta")]
    public void ExecutePaymentForAmount_PagosConsecutivos_ReevaluaEstrategia()
    {
        // Arrange
        var contexto = new PaymentContext();

        // Act
        var primero = contexto.ExecutePaymentForAmount(200m);
        var segundo = contexto.ExecutePaymentForAmount(100m);

        // Assert
        Comprobar(210m, primero);
        Comprobar(100m, segundo);
    }
}
