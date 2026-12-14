using System.Security.Cryptography;
using System.Text;

namespace SharvayaPetPooja.Helpers
{
    public static class PasswordHelper
    {
        public static string Hash(string password)
        {
            var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(password));
            return Convert.ToHexString(bytes).ToUpper();
        }

        public static bool Verify(string password, string storedHash)
            => Hash(password).Equals(storedHash.ToUpper(), StringComparison.Ordinal);
    }
}
