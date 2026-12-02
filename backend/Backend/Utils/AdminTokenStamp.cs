using System.Security.Cryptography;
using System.Text;

namespace ProfkomBackend.Utils
{
    /// <summary>
    /// "Штамп" стану облікового запису адміна для JWT.
    /// Виводиться з поточного хеша пароля, тож зміна пароля автоматично інвалідовує всі раніше видані токени,
    /// а видалення адміна інвалідовує їх через відсутність запису в БД.
    /// </summary>
    public static class AdminTokenStamp
    {
        public const string ClaimType = "stamp";

        public static string Compute(string passwordHash)
        {
            var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(passwordHash));
            return Convert.ToBase64String(bytes, 0, 16);
        }

        public static bool Matches(string passwordHash, string? stamp)
        {
            if (string.IsNullOrEmpty(stamp)) return false;
            var expected = Encoding.UTF8.GetBytes(Compute(passwordHash));
            var actual = Encoding.UTF8.GetBytes(stamp);
            return CryptographicOperations.FixedTimeEquals(expected, actual);
        }
    }
}
