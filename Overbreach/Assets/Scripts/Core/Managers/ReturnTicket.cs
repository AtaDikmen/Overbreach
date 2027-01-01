using System;
using System.Security.Cryptography;
using System.Text;
using PlayFab;

namespace Core.Managers
{
    // Ephemeral proof of the original session. Never send account tokens or the private key to the room.
    internal static class ReturnTicket
    {
        private static  RSA    _key;
        private static  string _account, _room;
        internal static string MatchToken { get; private set; }
        internal static bool   Available  => !string.IsNullOrEmpty(Room) && !string.IsNullOrEmpty(MatchToken);

        internal static void Remember(string token)
        {
            if(Room != null && _key != null) MatchToken = token;
        }

        internal static string PublicKey { get; private set; }
        internal static string Room      => _account == PlayFabSettings.staticPlayer.PlayFabId ? _room : null;

        internal static void Begin(string room)
        {
            Clear();
            try
            {
                _key      = new RSACryptoServiceProvider(2048) { PersistKeyInCsp = false };
                PublicKey = Convert.ToBase64String(_key.ExportParameters(false).Modulus);
                _account  = PlayFabSettings.staticPlayer.PlayFabId;
                _room     = room;
            }
            catch(Exception error) when(error is CryptographicException or PlatformNotSupportedException)
            {
                Clear();
                UnityEngine.Debug.LogWarning("Session signing unavailable. Reconnection disabled for this match.");
            }
        }

        internal static void Clear()
        {
            _key?.Dispose();
            _key       = null;
            MatchToken = PublicKey = _room = _account = null;
        }

        private static byte[] Payload(string match, int client) =>
            Encoding.UTF8.GetBytes(match + "/" + client.ToString(System.Globalization.CultureInfo.InvariantCulture));

        internal static string Sign(string match, int client) =>
            Convert.ToBase64String(_key.SignData(Payload(match, client), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));

        internal static bool Verify(string key, string match, int client, string proof)
        {
            if(key?.Length != 344 || proof?.Length != 344 || string.IsNullOrEmpty(match)) return false;
            try
            {
                using var verifier = RSA.Create();
                verifier.ImportParameters(new RSAParameters { Modulus = Convert.FromBase64String(key), Exponent = new byte[] { 1, 0, 1 } });
                return verifier.VerifyData(Payload(match, client), Convert.FromBase64String(proof),
                    HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            }
            catch(Exception e) when(e is FormatException or CryptographicException or ArgumentException)
            {
                return false;
            }
        }
    }
}
