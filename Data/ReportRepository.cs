using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;

namespace Pharmacy_Inventory_System.Data
{
    public sealed class DailySalesRow { public DateTime Day; public int Receipts; public decimal Revenue; }

    public static class ReportRepository
    {
        // SqlDataReader: forward-only pass, suitable for large ranges or streaming into a CSV response.
        public static List<DailySalesRow> DailySales(DateTime fromLocal, DateTime toLocalInclusive)
        {
            const string sql = @"
SELECT CAST(s.SaleDate AT TIME ZONE 'UTC' AT TIME ZONE 'E. Africa Standard Time' AS date) AS Day,
       COUNT(DISTINCT s.SaleId) AS Receipts, SUM(si.LineTotal) AS Revenue
FROM dbo.Sales s JOIN dbo.SaleItems si ON si.SaleId = s.SaleId
WHERE s.SaleDate >= @from AND s.SaleDate < @to
GROUP BY CAST(s.SaleDate AT TIME ZONE 'UTC' AT TIME ZONE 'E. Africa Standard Time' AS date)
ORDER BY Day;";
            var rows = new List<DailySalesRow>();
            using (SqlConnection cn = Db.Create())
            using (SqlCommand cmd = new SqlCommand(sql, cn))
            {
                cmd.Parameters.Add("@from", SqlDbType.DateTime2).Value = Tz.LocalDayStartUtc(fromLocal);
                cmd.Parameters.Add("@to", SqlDbType.DateTime2).Value = Tz.LocalDayStartUtc(toLocalInclusive.AddDays(1));
                cn.Open();
                using (SqlDataReader rd = cmd.ExecuteReader())
                    while (rd.Read())
                        rows.Add(new DailySalesRow { Day = rd.GetDateTime(0), Receipts = rd.GetInt32(1), Revenue = rd.GetDecimal(2) });
            }
            return rows;
        }

        // Inventory valuation at selling price, unexpired stock only (DataAdapter -> DataTable).
        public static DataTable StockValuation()
        {
            const string sql = @"
SELECT Medicine, Category, Quantity, Price, CONVERT(decimal(14,2), Quantity * Price) AS StockValue
FROM dbo.vw_MedicineStock WHERE IsActive = 1 AND Quantity > 0 ORDER BY StockValue DESC;";
            var table = new DataTable("Valuation");
            using (SqlConnection cn = Db.Create())
            using (SqlDataAdapter da = new SqlDataAdapter(sql, cn)) da.Fill(table);
            return table;
        }
    }
}
