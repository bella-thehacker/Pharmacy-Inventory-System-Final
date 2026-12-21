using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Linq;

namespace Pharmacy_Inventory_System.Data
{
    public sealed class SaleLine { public int MedicineId; public int Quantity; }
    public sealed class SaleResult { public int SaleId; public string ReceiptNumber; public decimal Total; }

    public static class SalesRepository
    {
        public static SaleResult Create(string customerName, byte paymentMethodId, int userId, IList<SaleLine> cart)
        {
            if (cart == null || cart.Count == 0) throw new ArgumentException("The sale has no items.");

            // Merge duplicate medicines so (SaleId, batch) stays unique.
            var lines = cart.GroupBy(c => c.MedicineId)
                            .Select(g => new SaleLine { MedicineId = g.Key, Quantity = g.Sum(x => x.Quantity) }).ToList();

            using (SqlConnection cn = Db.Create())
            {
                cn.Open();
                using (SqlTransaction tx = cn.BeginTransaction())
                {
                    try
                    {
                        var result = new SaleResult();

                        using (SqlCommand head = new SqlCommand(@"
INSERT dbo.Sales (CustomerName, PaymentMethodId, SoldByUserId)
OUTPUT inserted.SaleId, inserted.ReceiptNumber VALUES (@c, @pm, @u);", cn, tx))
                        {
                            head.Parameters.Add("@c", SqlDbType.NVarChar, 150).Value =
                                Db.OrDbNull(string.IsNullOrWhiteSpace(customerName) ? null : customerName.Trim());
                            head.Parameters.Add("@pm", SqlDbType.TinyInt).Value = paymentMethodId;
                            head.Parameters.Add("@u", SqlDbType.Int).Value = userId;
                            using (SqlDataReader rd = head.ExecuteReader())
                            { rd.Read(); result.SaleId = rd.GetInt32(0); result.ReceiptNumber = rd.GetString(1); }
                        }

                        foreach (SaleLine line in lines)
                        {
                            string name; decimal price;
                            using (SqlCommand pc = new SqlCommand(
                                "SELECT MedicineName, UnitPrice FROM dbo.Medicines WHERE MedicineId = @m AND IsActive = 1;", cn, tx))
                            {
                                pc.Parameters.Add("@m", SqlDbType.Int).Value = line.MedicineId;
                                using (SqlDataReader rd = pc.ExecuteReader(CommandBehavior.SingleRow))
                                {
                                    if (!rd.Read()) throw new InvalidOperationException("Medicine not found or inactive.");
                                    name = rd.GetString(0); price = rd.GetDecimal(1);
                                }
                            }

                            // Read the candidate batches fully BEFORE issuing updates (one open reader per connection).
                            var batches = new List<KeyValuePair<int, int>>();   // PurchaseItemId, QuantityOnHand
                            using (SqlCommand lc = new SqlCommand(@"
SELECT b.PurchaseItemId, b.QuantityOnHand
FROM dbo.BatchStock b WITH (UPDLOCK, ROWLOCK)
JOIN dbo.PurchaseItems pi ON pi.PurchaseItemId = b.PurchaseItemId
WHERE pi.MedicineId = @m AND b.QuantityOnHand > 0 AND pi.ExpiryDate >= CAST(SYSUTCDATETIME() AS date)
ORDER BY pi.ExpiryDate, pi.PurchaseItemId;", cn, tx))
                            {
                                lc.Parameters.Add("@m", SqlDbType.Int).Value = line.MedicineId;
                                using (SqlDataReader rd = lc.ExecuteReader())
                                    while (rd.Read()) batches.Add(new KeyValuePair<int, int>(rd.GetInt32(0), rd.GetInt32(1)));
                            }

                            int available = batches.Sum(b => b.Value);
                            if (available < line.Quantity) throw new InsufficientStockException(name, available);

                            int remaining = line.Quantity;
                            foreach (var batch in batches)
                            {
                                if (remaining == 0) break;
                                int take = Math.Min(remaining, batch.Value);

                                using (SqlCommand dec = new SqlCommand(@"
UPDATE dbo.BatchStock SET QuantityOnHand = QuantityOnHand - @q
WHERE PurchaseItemId = @pi AND QuantityOnHand >= @q;", cn, tx))
                                {
                                    dec.Parameters.Add("@q", SqlDbType.Int).Value = take;
                                    dec.Parameters.Add("@pi", SqlDbType.Int).Value = batch.Key;
                                    if (dec.ExecuteNonQuery() != 1) throw new InsufficientStockException(name, available);
                                }

                                using (SqlCommand ins = new SqlCommand(@"
INSERT dbo.SaleItems (SaleId, PurchaseItemId, Quantity, UnitPrice) VALUES (@s, @pi, @q, @p);", cn, tx))
                                {
                                    ins.Parameters.Add("@s", SqlDbType.Int).Value = result.SaleId;
                                    ins.Parameters.Add("@pi", SqlDbType.Int).Value = batch.Key;
                                    ins.Parameters.Add("@q", SqlDbType.Int).Value = take;
                                    var p = ins.Parameters.Add("@p", SqlDbType.Decimal); p.Precision = 10; p.Scale = 2; p.Value = price;
                                    ins.ExecuteNonQuery();
                                }
                                remaining -= take;
                                result.Total += take * price;
                            }
                        }
                        tx.Commit();
                        return result;
                    }
                    catch { tx.Rollback(); throw; }
                }
            }
        }
    }
}

