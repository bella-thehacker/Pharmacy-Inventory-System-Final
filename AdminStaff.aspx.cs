using System;
using System.Web;
using Pharmacy_Inventory_System.Data;

namespace Pharmacy_Inventory_System
{
    public partial class AdminStaff : System.Web.UI.Page
    {
        protected void Page_Load(object sender, EventArgs e)
        {
            string role = Convert.ToString(Session["UserRole"]);

            if (!string.Equals(role, "Admin", StringComparison.OrdinalIgnoreCase))
            {
                Response.Redirect(ResolveUrl("~/Default.aspx"), false);
                Context.ApplicationInstance.CompleteRequest();
                return;
            }

            if (!IsPostBack) BindStaff();
        }

        protected void btnCreateStaff_Click(object sender, EventArgs e)
        {
            if (!Page.IsValid) return;

            string fullName = txtStaffName.Text.Trim();
            string email = txtStaffEmail.Text.Trim();
            string password = txtStaffPassword.Text;

            if (!email.Contains("@") || !email.Contains("."))
            {
                Show("Enter a valid email address.", false);
                return;
            }
            if (password.Length < 8)
            {
                Show("Password must be at least 8 characters.", false);
                return;
            }

            // RoleId 3 = Staff
            int id = UserRepository.Create(email, fullName, password, 3);
            if (id < 0)
            {
                Show("An account with that email address already exists.", false);
                return;
            }

            txtStaffName.Text = "";
            txtStaffEmail.Text = "";
            BindStaff();
            Show("Staff account created for " + fullName + ".", true);
        }

        private void BindStaff()
        {
            gvStaff.DataSource = PageQueries.StaffList();
            gvStaff.DataBind();
        }

        private void Show(string text, bool ok)
        {
            lblMessage.Text = HttpUtility.HtmlEncode(text);
            lblMessage.CssClass = ok ? "alert alert-success d-block mb-3"
                                     : "alert alert-danger d-block mb-3";
        }
    }
}
