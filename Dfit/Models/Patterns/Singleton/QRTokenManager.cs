using System;
using Google.Cloud.Firestore;


namespace Dfit.Models.Patterns.Singleton
{
    public interface IQRTokenService
    {
        string GetCurrentToken();
        bool ValidateToken(string token);
    }

    [FirestoreData]
    public class QRTokenManager : IQRTokenService
    {
        private string _currentToken = string.Empty;
        private string? _previousToken;
        private DateTime _tokenExpiration;
        private DateTime _previousTokenGraceEnd;

        public QRTokenManager()
        {
            GenerateNewToken();
        }

        public string GetCurrentToken()
        {
            if (DateTime.UtcNow > _tokenExpiration)
            {
                GenerateNewToken();
            }
            return _currentToken;
        }

        public bool ValidateToken(string token)
        {
            if (string.IsNullOrWhiteSpace(token)) return false;
            var ahora = DateTime.UtcNow;
            if (token == _currentToken && ahora <= _tokenExpiration) return true;
            // Margen de gracia de 30s para el token recién rotado mientras el usuario escanea
            if (token == _previousToken && ahora <= _previousTokenGraceEnd) return true;
            return false;
        }

        private void GenerateNewToken()
        {
            _previousToken = _currentToken;
            _previousTokenGraceEnd = DateTime.UtcNow.AddSeconds(30);
            _currentToken = Guid.NewGuid().ToString();
            _tokenExpiration = DateTime.UtcNow.AddMinutes(1);
        }
    }
}
