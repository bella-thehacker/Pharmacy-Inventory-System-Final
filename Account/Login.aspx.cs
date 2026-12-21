using System;
using Pharmacy_Inventory_System.Data;

namespace Pharmacy_Inventory_System.Account
{
    public partial class Login : System.Web.UI.Page
    {
        protected void Page_Load(object sender, EventArgs e)
        {
            if (IsPostBack) return;

            // Show the sign-up link only while the system has no accounts yet.
            registerFooter.Visible = !UserRepository.AnyUsers();

            if (Request.QueryString["registered"] == "1")
                lblMessage.Text = "Account created. You can now sign in.";
        }

        protected void btnLogin_Click(object sender, EventArgs e)
        {
            string email = txtEmail.Text.Trim();

            AuthUser user = UserRepository.Validate(email, txtPassword.Text);
            if (user == null)
            {
                lblMessage.Text = "Invalid email address or password.";
                return;
            }

            Session.Clear();
            Session["UserId"] = user.UserId;
            Session["UserName"] = user.FullName;
            Session["UserEmail"] = email.ToLowerInvariant();
            Session["UserRole"] = user.Role;

            Response.Redirect(ResolveUrl("~/Default.aspx"), false);
            Context.ApplicationInstance.CompleteRequest();
        }
    }
}
