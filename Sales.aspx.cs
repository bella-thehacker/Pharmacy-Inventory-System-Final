using System;
using System.Data;
using System.Linq;
using System.Web;
using System.Web.UI;
using System.Web.UI.WebControls;
using System.Collections.Generic;
using Pharmacy_Inventory_System.Data;

namespace Pharmacy_Inventory_System
{
    public partial class Sales : Page
    {
        private DataTable Basket
        {
            get
            {
                if (Session["CurrentSaleBasket"] == null)
                {
                    DataTable t = new DataTable();
                    t.Columns.Add("MedicineId", typeof(int));
                    t.Columns.Add("MedicineName", typeof(string));
                    t.Columns.Add("Quantity", typeof(int));
                    t.Columns.Add("UnitPrice", typeof(decimal));
                    t.Columns.Add("LineTotal", typeof(decimal));
                    Session["CurrentSaleBasket"] = t;
                }
                return (DataTable)Session["CurrentSaleBasket"];
            }
        }

        protected void Page_Init(object sender, EventArgs e)
        {
            btnAddItem.Click += btnAddItem_Click;
            btnCancelSale.Click += btnCancelSale_Click;
            btnCompleteSale.Click += btnCompleteSale_Click;
            btnPrintReceipt.Click += btnPrintReceipt_Click;
            btnEmailReceipt.Click += btnEmailReceipt_Click;
            ddlMedicine.AutoPostBack = true;
            ddlMedicine.SelectedIndexChanged += ddlMedicine_SelectedIndexChanged;
            gvSaleItems.RowCommand += gvSaleItems_RowCommand;
        }

        protected void Page_Load(object sender, EventArgs e)
        {
            if (!CurrentUser.IsSignedIn)
            {
                Response.Redirect(ResolveUrl("~/Account/Login.aspx"), false);
                Context.ApplicationInstance.CompleteRequest();
                return;
            }
            if (!IsPostBack) { LoadPaymentMethods(); LoadMedicines(); }
            BindBasket();
            string lastSale = Convert.ToString(Session["LastCompletedSale"]);
            btnPrintReceipt.Enabled = !String.IsNullOrEmpty(lastSale);
            btnEmailReceipt.Enabled = !String.IsNullOrEmpty(lastSale);
            if (!IsPostBack && !String.IsNullOrEmpty(lastSale)) ShowMessage("Sale " + lastSale + " is complete. You can print the receipt.", true);
        }

        private void LoadPaymentMethods()
        {
            ddlPaymentMethod.Items.Clear();
            ddlPaymentMethod.Items.Add(new ListItem("-- Select payment method --", ""));
            ddlPaymentMethod.Items.AddRange(LookupRepository.PaymentMethods().ToArray());
        }

        private void LoadMedicines()
        {
            ddlMedicine.Items.Clear();
            ddlMedicine.Items.Add(new ListItem("-- Select medicine --", ""));
            foreach (DataRow r in PageQueries.SellableMedicines().Rows)
                ddlMedicine.Items.Add(new ListItem(r["Medicine"] + " (Stock: " + r["Quantity"] + ")", Convert.ToString(r["MedicineId"])));
            UpdatePrice();
        }

        private void ddlMedicine_SelectedIndexChanged(object sender, EventArgs e) { UpdatePrice(); }

        private StockInfo SelectedStock()
        {
            int id;
            return Int32.TryParse(ddlMedicine.SelectedValue, out id) ? MedicineRepository.GetStock(id) : null;
        }

        private void UpdatePrice()
        {
            StockInfo s = SelectedStock();
            lblUnitPrice.Text = s == null ? "Select medicine" : "KSh " + s.Price.ToString("N2");
        }

        private void btnAddItem_Click(object sender, EventArgs e)
        {
            Page.Validate("SaleItem");
            if (!Page.IsValid) { ShowMessage("Please enter a valid quantity.", false); return; }
            StockInfo stock = SelectedStock();
            int quantity;
            if (stock == null) { ShowMessage("Select a medicine first.", false); return; }
            if (!Int32.TryParse(txtQuantity.Text, out quantity) || quantity < 1) { ShowMessage("Enter a quantity greater than zero.", false); return; }

            DataRow existing = Basket.AsEnumerable().FirstOrDefault(r => r.Field<int>("MedicineId") == stock.MedicineId);
            int inBasket = existing == null ? 0 : existing.Field<int>("Quantity");
            if (quantity + inBasket > stock.Quantity) { ShowMessage("Not enough stock. Available quantity: " + stock.Quantity + ".", false); return; }

            if (existing == null)
            {
                DataRow row = Basket.NewRow();
                row["MedicineId"] = stock.MedicineId; row["MedicineName"] = stock.Name; row["Quantity"] = quantity;
                row["UnitPrice"] = stock.Price; row["LineTotal"] = stock.Price * quantity;
                Basket.Rows.Add(row);
            }
            else
            {
                existing["Quantity"] = inBasket + quantity; existing["UnitPrice"] = stock.Price;
                existing["LineTotal"] = stock.Price * (inBasket + quantity);
            }
            txtQuantity.Text = ""; BindBasket(); ShowMessage("Item added to the sale.", true);
        }

        private void gvSaleItems_RowCommand(object sender, GridViewCommandEventArgs e)
        {
            if (e.CommandName != "RemoveItem") return;
            int index; if (!Int32.TryParse(Convert.ToString(e.CommandArgument), out index)) return;
            if (index >= 0 && index < Basket.Rows.Count) Basket.Rows.RemoveAt(index);
            BindBasket();
        }

        private void btnCancelSale_Click(object sender, EventArgs e)
        {
            Basket.Clear(); Session.Remove("LastCompletedSale"); BindBasket();
            btnPrintReceipt.Enabled = false; btnEmailReceipt.Enabled = false;
            ShowMessage("Current sale cancelled.", true);
        }

        private void btnCompleteSale_Click(object sender, EventArgs e)
        {
            byte methodId;
            if (Basket.Rows.Count == 0) { ShowMessage("Add at least one medicine before completing the sale.", false); return; }
            if (!Byte.TryParse(ddlPaymentMethod.SelectedValue, out methodId)) { ShowMessage("Select a payment method.", false); return; }

            var cart = Basket.AsEnumerable()
                .Select(r => new SaleLine { MedicineId = r.Field<int>("MedicineId"), Quantity = r.Field<int>("Quantity") })
                .ToList();

            SaleResult result;
            try
            {
                result = SalesRepository.Create(null, methodId, CurrentUser.Id, cart);   // null = walk-in customer
            }
            catch (InsufficientStockException ex)
            {
                LoadMedicines();
                ShowMessage(ex.Message + " Please review the sale.", false);
                return;
            }
            catch (InvalidOperationException ex)
            {
                ShowMessage(ex.Message, false);
                return;
            }

            Session["LastCompletedSale"] = result.ReceiptNumber;
            Basket.Clear(); LoadMedicines(); BindBasket();
            btnPrintReceipt.Enabled = true; btnEmailReceipt.Enabled = true;
            ShowMessage("Sale " + result.ReceiptNumber + " completed. Total: KSh " + result.Total.ToString("N2") + ".", true);
        }

        private void btnPrintReceipt_Click(object sender, EventArgs e)
        {
            if (String.IsNullOrEmpty(Convert.ToString(Session["LastCompletedSale"]))) { ShowMessage("Complete a sale before printing a receipt.", false); return; }
            ClientScript.RegisterStartupScript(GetType(), "printReceipt", "window.print();", true);
        }

        private void btnEmailReceipt_Click(object sender, EventArgs e)
        {
            string email = txtCustomerEmail.Text.Trim();
            if (String.IsNullOrEmpty(Convert.ToString(Session["LastCompletedSale"]))) { ShowMessage("Complete a sale before preparing a receipt.", false); return; }
            if (email.Length == 0 || !email.Contains("@") || !email.Contains(".")) { ShowMessage("Enter the customer's email address.", false); return; }
            ShowMessage("Receipt details are ready for " + email + ". Email delivery needs the pharmacy's SMTP email settings to be configured.", true);
        }

        private void BindBasket()
        {
            gvSaleItems.DataSource = Basket; gvSaleItems.DataBind();
            decimal total = Basket.AsEnumerable().Sum(r => r.Field<decimal>("LineTotal"));
            lblGrandTotal.Text = total.ToString("N2");
        }

        private void ShowMessage(string message, bool success)
        {
            lblMessage.Text = HttpUtility.HtmlEncode(message);
            lblMessage.CssClass = success ? "alert alert-success d-block mb-3" : "alert alert-danger d-block mb-3";
        }
    }
}
