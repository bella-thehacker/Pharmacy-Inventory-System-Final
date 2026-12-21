using System;
using System.Web;
using System.Web.UI;

namespace Pharmacy_Inventory_System
{
    public partial class SiteMaster : MasterPage
    {
        protected void Page_Init(object sender, EventArgs e)
        {
            // Never let the browser cache signed-in pages (stops "Back" showing them after sign-out).
            Response.Cache.SetCacheability(HttpCacheability.NoCache);
            Response.Cache.SetNoStore();

            string page = Page.AppRelativeVirtualPath.ToLowerInvariant();   // e.g. "~/medicines.aspx"
            bool isAccountPage = page.StartsWith("~/account/");
            bool signedIn = Session["UserId"] != null;

            // Signed-out visitors may only see Login and Register.
            if (!signedIn && !isAccountPage)
                Response.Redirect("~/Account/Login.aspx", true);

            // Staff Management is admin-only.
            if (signedIn && page == "~/adminstaff.aspx" && !IsAdmin())
                Response.Redirect("~/Default.aspx", true);
        }

        protected void Page_Load(object sender, EventArgs e)
        {
            string page = Page.AppRelativeVirtualPath.ToLowerInvariant();
            bool onLoginPage = page == "~/account/login.aspx";
            bool signedIn = Session["UserId"] != null;

            // The login page shows only the brand and the Sign In link.
            phNavlinks.Visible = signedIn && !onLoginPage;
            liProfile.Visible = signedIn && !onLoginPage;
            liSignIn.Visible = !signedIn || onLoginPage;
            liAdminPanel.Visible = signedIn && !onLoginPage && IsAdmin();

            if (signedIn)
            {
                lblProfileName.Text = HttpUtility.HtmlEncode(Convert.ToString(Session["UserName"]));
                lblProfileRole.Text = HttpUtility.HtmlEncode(Convert.ToString(Session["UserRole"]));
                lblProfileEmail.Text = HttpUtility.HtmlEncode(Convert.ToString(Session["UserEmail"]));
            }
        }


        protected void lnkLogout_Click(object sender, EventArgs e)
        {
            Session.Clear();
            Session.Abandon();
            Response.Redirect("~/Account/Login.aspx");
        }

        private bool IsAdmin()
        {
            return string.Equals(Convert.ToString(Session["UserRole"]), "Admin", StringComparison.OrdinalIgnoreCase);
        }
    }
}
