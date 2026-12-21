using System;
using System.Web;
using Pharmacy_Inventory_System.Data;

namespace Pharmacy_Inventory_System.Account
{
    public partial class Register : System.Web.UI.Page
    {
        protected void Page_Load(object sender, EventArgs e)
        {
            // Open only for the very first account, or to a signed-in admin afterwards.
            if (UserRepository.AnyUsers() && !(CurrentUser.IsSignedIn && CurrentUser.IsAdmin))
            {
                Response.Redirect("~/Account/Login.aspx", false);
                Context.ApplicationInstance.CompleteRequest();
            }
        }

        protected void btnRegister_Click(object sender, EventArgs e)
        {
            string fullName = txtFullName.Text.Trim();
            string email = txtEmail.Text.Trim();
            string password = txtPassword.Text;

            if (fullName.Length == 0) { Show("Enter your full name."); return; }
            if (email.Length == 0 || !email.Contains("@")) { Show("Enter a valid email address."); return; }
            if (password.Length < 8) { Show("Password must be at least 8 characters."); return; }
            if (password != txtConfirmPassword.Text) { Show("Passwords do not match."); return; }

            // First account becomes Admin (1); later accounts are Staff (3).
            byte roleId = UserRepository.AnyUsers() ? (byte)3 : (byte)1;

            int id = UserRepository.Create(email, fullName, password, roleId);
            if (id < 0) { Show("An account with this email already exists."); return; }

            if (CurrentUser.IsSignedIn)
            {
                // An admin added a staff account: stay here and confirm.
                txtFullName.Text = txtEmail.Text = "";
                Show("Staff account created for " + email + ".");
            }
            else
            {
                Response.Redirect("~/Account/Login.aspx?registered=1", false);
                Context.ApplicationInstance.CompleteRequest();
            }
        }

        private void Show(string text)
        {
            lblMessage.Text = HttpUtility.HtmlEncode(text);
        }
    }
}
