using System;
using System.Collections.Generic;
using System.Globalization;
using System.Web.Script.Serialization;
using System.Web.UI;
using Pharmacy_Inventory_System.Data;

namespace Pharmacy_Inventory_System
{
    public partial class Reports : Page
    {
        protected void Page_Init(object sender, EventArgs e) { btnGenerate.Click += btnGenerate_Click; }

        protected void Page_Load(object sender, EventArgs e)
        {
            if (!IsPostBack)
            {
                txtStartDate.Text = DateTime.Today.AddDays(-90).ToString("yyyy-MM-dd");
                txtEndDate.Text = DateTime.Today.ToString("yyyy-MM-dd");
            }
            BindReports();
        }

        protected void btnGenerate_Click(object sender, EventArgs e)
        {
            DateTime start, end;
            if (!DateTime.TryParse(txtStartDate.Text, out start) || !DateTime.TryParse(txtEndDate.Text, out end) || start.Date > end.Date)
            {
                lblChartMessage.Text = "Choose a valid date range. The start date must not be after the end date.";
                return;
            }
            BindReports();
        }

        private void BindReports()
        {
            DateTime start, end;
            if (!DateTime.TryParse(txtStartDate.Text, out start)) start = DateTime.Today.AddDays(-90);
            if (!DateTime.TryParse(txtEndDate.Text, out end)) end = DateTime.Today;

            decimal revenue; int transactions, itemsSold;
            PageQueries.SalesSummary(start, end, out revenue, out transactions, out itemsSold);
            lblTotalSales.Text = "KSh " + revenue.ToString("N2");
            lblTransactions.Text = transactions.ToString();
            lblItemsSold.Text = itemsSold.ToString();

            int medicineCount, low, outOf;
            MedicineRepository.GetCounts(out medicineCount, out low, out outOf);
            lblMedicineCount.Text = medicineCount.ToString();

            gvSales.DataSource = PageQueries.SalesList(start, end); gvSales.DataBind();
            gvStock.DataSource = PageQueries.StockWithExpiry(); gvStock.DataBind();

            lblChartMessage.Text = transactions == 0 ? "No sales were recorded in this date range." : "Sales revenue for the selected period.";
            RenderChart(PageQueries.MonthlyRevenue(start, end), start, end);
        }

        private void RenderChart(Dictionary<DateTime, decimal> monthly, DateTime start, DateTime end)
        {
            DateTime firstMonth = new DateTime(start.Year, start.Month, 1);
            DateTime lastMonth = new DateTime(end.Year, end.Month, 1);
            if ((lastMonth - firstMonth).TotalDays > 550) firstMonth = lastMonth.AddMonths(-11);
            var labels = new List<string>();
            var values = new List<decimal>();
            for (DateTime month = firstMonth; month <= lastMonth; month = month.AddMonths(1))
            {
                decimal v;
                labels.Add(month.ToString("MMM yyyy", CultureInfo.InvariantCulture));
                values.Add(monthly.TryGetValue(month, out v) ? v : 0m);
            }
            JavaScriptSerializer serializer = new JavaScriptSerializer();
            string labelsJson = serializer.Serialize(labels); string valuesJson = serializer.Serialize(values);
            string script = "window.addEventListener('load',function(){var c=document.getElementById('salesChart');if(!c||typeof Chart==='undefined')return;var old=Chart.getChart(c);if(old)old.destroy();new Chart(c,{type:'bar',data:{labels:" + labelsJson + ",datasets:[{label:'Sales revenue (KSh)',data:" + valuesJson + ",backgroundColor:'#16a085',borderRadius:6}]},options:{responsive:true,maintainAspectRatio:false,scales:{y:{beginAtZero:true}},plugins:{legend:{display:true}}}});});";
            ClientScript.RegisterStartupScript(GetType(), "liveSalesChart", script, true);
        }
    }
}
