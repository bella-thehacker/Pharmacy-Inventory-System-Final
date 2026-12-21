using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Web.UI.WebControls;
using Pharmacy_Inventory_System.Data;

namespace Pharmacy_Inventory_System
{
    public partial class Purchases : System.Web.UI.Page
    {
        protected void Page_Load(object sender, EventArgs e)
        {
            if (!CurrentUser.IsSignedIn)
            {
                Response.Redirect(ResolveUrl("~/Account/Login.aspx"), false);
                Context.ApplicationInstance.CompleteRequest();
                return;
            }
            if (IsPostBack) return;

            LoadDropdowns();
            txtPurchaseDate.Text = DateTime.Today.ToString("yyyy-MM-dd");

            if (Request.QueryString["saved"] == "2")
                ShowMessage("Purchase saved and the medicine's stock was increased.", true);

            BindGrid();
        }

        protected void btnSearch_Click(object sender, EventArgs e) { BindGrid(); }

        protected void ddlSupplier_SelectedIndexChanged(object sender, EventArgs e)
        {
            LoadMedicineDropdown(ddlSupplier.SelectedValue);
        }

        protected void btnSavePurchase_Click(object sender, EventArgs e)
        {
            DateTime purchaseDate, expiry;
            int supplierId, medicineId, qty;
            decimal unitCost;
            byte statusId;
            string batch = txtBatchNumber.Text.Trim();
            string invoice = txtInvoice.Text.Trim();

            if (!DateTime.TryParseExact(txtPurchaseDate.Text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out purchaseDate))
            { Fail("Enter a valid purchase date."); return; }
            if (!int.TryParse(ddlSupplier.SelectedValue, out supplierId)) { Fail("Select a supplier."); return; }
            if (!int.TryParse(ddlMedicine.SelectedValue, out medicineId)) { Fail("Select a medicine."); return; }

            if (!PageQueries.MedicinesForSupplier(supplierId).Any(i => i.Value == ddlMedicine.SelectedValue))
            { Fail("The selected supplier does not supply this medicine."); return; }

            if (!int.TryParse(txtQuantity.Text, out qty) || qty <= 0) { Fail("Enter a quantity greater than 0."); return; }
            if (!decimal.TryParse(txtUnitCost.Text, NumberStyles.Number, CultureInfo.InvariantCulture, out unitCost) || unitCost < 0)
            { Fail("Enter a valid unit cost."); return; }
            if (invoice.Length == 0) { Fail("Enter the invoice number."); return; }
            if (batch.Length == 0) { Fail("Enter the batch number."); return; }
            if (!DateTime.TryParseExact(txtExpiryDate.Text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out expiry))
            { Fail("Enter a valid expiry date."); return; }
            if (expiry <= purchaseDate) { Fail("The expiry date must be after the purchase date."); return; }
            if (!byte.TryParse(ddlPaymentStatus.SelectedValue, out statusId)) { Fail("Select a payment status."); return; }

            var lines = new List<PurchaseLine>
            {
                new PurchaseLine { MedicineId = medicineId, BatchNumber = batch, ExpiryDate = expiry, Quantity = qty, UnitCost = unitCost }
            };

            int id = PurchaseRepository.Create(supplierId, invoice, purchaseDate, statusId, CurrentUser.Id, lines);
            if (id < 0) { Fail("This supplier already has a purchase with that invoice number."); return; }

            RedirectSaved("2");
        }

        private void LoadDropdowns()
        {
            ddlSupplier.Items.Clear();
            ddlSupplier.Items.Add(new ListItem("-- Select supplier --", ""));
            ddlSupplier.Items.AddRange(LookupRepository.Suppliers().ToArray());

            ddlPaymentStatus.Items.Clear();
            ddlPaymentStatus.Items.AddRange(LookupRepository.PaymentStatuses().ToArray());

            LoadMedicineDropdown("");
        }

        private void LoadMedicineDropdown(string supplier)
        {
            ddlMedicine.Items.Clear();
            ddlMedicine.Items.Add(new ListItem("-- Select medicine --", ""));

            int supplierId;
            var items = int.TryParse(supplier, out supplierId)
                ? PageQueries.MedicinesForSupplier(supplierId)
                : LookupRepository.Medicines();
            ddlMedicine.Items.AddRange(items.ToArray());
        }

        private void BindGrid()
        {
            gvPurchases.DataSource = PageQueries.PurchasesSearch(txtSearch.Text);
            gvPurchases.DataBind();

            int count, pending; decimal value;
            PageQueries.PurchaseSummary(out count, out value, out pending);
            lblTotalPurchases.Text = count.ToString();
            lblPurchaseValue.Text = "KSh " + value.ToString("N2", CultureInfo.InvariantCulture);
            lblPending.Text = pending.ToString();   // Pending + Partial
        }

        private void RedirectSaved(string code)
        {
            string url = Request.RawUrl;
            int q = url.IndexOf('?');
            if (q >= 0) url = url.Substring(0, q);
            Response.Redirect(url + "?saved=" + code, false);
            Context.ApplicationInstance.CompleteRequest();
        }

        private void ShowMessage(string text, bool ok)
        {
            lblMessage.Text = Server.HtmlEncode(text);
            lblMessage.CssClass = ok ? "alert alert-success d-block" : "alert alert-danger d-block";
        }

        private void Fail(string text)
        {
            ShowMessage(text, false);
            ClientScript.RegisterStartupScript(GetType(), "openForm", "showPurchaseForm(); calculateTotal();", true);
            BindGrid();
        }
    }
}
