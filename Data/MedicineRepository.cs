using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;

namespace Pharmacy_Inventory_System.Data
{
    public sealed class StockInfo
    {
        public int MedicineId; public string Name; public decimal Price; public int Quantity; public string Status;
    }

    public static class MedicineRepository
    {
        // ---------- DataAdapter + DataTable: search for the Medicines GridView ----------
        public static DataTable Search(string term)
        {
            term = (term ?? "").Trim();
            const string sql = @"
SELECT Medicine, Category, Manufacturer, Price, Quantity, Supplier, StockStatus
FROM dbo.vw_MedicineStock
WHERE IsActive = 1
  AND (@term = N'' OR Medicine LIKE @like OR Category LIKE @like OR Manufacturer LIKE @like OR Supplier LIKE @like)
ORDER BY Medicine;";
            var table = new DataTable("Medicines");
            using (SqlConnection cn = Db.Create())
            using (SqlCommand cmd = new SqlCommand(sql, cn))
            using (SqlDataAdapter da = new SqlDataAdapter(cmd))
            {
                cmd.Parameters.Add("@term", SqlDbType.NVarChar, 100).Value = term;
                cmd.Parameters.Add("@like", SqlDbType.NVarChar, 110).Value = "%" + EscapeLike(term) + "%";
                da.Fill(table);                       // opens and closes the connection itself
            }
            return table;
        }

        private static string EscapeLike(string s)
        {
            return s.Replace("[", "[[]").Replace("%", "[%]").Replace("_", "[_]");
        }

        // ---------- DataReader: dashboard / Medicines page counters (one pass, one row) ----------
        public static void GetCounts(out int total, out int lowStock, out int outOfStock)
        {
            const string sql = @"
SELECT COUNT(*),
       ISNULL(SUM(CASE WHEN StockStatus = N'Low stock'    THEN 1 ELSE 0 END), 0),
       ISNULL(SUM(CASE WHEN StockStatus = N'Out of stock' THEN 1 ELSE 0 END), 0)
FROM dbo.vw_MedicineStock WHERE IsActive = 1;";
            using (SqlConnection cn = Db.Create())
            using (SqlCommand cmd = new SqlCommand(sql, cn))
            {
                cn.Open();
                using (SqlDataReader rd = cmd.ExecuteReader(CommandBehavior.SingleRow))
                {
                    rd.Read();
                    total = rd.GetInt32(0); lowStock = rd.GetInt32(1); outOfStock = rd.GetInt32(2);
                }
            }
        }

        // ---------- DataReader: real-time stock check before a sale line is accepted ----------
        public static StockInfo GetStock(int medicineId)
        {
            const string sql = "SELECT MedicineId, Medicine, Price, Quantity, StockStatus FROM dbo.vw_MedicineStock WHERE MedicineId = @id AND IsActive = 1;";
            using (SqlConnection cn = Db.Create())
            using (SqlCommand cmd = new SqlCommand(sql, cn))
            {
                cmd.Parameters.Add("@id", SqlDbType.Int).Value = medicineId;
                cn.Open();
                using (SqlDataReader rd = cmd.ExecuteReader(CommandBehavior.SingleRow))
                {
                    if (!rd.Read()) return null;
                    return new StockInfo { MedicineId = rd.GetInt32(0), Name = rd.GetString(1), Price = rd.GetDecimal(2), Quantity = rd.GetInt32(3), Status = rd.GetString(4) };
                }
            }
        }

        // ---------- Insert (returns new id, or -1 if the medicine already exists for that manufacturer) ----------
        // Original signature, kept so any other caller still compiles (no opening stock).
        public static int Insert(string name, int categoryId, string manufacturer, decimal price, int? supplierId, int reorderLevel)
        {
            return Insert(name, categoryId, manufacturer, price, supplierId, reorderLevel, 0, 0, null, null, 0m);
        }

        // Optional opening stock is saved as a purchase (invoice OPEN-<id>) so it has a batch and expiry date.
        // Returns the new MedicineId, or -1 if the medicine already exists for that manufacturer.
        public static int Insert(string name, int categoryId, string manufacturer, decimal price, int? supplierId,
                                 int reorderLevel, int userId, int openingQty, string batchNumber,
                                 DateTime? expiry, decimal unitCost)
        {
            if (openingQty > 0 && (!supplierId.HasValue || string.IsNullOrWhiteSpace(batchNumber) || !expiry.HasValue))
                throw new ArgumentException("Opening stock needs a supplier, batch number and expiry date.");

            const string sql = @"
DECLARE @mid int = (SELECT ManufacturerId FROM dbo.Manufacturers WHERE ManufacturerName = @mf);
IF @mid IS NULL
BEGIN
    INSERT dbo.Manufacturers (ManufacturerName) VALUES (@mf);
    SET @mid = SCOPE_IDENTITY();
END;
INSERT dbo.Medicines (MedicineName, CategoryId, ManufacturerId, SupplierId, UnitPrice, ReorderLevel)
OUTPUT inserted.MedicineId
VALUES (@name, @cat, @mid, @sup, @price, @reorder);";

            using (SqlConnection cn = Db.Create())
            {
                cn.Open();
                using (SqlTransaction tx = cn.BeginTransaction())
                {
                    try
                    {
                        int medicineId;
                        using (SqlCommand cmd = new SqlCommand(sql, cn, tx))
                        {
                            cmd.Parameters.Add("@mf", SqlDbType.NVarChar, 150).Value = manufacturer.Trim();
                            cmd.Parameters.Add("@name", SqlDbType.NVarChar, 200).Value = name.Trim();
                            cmd.Parameters.Add("@cat", SqlDbType.Int).Value = categoryId;
                            cmd.Parameters.Add("@sup", SqlDbType.Int).Value = Db.OrDbNull(supplierId);
                            var p = cmd.Parameters.Add("@price", SqlDbType.Decimal); p.Precision = 10; p.Scale = 2; p.Value = price;
                            cmd.Parameters.Add("@reorder", SqlDbType.Int).Value = reorderLevel;
                            medicineId = (int)cmd.ExecuteScalar();
                        }

                        if (openingQty > 0)
                        {
                            int purchaseId, purchaseItemId;
                            using (SqlCommand head = new SqlCommand(@"
INSERT dbo.Purchases (SupplierId, InvoiceNumber, PurchaseDate, PaymentStatusId, CreatedByUserId)
OUTPUT inserted.PurchaseId
VALUES (@s, @inv, @d, (SELECT PaymentStatusId FROM dbo.PaymentStatuses WHERE StatusName = N'Paid'), @u);", cn, tx))
                            {
                                head.Parameters.Add("@s", SqlDbType.Int).Value = supplierId.Value;
                                head.Parameters.Add("@inv", SqlDbType.NVarChar, 50).Value = "OPEN-" + medicineId;
                                head.Parameters.Add("@d", SqlDbType.Date).Value = DateTime.Today;
                                head.Parameters.Add("@u", SqlDbType.Int).Value = userId;
                                purchaseId = (int)head.ExecuteScalar();
                            }
                            using (SqlCommand item = new SqlCommand(@"
INSERT dbo.PurchaseItems (PurchaseId, MedicineId, BatchNumber, ExpiryDate, Quantity, UnitCost)
OUTPUT inserted.PurchaseItemId VALUES (@p, @m, @b, @e, @q, @c);", cn, tx))
                            {
                                item.Parameters.Add("@p", SqlDbType.Int).Value = purchaseId;
                                item.Parameters.Add("@m", SqlDbType.Int).Value = medicineId;
                                item.Parameters.Add("@b", SqlDbType.NVarChar, 50).Value = batchNumber.Trim();
                                item.Parameters.Add("@e", SqlDbType.Date).Value = expiry.Value.Date;
                                item.Parameters.Add("@q", SqlDbType.Int).Value = openingQty;
                                var c = item.Parameters.Add("@c", SqlDbType.Decimal); c.Precision = 10; c.Scale = 2; c.Value = unitCost;
                                purchaseItemId = (int)item.ExecuteScalar();
                            }
                            using (SqlCommand stock = new SqlCommand(
                                "INSERT dbo.BatchStock (PurchaseItemId, QuantityOnHand) VALUES (@pi, @q);", cn, tx))
                            {
                                stock.Parameters.Add("@pi", SqlDbType.Int).Value = purchaseItemId;
                                stock.Parameters.Add("@q", SqlDbType.Int).Value = openingQty;
                                stock.ExecuteNonQuery();
                            }
                        }

                        tx.Commit();
                        return medicineId;
                    }
                    catch (SqlException ex) when (Db.IsUniqueViolation(ex)) { tx.Rollback(); return -1; }
                    catch { tx.Rollback(); throw; }
                }
            }
        }




        // ---------- Expiry: lots expiring within N days (already-expired lots have DaysLeft < 0) ----------
        public static DataTable GetExpiringLots(int withinDays)
        {
            const string sql = @"
SELECT m.MedicineName AS Medicine, pi.BatchNumber, pi.ExpiryDate, b.QuantityOnHand,
       DATEDIFF(day, CAST(SYSUTCDATETIME() AS date), pi.ExpiryDate) AS DaysLeft,
       s.CompanyName AS Supplier
FROM dbo.BatchStock b
JOIN dbo.PurchaseItems pi ON pi.PurchaseItemId = b.PurchaseItemId
JOIN dbo.Medicines m      ON m.MedicineId      = pi.MedicineId
JOIN dbo.Purchases p      ON p.PurchaseId      = pi.PurchaseId
JOIN dbo.Suppliers s      ON s.SupplierId      = p.SupplierId
WHERE b.QuantityOnHand > 0
  AND pi.ExpiryDate <= DATEADD(day, @days, CAST(SYSUTCDATETIME() AS date))
ORDER BY pi.ExpiryDate, m.MedicineName;";
            var table = new DataTable("ExpiringLots");
            using (SqlConnection cn = Db.Create())
            using (SqlCommand cmd = new SqlCommand(sql, cn))
            using (SqlDataAdapter da = new SqlDataAdapter(cmd))
            {
                cmd.Parameters.Add("@days", SqlDbType.Int).Value = withinDays;
                da.Fill(table);
            }
            return table;
        }

        // ---------- DataSet round trip: disconnected price sheet with optimistic concurrency ----------
        private static SqlDataAdapter NewPriceAdapter(SqlConnection cn)
        {
            var da = new SqlDataAdapter(
                "SELECT MedicineId, MedicineName, UnitPrice, ReorderLevel, IsActive, RowVer FROM dbo.Medicines ORDER BY MedicineName;", cn);
            da.MissingSchemaAction = MissingSchemaAction.AddWithKey;      // pulls the primary key so UPDATE can target rows
            // Generates UPDATE ... WHERE MedicineId = @id AND RowVer = @originalRowVer
            var builder = new SqlCommandBuilder(da) { ConflictOption = ConflictOption.CompareRowVersion };
            return da;
        }

        public static DataSet LoadPriceSheet()
        {
            var ds = new DataSet("PriceSheet");
            using (SqlConnection cn = Db.Create())
            using (SqlDataAdapter da = NewPriceAdapter(cn))
                da.Fill(ds, "Medicines");
            return ds;   // safe to hold in memory/ViewState briefly; edit rows, then call SavePriceSheet
        }

        // Sends only the modified rows. Rows whose RowVer changed since they were loaded are reported, not overwritten.
        public static int SavePriceSheet(DataSet ds, out List<string> conflicts)
        {
            conflicts = new List<string>();
            int updated;
            DataTable table = ds.Tables["Medicines"];
            using (SqlConnection cn = Db.Create())
            using (SqlDataAdapter da = NewPriceAdapter(cn))
            {
                da.ContinueUpdateOnError = true;   // one stale row must not block the others
                da.UpdateBatchSize = 50;           // up to 50 UPDATEs per round trip
                updated = da.Update(table);
            }
            foreach (DataRow r in table.Rows)
                if (r.HasErrors) conflicts.Add(r["MedicineName"] + ": changed by someone else. Reload and retry.");
            return updated;
        }
    }
}
