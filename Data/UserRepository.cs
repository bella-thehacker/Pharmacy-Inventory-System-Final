using System;
using System.Data;
using System.Data.SqlClient;
using System.Security.Cryptography;

namespace Pharmacy_Inventory_System.Data
{
    public sealed class AuthUser { public int UserId; public string FullName; public string Role; }

    public static class UserRepository
    {
        private const int Iterations = 100000;

        private static byte[] Hash(string password, byte[] salt, int iterations)
        {
            using (var kdf = new Rfc2898DeriveBytes(password, salt, iterations, HashAlgorithmName.SHA256))
                return kdf.GetBytes(32);
        }

        private static bool SlowEquals(byte[] a, byte[] b)
        {
            int diff = a.Length ^ b.Length;
            for (int i = 0; i < a.Length && i < b.Length; i++) diff |= a[i] ^ b[i];
            return diff == 0;
        }

        // SqlDataReader: single-row lookup. Returns null on any failure (same message for unknown user and bad password).
        public static AuthUser Validate(string email, string password)
        {
            const string sql = @"
SELECT u.UserId, u.FullName, u.PasswordHash, u.PasswordSalt, u.HashIterations, r.RoleName
FROM dbo.Users u JOIN dbo.Roles r ON r.RoleId = u.RoleId
WHERE u.Email = @e AND u.IsActive = 1;";
            using (SqlConnection cn = Db.Create())
            using (SqlCommand cmd = new SqlCommand(sql, cn))
            {
                cmd.Parameters.Add("@e", SqlDbType.NVarChar, 256).Value = (email ?? "").Trim();
                cn.Open();
                using (SqlDataReader rd = cmd.ExecuteReader(CommandBehavior.SingleRow))
                {
                    if (!rd.Read()) return null;
                    byte[] hash = (byte[])rd["PasswordHash"], salt = (byte[])rd["PasswordSalt"];
                    if (!SlowEquals(hash, Hash(password ?? "", salt, rd.GetInt32(4)))) return null;
                    return new AuthUser { UserId = rd.GetInt32(0), FullName = rd.GetString(1), Role = rd.GetString(5) };
                }
            }
        }

        // Returns new UserId, or -1 when the email is already registered.
        public static int Create(string email, string fullName, string password, byte roleId)
        {
            byte[] salt = new byte[16];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(salt);
            const string sql = @"
INSERT dbo.Users (Email, FullName, PasswordHash, PasswordSalt, HashIterations, RoleId)
OUTPUT inserted.UserId VALUES (@e, @n, @h, @s, @i, @r);";
            using (SqlConnection cn = Db.Create())
            using (SqlCommand cmd = new SqlCommand(sql, cn))
            {
                cmd.Parameters.Add("@e", SqlDbType.NVarChar, 256).Value = email.Trim();
                cmd.Parameters.Add("@n", SqlDbType.NVarChar, 150).Value = fullName.Trim();
                cmd.Parameters.Add("@h", SqlDbType.VarBinary, 32).Value = Hash(password, salt, Iterations);
                cmd.Parameters.Add("@s", SqlDbType.VarBinary, 16).Value = salt;
                cmd.Parameters.Add("@i", SqlDbType.Int).Value = Iterations;
                cmd.Parameters.Add("@r", SqlDbType.TinyInt).Value = roleId;
                cn.Open();
                try { return (int)cmd.ExecuteScalar(); }
                catch (SqlException ex) when (Db.IsUniqueViolation(ex)) { return -1; }
            }
        }

        public static bool AnyUsers()
        {
            using (SqlConnection cn = Db.Create())
            using (SqlCommand cmd = new SqlCommand("SELECT CASE WHEN EXISTS (SELECT 1 FROM dbo.Users) THEN 1 ELSE 0 END;", cn))
            { cn.Open(); return (int)cmd.ExecuteScalar() == 1; }
        }
    }
}
