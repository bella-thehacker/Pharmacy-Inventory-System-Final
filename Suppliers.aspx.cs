using System;
using System.Net.Mail;
using System.Text.RegularExpressions;
using System.Web;
using System.Web.UI;
using Pharmacy_Inventory_System.Data;

namespace Pharmacy_Inventory_System
{
    public partial class Suppliers : Page
    {
        protected void Page_Load(object sender, EventArgs e)
        {
            if (!IsPostBack && Request.QueryString["saved"] == "1") ShowMessage("Supplier saved successfully.", true);
            BindGrid();
        }

        protected void btnSearch_Click(object sender, EventArgs e) { BindGrid(); }

        protected void btnSaveSupplier_Click(object sender, EventArgs e)
        {
            string name = txtSupplierName.Text.Trim(); string phone = txtPhone.Text.Trim(); string email = txtEmail.Text.Trim();
            if (name.Length == 0) { Fail("Enter the company name."); return; }
            if (!Regex.IsMatch(phone, @"^[0-9+()\s-]{7,20}$")) { Fail("Enter a valid phone number."); return; }
            if (email.Length > 0) { try { new MailAddress(email); } catch (FormatException) { Fail("Enter a valid email address."); return; } }

            int id = SupplierRepository.Insert(name, txtContactPerson.Text, phone, email, txtLocation.Text, txtAddress.Text);
            if (id < 0) { Fail("A supplier with that company name already exists."); return; }

            Response.Redirect(ResolveUrl("~/Suppliers.aspx?saved=1"), false); Context.ApplicationInstance.CompleteRequest();
        }

        private void BindGrid()
        {
            gvSuppliers.DataSource = SupplierRepository.Search(txtSearch.Text);
            gvSuppliers.DataBind();
            lblTotalSuppliers.Text = PageQueries.ActiveSupplierCount().ToString();
        }

        private void ShowMessage(string text, bool ok) { lblMessage.Text = HttpUtility.HtmlEncode(text); lblMessage.CssClass = ok ? "alert alert-success d-block" : "alert alert-danger d-block"; }
        private void Fail(string text) { ShowMessage(text, false); ClientScript.RegisterStartupScript(GetType(), "showSupplierForm", "showSupplierForm();", true); BindGrid(); }
    }
}
