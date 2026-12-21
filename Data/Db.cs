using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using System.Configuration;
using System.Data.SqlClient;

namespace Pharmacy_Inventory_System.Data
{
    public static class Db
    {
        private static readonly string ConnectionString =
            ConfigurationManager.ConnectionStrings["PharmaTrack"].ConnectionString;

        // Closed connection; caller opens it (or lets SqlDataAdapter do so). ADO.NET pools connections.
        public static SqlConnection Create() { return new SqlConnection(ConnectionString); }

        public static object OrDbNull(object value) { return value ?? DBNull.Value; }

        public static bool IsUniqueViolation(SqlException ex) { return ex.Number == 2627 || ex.Number == 2601; }
    }

    public static class Tz
    {
        // Stored times are UTC; the pharmacy works in East Africa Time.
        private static readonly TimeZoneInfo Local = TimeZoneInfo.FindSystemTimeZoneById("E. Africa Standard Time");

        // Start of a local calendar day expressed in UTC (use for range queries: >= start AND < next day's start).
        public static DateTime LocalDayStartUtc(DateTime localDate)
        {
            return TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(localDate.Date, DateTimeKind.Unspecified), Local);
        }
    }

    public class InsufficientStockException : Exception
    {
        public InsufficientStockException(string medicine, int available)
            : base("Not enough unexpired stock for " + medicine + ". Available: " + available + ".") { }
    }
}
