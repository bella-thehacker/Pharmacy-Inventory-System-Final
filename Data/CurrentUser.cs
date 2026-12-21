using System;
using System.Web;
using System.Web.SessionState;

namespace Pharmacy_Inventory_System.Data
{
    public static class CurrentUser
    {
        private static HttpSessionState S { get { return HttpContext.Current.Session; } }

        public static bool IsSignedIn { get { return S != null && S["UserId"] != null; } }

        public static int Id
        {
            get
            {
                if (!IsSignedIn) throw new InvalidOperationException("Not signed in.");
                return (int)S["UserId"];
            }
        }

        public static string Role { get { return IsSignedIn ? Convert.ToString(S["UserRole"]) : null; } }

        public static bool IsAdmin { get { return string.Equals(Role, "Admin", StringComparison.OrdinalIgnoreCase); } }
    }
}