using System;
using System.Globalization;
using System.Linq;
using System.Web;
using System.Web.UI;
using System.Web.UI.WebControls;
using Pharmacy_Inventory_System.Data;

namespace Pharmacy_Inventory_System
{
    public partial class Medicines : Page
    {
        protected void Page_Load(object sender, EventArgs e)
        {
            if (!IsPostBack)
            {
                LoadLookups();
                if (Request.QueryString["saved"] == "1") ShowMessage("Medicine saved successfully.", true);
            }
            BindGrid();
        }

        protected void btnSearch_Click(object sender, EventArgs e) { BindGrid(); }

        protected void btnSaveMedicine_Click(object sender, EventArgs e)
        {
            string name = txtMedicineName.Text.Trim();
            string manufacturer = txtManufacturer.Text.Trim();
            decimal price; int categoryId, supplierId;

            if (name.Length == 0) { Fail("Enter the medicine name."); return; }
            if (manufacturer.Length == 0) { Fail("Enter the manufacturer."); return; }
            if (!Decimal.TryParse(txtPrice.Text, NumberStyles.Number, CultureInfo.CurrentCulture, out price) || price <= 0)
            { Fail("Enter a valid selling price greater than zero."); return; }
            if (!Int32.TryParse(ddlCategory.SelectedValue, out categoryId)) { Fail("Select a category."); return; }
            if (!Int32.TryParse(ddlSupplier.SelectedValue, out supplierId)) { Fail("Select a supplier."); return; }

            // Optional opening stock
            int qty = 0;
            string batch = txtBatchNumber.Text.Trim();
            DateTime? expiry = null;
            decimal cost = 0m;

            string qtyText = txtQuantity.Text.Trim();
            if (qtyText.Length > 0 && (!Int32.TryParse(qtyText, out qty) || qty < 0))
            { Fail("Enter a valid opening stock quantity (0 or more)."); return; }

            if (qty > 0)
            {
                DateTime parsed;
                if (batch.Length == 0) { Fail("Enter the batch number for the opening stock."); return; }
                if (!DateTime.TryParseExact(txtExpiryDate.Text.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture,
                        DateTimeStyles.None, out parsed) || parsed.Date <= DateTime.Today)
                { Fail("Enter an expiry date in the future for the opening stock."); return; }
                if (!Decimal.TryParse(txtOpeningCost.Text, NumberStyles.Number, CultureInfo.CurrentCulture, out cost) || cost < 0)
                { Fail("Enter the cost per unit for the opening stock."); return; }
                expiry = parsed;
            }

            int id = MedicineRepository.Insert(name, categoryId, manufacturer, price, supplierId, 10,
                                               CurrentUser.Id, qty, batch, expiry, cost);
            if (id < 0) { Fail("This medicine from the same manufacturer is already registered."); return; }

            Response.Redirect(ResolveUrl("~/Medicines.aspx?saved=1"), false);
            Context.ApplicationInstance.CompleteRequest();
        }

        private void LoadLookups()
        {
            ddlSupplier.Items.Clear();
            ddlSupplier.Items.Add(new ListItem("-- Select supplier --", ""));
            ddlSupplier.Items.AddRange(LookupRepository.Suppliers().ToArray());

            ddlCategory.Items.Clear();
            ddlCategory.Items.Add(new ListItem("-- Select category --", ""));
            ddlCategory.Items.AddRange(LookupRepository.Categories().ToArray());
        }

        private void BindGrid()
        {
            gvMedicines.DataSource = MedicineRepository.Search(txtSearch.Text);
            gvMedicines.DataBind();

            int total, low, outOf;
            MedicineRepository.GetCounts(out total, out low, out outOf);
            lblTotalMedicines.Text = total.ToString();
            lblLowStock.Text = low.ToString();
            lblOutOfStock.Text = outOf.ToString();
        }

        private void ShowMessage(string text, bool ok)
        {
            lblMessage.Text = HttpUtility.HtmlEncode(text);
            lblMessage.CssClass = ok ? "alert alert-success d-block" : "alert alert-danger d-block";
        }

        private void Fail(string text)
        {
            ShowMessage(text, false);
            ClientScript.RegisterStartupScript(GetType(), "showMedicineForm", "showMedicineForm();", true);
            BindGrid();
        }
    }
}

