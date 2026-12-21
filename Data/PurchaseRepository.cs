using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;

namespace Pharmacy_Inventory_System.Data
{
    public sealed class PurchaseLine
    {
        public int MedicineId;
        public string BatchNumber;
        public DateTime ExpiryDate;
        public int Quantity;
        public decimal UnitCost;
    }

    public static class PurchaseRepository
    {
        // Returns PurchaseId, or -1 when this supplier already has that invoice number.
        public static int Create(int supplierId, string invoiceNumber, DateTime purchaseDate, byte paymentStatusId,
                                 int userId, IList<PurchaseLine> lines)
        {
            if (lines == null || lines.Count == 0) throw new ArgumentException("A purchase needs at least one line.");
            foreach (PurchaseLine l in lines)
                if (l.ExpiryDate.Date <= purchaseDate.Date) throw new ArgumentException("Expiry date must be after the purchase date.");

            using (SqlConnection cn = Db.Create())
            {
                cn.Open();
                using (SqlTransaction tx = cn.BeginTransaction())
                {
                    try
                    {
                        int purchaseId;
                        using (SqlCommand head = new SqlCommand(@"
INSERT dbo.Purchases (SupplierId, InvoiceNumber, PurchaseDate, PaymentStatusId, CreatedByUserId)
OUTPUT inserted.PurchaseId VALUES (@s, @inv, @d, @ps, @u);", cn, tx))
                        {
                            head.Parameters.Add("@s", SqlDbType.Int).Value = supplierId;
                            head.Parameters.Add("@inv", SqlDbType.NVarChar, 50).Value = invoiceNumber.Trim();
                            head.Parameters.Add("@d", SqlDbType.Date).Value = purchaseDate.Date;
                            head.Parameters.Add("@ps", SqlDbType.TinyInt).Value = paymentStatusId;
                            head.Parameters.Add("@u", SqlDbType.Int).Value = userId;
                            purchaseId = (int)head.ExecuteScalar();
                        }

                        using (SqlCommand item = new SqlCommand(@"
INSERT dbo.PurchaseItems (PurchaseId, MedicineId, BatchNumber, ExpiryDate, Quantity, UnitCost)
OUTPUT inserted.PurchaseItemId VALUES (@p, @m, @b, @e, @q, @c);", cn, tx))
                        using (SqlCommand stock = new SqlCommand(
                            "INSERT dbo.BatchStock (PurchaseItemId, QuantityOnHand) VALUES (@pi, @q);", cn, tx))
                        {
                            item.Parameters.Add("@p", SqlDbType.Int).Value = purchaseId;
                            item.Parameters.Add("@m", SqlDbType.Int);
                            item.Parameters.Add("@b", SqlDbType.NVarChar, 50);
                            item.Parameters.Add("@e", SqlDbType.Date);
                            item.Parameters.Add("@q", SqlDbType.Int);
                            var cost = item.Parameters.Add("@c", SqlDbType.Decimal); cost.Precision = 10; cost.Scale = 2;
                            stock.Parameters.Add("@pi", SqlDbType.Int);
                            stock.Parameters.Add("@q", SqlDbType.Int);

                            foreach (PurchaseLine l in lines)
                            {
                                item.Parameters["@m"].Value = l.MedicineId;
                                item.Parameters["@b"].Value = l.BatchNumber.Trim();
                                item.Parameters["@e"].Value = l.ExpiryDate.Date;
                                item.Parameters["@q"].Value = l.Quantity;
                                item.Parameters["@c"].Value = l.UnitCost;
                                int purchaseItemId = (int)item.ExecuteScalar();

                                stock.Parameters["@pi"].Value = purchaseItemId;
                                stock.Parameters["@q"].Value = l.Quantity;
                                stock.ExecuteNonQuery();
                            }
                        }
                        tx.Commit();
                        return purchaseId;
                    }
                    catch (SqlException ex) when (Db.IsUniqueViolation(ex)) { tx.Rollback(); return -1; }
                    catch { tx.Rollback(); throw; }
                }
            }
        }
    }
}
