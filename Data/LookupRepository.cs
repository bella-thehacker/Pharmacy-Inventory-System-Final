using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Web.UI.WebControls;

namespace Pharmacy_Inventory_System.Data
{
    public static class LookupRepository
    {
        private static List<ListItem> ReadOptions(string sql)   // sql here is always a constant below
        {
            var items = new List<ListItem>();
            using (SqlConnection cn = Db.Create())
            using (SqlCommand cmd = new SqlCommand(sql, cn))
            {
                cn.Open();
                using (SqlDataReader rd = cmd.ExecuteReader(CommandBehavior.SequentialAccess))
                {
                    while (rd.Read())
                    {
                        string value = rd.GetValue(0)?.ToString() ?? string.Empty;
                        string text = rd.GetString(1);
                        items.Add(new ListItem(text, value));
                    }
                        
                }
            }
            return items;
        }

        public static List<ListItem> Suppliers() { return ReadOptions("SELECT SupplierId, CompanyName FROM dbo.Suppliers WHERE IsActive = 1 ORDER BY CompanyName;"); }
        public static List<ListItem> Categories() { return ReadOptions("SELECT CategoryId, CategoryName FROM dbo.Categories ORDER BY CategoryName;"); }
        public static List<ListItem> Medicines() { return ReadOptions("SELECT MedicineId, MedicineName FROM dbo.Medicines WHERE IsActive = 1 ORDER BY MedicineName;"); }
        public static List<ListItem> PaymentMethods() { return ReadOptions("SELECT PaymentMethodId, MethodName FROM dbo.PaymentMethods ORDER BY PaymentMethodId;"); }
        public static List<ListItem> PaymentStatuses() { return ReadOptions("SELECT PaymentStatusId, StatusName FROM dbo.PaymentStatuses ORDER BY PaymentStatusId;"); }
    }
}
