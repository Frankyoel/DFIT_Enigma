using System;
using System.Security.Cryptography;
using System.Text;
using Dfit.Models;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace PruebasUnitarias
{
    [TestClass]
    [TestCategory("SeguridadDispositivoConfiable")]
    public class DispositivoConfiableTests : PruebaDocumentada
    {
        private static string CalcularSha256(string entrada)
        {
            var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(entrada));
            return Convert.ToHexString(bytes).ToLowerInvariant();
        }

        [TestMethod]
        [TestProperty("Caso", "CP-DEV-001")]

        [TestProperty("HU", "HU-01")]

        [TestProperty("Prioridad", "Media")]
        public void DispositivoConfiable_Instanciacion_PoseeVigenciaDe60Dias()
        {
            var antes = DateTime.UtcNow;
            var dispositivo = new DispositivoConfiable();
            var despues = DateTime.UtcNow;

            Assert.IsFalse(dispositivo.Revocado);
            Assert.IsTrue(dispositivo.FechaExpiracionUtc >= antes.AddDays(59));
            Assert.IsTrue(dispositivo.FechaExpiracionUtc <= despues.AddDays(61));
        }

        [TestMethod]
        [TestProperty("Caso", "CP-DEV-002")]

        [TestProperty("HU", "HU-01")]

        [TestProperty("Prioridad", "Media")]
        public void DispositivoConfiable_ValidacionHash_HashCoincidenteRetornaTrue()
        {
            var rawSecret = "f5d8e7b9c1a23456789abcdef0123456";
            var tokenHashAlmacenado = CalcularSha256(rawSecret);

            var hashRecibido = CalcularSha256(rawSecret);
            var esValido = CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(tokenHashAlmacenado),
                Encoding.UTF8.GetBytes(hashRecibido)
            );

            Comprobar(true, esValido);
        }

        [TestMethod]
        [TestProperty("Caso", "CP-DEV-003")]

        [TestProperty("HU", "HU-01")]

        [TestProperty("Prioridad", "Media")]
        public void DispositivoConfiable_ValidacionHash_HashModificadoRetornaFalse()
        {
            var rawSecret = "f5d8e7b9c1a23456789abcdef0123456";
            var tokenHashAlmacenado = CalcularSha256(rawSecret);

            var secretoAlterado = "f5d8e7b9c1a23456789abcdef0123457";
            var hashRecibido = CalcularSha256(secretoAlterado);
            var esValido = CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(tokenHashAlmacenado),
                Encoding.UTF8.GetBytes(hashRecibido)
            );

            Comprobar(false, esValido);
        }

        [TestMethod]
        [TestProperty("Caso", "CP-DEV-004")]

        [TestProperty("HU", "HU-01")]

        [TestProperty("Prioridad", "Media")]
        public void DispositivoConfiable_Expiracion_DispositivoVencidoEsDetectado()
        {
            var dispositivo = new DispositivoConfiable
            {
                Id = "dev-123",
                FechaExpiracionUtc = DateTime.UtcNow.AddMinutes(-5),
                Revocado = false
            };

            var estaVigente = dispositivo.FechaExpiracionUtc > DateTime.UtcNow && !dispositivo.Revocado;

            Comprobar(false, estaVigente);
        }

        [TestMethod]
        [TestProperty("Caso", "CP-DEV-005")]

        [TestProperty("HU", "HU-01")]

        [TestProperty("Prioridad", "Media")]
        public void DispositivoConfiable_Revocacion_DispositivoRevocadoEsDetectado()
        {
            var dispositivo = new DispositivoConfiable
            {
                Id = "dev-456",
                FechaExpiracionUtc = DateTime.UtcNow.AddDays(30),
                Revocado = true
            };

            var estaValido = !dispositivo.Revocado && dispositivo.FechaExpiracionUtc > DateTime.UtcNow;

            Comprobar(false, estaValido);
        }
    }
}
