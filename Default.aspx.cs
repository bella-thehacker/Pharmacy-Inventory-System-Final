using System;
using System.Collections.Generic;
using System.Web.UI;
using Pharmacy_Inventory_System.Data;

namespace Pharmacy_Inventory_System
{
    public sealed class DashboardAlert
    {
        public string Title { get; set; }
        public string Message { get; set; }
        public string Level { get; set; }   // alert-warning, alert-danger or alert-ok
    }

    public partial class _Default : Page
    {
        protected void Page_Load(object sender, EventArgs e)
        {
            string role = Convert.ToString(Session["UserRole"]);
            if (string.IsNullOrWhiteSpace(role))
            {
                Response.Redirect(ResolveUrl("~/Account/Login.aspx"), false);
                Context.ApplicationInstance.CompleteRequest();
                return;
            }

            if (!IsPostBack)
            {
                lblCurrentDate.Text = DateTime.Now.ToString("dddd, dd MMMM yyyy");
                LoadDashboard();
            }
        }

        private void LoadDashboard()
        {
            // Stock tiles
            int total, low, outOf;
            MedicineRepository.GetCounts(out total, out low, out outOf);
            int expiring = PageQueries.ExpiringLotCount(30);
            int expired = PageQueries.ExpiredLotCount();

            lblTotalMedicines.Text = total.ToString();
            lblLowStock.Text = low.ToString();
            lblTotalSuppliers.Text = PageQueries.ActiveSupplierCount().ToString();
            lblExpiringMedicines.Text = expiring.ToString();

            // Sales tiles
            decimal revenue; int transactions;
            PageQueries.SalesOverview(out revenue, out transactions);
            lblSalesTotal.Text = revenue.ToString("N2");
            lblSalesCount.Text = transactions.ToString();
            lblAverageSale.Text = (transactions == 0 ? 0m : revenue / transactions).ToString("N2");

            // Purchase tile
            int purchases, pending; decimal purchaseValue;
            PageQueries.PurchaseSummary(out purchases, out purchaseValue, out pending);
            lblPurchaseValue.Text = purchaseValue.ToString("N2");
            lblPurchaseCount.Text = purchases.ToString();

            // Recent sales
            gvRecentSales.DataSource = PageQueries.RecentSales(5);
            gvRecentSales.DataBind();

            // Alerts built from the live counts
            var alerts = new List<DashboardAlert>();
            if (outOf > 0)
                alerts.Add(new DashboardAlert
                {
                    Level = "alert-danger",
                    Title = "Out of stock",
                    Message = outOf + (outOf == 1 ? " medicine has" : " medicines have") + " no sellable stock."
                });
            if (low > 0)
                alerts.Add(new DashboardAlert
                {
                    Level = "alert-warning",
                    Title = "Low stock",
                    Message = low + (low == 1 ? " medicine is" : " medicines are") + " at or below the reorder level."
                });
            if (expired > 0)
                alerts.Add(new DashboardAlert
                {
                    Level = "alert-danger",
                    Title = "Expired stock on the shelf",
                    Message = expired + (expired == 1 ? " batch has" : " batches have") + " expired but still has units recorded. Do not dispense " + (expired == 1 ? "it." : "them.")
                });
            if (expiring > 0)
                alerts.Add(new DashboardAlert
                {
                    Level = "alert-warning",
                    Title = "Expiring within 30 days",
                    Message = expiring + (expiring == 1 ? " batch expires" : " batches expire") + " in the next 30 days."
                });
            if (pending > 0)
                alerts.Add(new DashboardAlert
                {
                    Level = "alert-warning",
                    Title = "Supplier payments outstanding",
                    Message = pending + (pending == 1 ? " purchase is" : " purchases are") + " pending or partly paid."
                });
            if (alerts.Count == 0)
                alerts.Add(new DashboardAlert
                {
                    Level = "alert-ok",
                    Title = "All clear",
                    Message = "No stock, expiry or payment issues right now."
                });

            rptAlerts.DataSource = alerts;
            rptAlerts.DataBind();
        }
    }
}
