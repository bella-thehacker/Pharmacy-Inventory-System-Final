using System;
using System.Data;
using System.Data.SqlClient;

namespace Pharmacy_Inventory_System.Data
{
    public static class SupplierRepository
    {
        public static DataTable Search(string term)
        {
            term = (term ?? "").Trim();
            const string sql = @"
SELECT CompanyName AS Company, ContactPerson, Phone, Email, Location, Address
FROM dbo.Suppliers
WHERE IsActive = 1
  AND (@term = N'' OR CompanyName LIKE @like OR ContactPerson LIKE @like OR Location LIKE @like OR Email LIKE @like)
ORDER BY CompanyName;";
            var table = new DataTable("Suppliers");
            using (SqlConnection cn = Db.Create())
            using (SqlCommand cmd = new SqlCommand(sql, cn))
            using (SqlDataAdapter da = new SqlDataAdapter(cmd))
            {
                cmd.Parameters.Add("@term", SqlDbType.NVarChar, 100).Value = term;
                cmd.Parameters.Add("@like", SqlDbType.NVarChar, 110).Value =
                    "%" + term.Replace("[", "[[]").Replace("%", "[%]").Replace("_", "[_]") + "%";
                da.Fill(table);
            }
            return table;
        }

        // Returns new SupplierId, or -1 when the company name already exists.
        public static int Insert(string company, string contact, string phone, string email, string location, string address)
        {
            const string sql = @"
INSERT dbo.Suppliers (CompanyName, ContactPerson, Phone, Email, Location, Address)
OUTPUT inserted.SupplierId
VALUES (@company, @contact, @phone, @email, @location, @address);";
            using (SqlConnection cn = Db.Create())
            using (SqlCommand cmd = new SqlCommand(sql, cn))
            {
                cmd.Parameters.Add("@company", SqlDbType.NVarChar, 150).Value = company.Trim();
                cmd.Parameters.Add("@contact", SqlDbType.NVarChar, 150).Value = Db.OrDbNull(Blank(contact));
                cmd.Parameters.Add("@phone", SqlDbType.NVarChar, 30).Value = Db.OrDbNull(Blank(phone));
                cmd.Parameters.Add("@email", SqlDbType.NVarChar, 256).Value = Db.OrDbNull(Blank(email));
                cmd.Parameters.Add("@location", SqlDbType.NVarChar, 100).Value = Db.OrDbNull(Blank(location));
                cmd.Parameters.Add("@address", SqlDbType.NVarChar, 300).Value = Db.OrDbNull(Blank(address));
                cn.Open();
                try { return (int)cmd.ExecuteScalar(); }
                catch (SqlException ex) when (Db.IsUniqueViolation(ex)) { return -1; }
            }
        }

        private static string Blank(string s) { return string.IsNullOrWhiteSpace(s) ? null : s.Trim(); }

        // Suppliers joined with the stock they delivered that is still on the shelf (unsold units, per medicine).
        public static DataTable GetStockBySupplier(int? supplierId)
        {
            const string sql = @"
SELECT s.CompanyName AS Supplier, m.MedicineName AS Medicine,
       SUM(b.QuantityOnHand) AS UnitsOnHand, MIN(pi.ExpiryDate) AS NearestExpiry
FROM dbo.Suppliers s
JOIN dbo.Purchases p      ON p.SupplierId      = s.SupplierId
JOIN dbo.PurchaseItems pi ON pi.PurchaseId     = p.PurchaseId
JOIN dbo.BatchStock b     ON b.PurchaseItemId  = pi.PurchaseItemId
JOIN dbo.Medicines m      ON m.MedicineId      = pi.MedicineId
WHERE b.QuantityOnHand > 0 AND (@sid IS NULL OR s.SupplierId = @sid)
GROUP BY s.CompanyName, m.MedicineName
ORDER BY s.CompanyName, m.MedicineName;";
            var table = new DataTable("SupplierStock");
            using (SqlConnection cn = Db.Create())
            using (SqlCommand cmd = new SqlCommand(sql, cn))
            using (SqlDataAdapter da = new SqlDataAdapter(cmd))
            {
                cmd.Parameters.Add("@sid", SqlDbType.Int).Value = Db.OrDbNull(supplierId);
                da.Fill(table);
            }
            return table;
        }
    }
}
