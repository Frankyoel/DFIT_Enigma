using System;
using Google.Cloud.Firestore;

namespace Dfit.Models
{
    /// <summary>
    /// Representa un dispositivo web verificado que superó exitosamente el CAPTCHA y la autenticación.
    /// Almacena únicamente el hash criptográfico del secreto para proteger la integridad del sistema.
    /// </summary>
    [FirestoreData]
    public class DispositivoConfiable
    {
        [FirestoreDocumentId]
        public string Id { get; set; } = string.Empty;

        [FirestoreProperty]
        public string TokenHash { get; set; } = string.Empty;

        [FirestoreProperty]
        public string? UltimoUserId { get; set; }

        [FirestoreProperty]
        public string? UltimaIp { get; set; }

        [FirestoreProperty]
        public string? UserAgent { get; set; }

        [FirestoreProperty]
        public DateTime FechaCreacionUtc { get; set; } = DateTime.UtcNow;

        [FirestoreProperty]
        public DateTime FechaExpiracionUtc { get; set; } = DateTime.UtcNow.AddDays(60);

        [FirestoreProperty]
        public DateTime UltimoAccesoUtc { get; set; } = DateTime.UtcNow;

        [FirestoreProperty]
        public bool Revocado { get; set; } = false;
    }
}
