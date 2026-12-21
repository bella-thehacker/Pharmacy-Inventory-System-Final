using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Web.UI.WebControls;

namespace Pharmacy_Inventory_System.Data
{
    public static class PageQueries
    {
        private static SqlParameter P(string name, SqlDbType type, object value)
        {
            return new SqlParameter(name, type) { Value = value ?? DBNull.Value };
        }

        private static string Like(string term)
        {
            term = (term ?? "").Trim();
            return "%" + term.Replace("[", "[[]").Replace("%", "[%]").Replace("_", "[_]") + "%";
        }

        private static DataTable Fill(string name, string sql, params SqlParameter[] ps)
        {
            var table = new DataTable(name);
            using (SqlConnection cn = Db.Create())
            using (SqlCommand cmd = new SqlCommand(sql, cn))
            using (SqlDataAdapter da = new SqlDataAdapter(cmd))
            {
                cmd.Parameters.AddRange(ps);
                da.Fill(table);
            }
            return table;
        }

        private static int ScalarInt(string sql, params SqlParameter[] ps)
        {
            using (SqlConnection cn = Db.Create())
            using (SqlCommand cmd = new SqlCommand(sql, cn))
            {
                cmd.Parameters.AddRange(ps);
                cn.Open();
                return Convert.ToInt32(cmd.ExecuteScalar());
            }
        }

        // ---------- Suppliers / dashboard ----------
        public static int ActiveSupplierCount()
        {
            return ScalarInt("SELECT COUNT(*) FROM dbo.Suppliers WHERE IsActive = 1;");
        }

        public static int ExpiringLotCount(int days)
        {
            return ScalarInt(@"
SELECT COUNT(*) FROM dbo.BatchStock b
JOIN dbo.PurchaseItems pi ON pi.PurchaseItemId = b.PurchaseItemId
WHERE b.QuantityOnHand > 0
  AND pi.ExpiryDate >= CAST(SYSUTCDATETIME() AS date)
  AND pi.ExpiryDate <= DATEADD(day, @d, CAST(SYSUTCDATETIME() AS date));",
                P("@d", SqlDbType.Int, days));
        }

        // ---------- Purchases ----------
        public static List<ListItem> MedicinesForSupplier(int supplierId)
        {
            var items = new List<ListItem>();
            using (SqlConnection cn = Db.Create())
            using (SqlCommand cmd = new SqlCommand(
                "SELECT MedicineId, MedicineName FROM dbo.Medicines WHERE IsActive = 1 AND SupplierId = @s ORDER BY MedicineName;", cn))
            {
                cmd.Parameters.Add("@s", SqlDbType.Int).Value = supplierId;
                cn.Open();
                using (SqlDataReader rd = cmd.ExecuteReader())
                    while (rd.Read()) items.Add(new ListItem(rd.GetString(1), rd.GetInt32(0).ToString()));
            }
            return items;
        }

        // Dates come back as yyyy-MM-dd text, exactly as the old grid showed them.
        public static DataTable PurchasesSearch(string term)
        {
            return Fill("Purchases", @"
SELECT CONVERT(varchar(10), p.PurchaseDate, 23) AS PurchaseDate, s.CompanyName AS Supplier, m.MedicineName AS Medicine,
       pi.Quantity, pi.UnitCost, pi.LineCost AS TotalCost, pi.BatchNumber,
       CONVERT(varchar(10), pi.ExpiryDate, 23) AS ExpiryDate, p.InvoiceNumber, ps.StatusName AS PaymentStatus
FROM dbo.Purchases p
JOIN dbo.Suppliers s        ON s.SupplierId = p.SupplierId
JOIN dbo.PaymentStatuses ps ON ps.PaymentStatusId = p.PaymentStatusId
JOIN dbo.PurchaseItems pi   ON pi.PurchaseId = p.PurchaseId
JOIN dbo.Medicines m        ON m.MedicineId = pi.MedicineId
WHERE (@term = N'' OR s.CompanyName LIKE @like OR m.MedicineName LIKE @like OR pi.BatchNumber LIKE @like
       OR p.InvoiceNumber LIKE @like OR ps.StatusName LIKE @like OR CONVERT(varchar(10), p.PurchaseDate, 23) LIKE @like)
ORDER BY p.PurchaseDate DESC, p.PurchaseId DESC, pi.PurchaseItemId;",
                P("@term", SqlDbType.NVarChar, (term ?? "").Trim()),
                P("@like", SqlDbType.NVarChar, Like(term)));
        }

        public static void PurchaseSummary(out int count, out decimal value, out int pending)
        {
            const string sql = @"
SELECT COUNT(*), ISNULL(SUM(t.TotalCost), 0),
       ISNULL(SUM(CASE WHEN ps.StatusName <> N'Paid' THEN 1 ELSE 0 END), 0)
FROM dbo.Purchases p
JOIN dbo.PaymentStatuses ps ON ps.PaymentStatusId = p.PaymentStatusId
LEFT JOIN dbo.vw_PurchaseTotals t ON t.PurchaseId = p.PurchaseId;";
            using (SqlConnection cn = Db.Create())
            using (SqlCommand cmd = new SqlCommand(sql, cn))
            {
                cn.Open();
                using (SqlDataReader rd = cmd.ExecuteReader(CommandBehavior.SingleRow))
                {
                    rd.Read();
                    count = rd.GetInt32(0); value = rd.GetDecimal(1); pending = rd.GetInt32(2);
                }
            }
        }

        // ---------- Sales ----------
        public static DataTable SellableMedicines()
        {
            return Fill("Sellable",
                "SELECT MedicineId, Medicine, Price, Quantity FROM dbo.vw_MedicineStock WHERE IsActive = 1 AND Quantity > 0 ORDER BY Medicine;");
        }

        private const string SaleColumns = @"
SELECT s.ReceiptNumber AS SaleID,
       CAST(s.SaleDate AT TIME ZONE 'UTC' AT TIME ZONE 'E. Africa Standard Time' AS datetime2(0)) AS SaleDate,
       ISNULL(s.CustomerName, N'Walk-in Customer') AS Customer, pm.MethodName AS PaymentMethod,
       ISNULL(t.TotalAmount, 0) AS TotalAmount
FROM dbo.Sales s
JOIN dbo.PaymentMethods pm ON pm.PaymentMethodId = s.PaymentMethodId
LEFT JOIN dbo.vw_SaleTotals t ON t.SaleId = s.SaleId ";

        public static DataTable SalesList(DateTime fromLocal, DateTime toLocalInclusive)
        {
            return Fill("Sales", SaleColumns + "WHERE s.SaleDate >= @from AND s.SaleDate < @to ORDER BY s.SaleDate DESC;",
                P("@from", SqlDbType.DateTime2, Tz.LocalDayStartUtc(fromLocal)),
                P("@to", SqlDbType.DateTime2, Tz.LocalDayStartUtc(toLocalInclusive.AddDays(1))));
        }

        public static DataTable RecentSales(int top)
        {
            return Fill("RecentSales", SaleColumns.Replace("SELECT s.ReceiptNumber", "SELECT TOP (@n) s.ReceiptNumber") + "ORDER BY s.SaleDate DESC;",
                P("@n", SqlDbType.Int, top));
        }

        // ---------- Staff ----------
        // Column aliases match the BoundFields in AdminStaff.aspx (StaffID, StaffName, Email, Role).
        public static DataTable StaffList()
        {
            return Fill("Staff", @"
SELECT u.UserId AS StaffID, u.FullName AS StaffName, u.Email, r.RoleName AS Role
FROM dbo.Users u
JOIN dbo.Roles r ON r.RoleId = u.RoleId
WHERE u.IsActive = 1
ORDER BY u.UserId;");
        }

        // ---------- Dashboard ----------
        public static int ExpiredLotCount()
        {
            return ScalarInt(@"
SELECT COUNT(*) FROM dbo.BatchStock b
JOIN dbo.PurchaseItems pi ON pi.PurchaseItemId = b.PurchaseItemId
WHERE b.QuantityOnHand > 0 AND pi.ExpiryDate < CAST(SYSUTCDATETIME() AS date);");
        }

        // All-time sales totals (only sales that have at least one line).
        public static void SalesOverview(out decimal revenue, out int transactions)
        {
            const string sql = @"
SELECT ISNULL(SUM(si.LineTotal), 0), COUNT(DISTINCT si.SaleId) FROM dbo.SaleItems si;";
            using (SqlConnection cn = Db.Create())
            using (SqlCommand cmd = new SqlCommand(sql, cn))
            {
                cn.Open();
                using (SqlDataReader rd = cmd.ExecuteReader(CommandBehavior.SingleRow))
                {
                    rd.Read();
                    revenue = rd.GetDecimal(0);
                    transactions = rd.GetInt32(1);
                }
            }
        }


        // ---------- Reports ----------
        public static void SalesSummary(DateTime fromLocal, DateTime toLocalInclusive,
                                        out decimal revenue, out int transactions, out int itemsSold)
        {
            const string sql = @"
SELECT ISNULL(SUM(si.LineTotal), 0), COUNT(DISTINCT s.SaleId), ISNULL(SUM(si.Quantity), 0)
FROM dbo.Sales s JOIN dbo.SaleItems si ON si.SaleId = s.SaleId
WHERE s.SaleDate >= @from AND s.SaleDate < @to;";
            using (SqlConnection cn = Db.Create())
            using (SqlCommand cmd = new SqlCommand(sql, cn))
            {
                cmd.Parameters.Add("@from", SqlDbType.DateTime2).Value = Tz.LocalDayStartUtc(fromLocal);
                cmd.Parameters.Add("@to", SqlDbType.DateTime2).Value = Tz.LocalDayStartUtc(toLocalInclusive.AddDays(1));
                cn.Open();
                using (SqlDataReader rd = cmd.ExecuteReader(CommandBehavior.SingleRow))
                {
                    rd.Read();
                    revenue = rd.GetDecimal(0); transactions = rd.GetInt32(1); itemsSold = rd.GetInt32(2);
                }
            }
        }

        // Key = first day of the month (local time), value = revenue.
        public static Dictionary<DateTime, decimal> MonthlyRevenue(DateTime fromLocal, DateTime toLocalInclusive)
        {
            const string sql = @"
SELECT DATEFROMPARTS(YEAR(x.LocalDate), MONTH(x.LocalDate), 1) AS MonthStart, SUM(si.LineTotal) AS Revenue
FROM dbo.Sales s
JOIN dbo.SaleItems si ON si.SaleId = s.SaleId
CROSS APPLY (SELECT CAST(s.SaleDate AT TIME ZONE 'UTC' AT TIME ZONE 'E. Africa Standard Time' AS date) AS LocalDate) x
WHERE s.SaleDate >= @from AND s.SaleDate < @to
GROUP BY DATEFROMPARTS(YEAR(x.LocalDate), MONTH(x.LocalDate), 1)
ORDER BY MonthStart;";
            var result = new Dictionary<DateTime, decimal>();
            using (SqlConnection cn = Db.Create())
            using (SqlCommand cmd = new SqlCommand(sql, cn))
            {
                cmd.Parameters.Add("@from", SqlDbType.DateTime2).Value = Tz.LocalDayStartUtc(fromLocal);
                cmd.Parameters.Add("@to", SqlDbType.DateTime2).Value = Tz.LocalDayStartUtc(toLocalInclusive.AddDays(1));
                cn.Open();
                using (SqlDataReader rd = cmd.ExecuteReader())
                    while (rd.Read()) result[rd.GetDateTime(0)] = rd.GetDecimal(1);
            }
            return result;
        }

        // ExpiryDate = soonest expiry among the unexpired batches still on the shelf (empty when none).
        public static DataTable StockWithExpiry()
        {
            return Fill("Stock", @"
SELECT v.Medicine AS MedicineName, v.Quantity, v.Price AS UnitPrice,
       (SELECT MIN(pi.ExpiryDate) FROM dbo.PurchaseItems pi
        JOIN dbo.BatchStock b ON b.PurchaseItemId = pi.PurchaseItemId
        WHERE pi.MedicineId = v.MedicineId AND b.QuantityOnHand > 0
          AND pi.ExpiryDate >= CAST(SYSUTCDATETIME() AS date)) AS ExpiryDate
FROM dbo.vw_MedicineStock v WHERE v.IsActive = 1 ORDER BY v.Medicine;");
        }
    }
}
