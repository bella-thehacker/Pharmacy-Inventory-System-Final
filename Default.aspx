
<%@ Page Title="Dashboard" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeBehind="Default.aspx.cs" Inherits="Pharmacy_Inventory_System._Default" %>

<asp:Content ID="Content1" ContentPlaceHolderID="MainContent" runat="server">

<div class="dashboard-page container-fluid">

    <!-- DASHBOARD HEADER -->
    <div class="dashboard-header">
        <div>
            <h1>Dashboard Overview</h1>
            <p>Welcome to PharmaTrack Pharmacy Inventory Management System.</p>
        </div>

        <div class="dashboard-date">
            <asp:Label ID="lblCurrentDate" runat="server" />
        </div>
    </div>

  
    <!-- MAIN STATISTICS -->
    <div class="row g-4 mb-4">

        <div class="col-xl-3 col-md-6">
            <div class="dashboard-stat">
                <div class="stat-top">
                    <span class="stat-label">TOTAL MEDICINES</span>
                    <div class="stat-icon icon-teal">💊</div>
                </div>
                <div class="stat-value">
                    <asp:Label ID="lblTotalMedicines" runat="server" Text="8" />
                </div>
                <span class="stat-description">Registered medicine types</span>
            </div>
        </div>

        <div class="col-xl-3 col-md-6">
            <div class="dashboard-stat">
                <div class="stat-top">
                    <span class="stat-label">TOTAL SUPPLIERS</span>
                    <div class="stat-icon icon-blue">🚚</div>
                </div>
                <div class="stat-value">
                    <asp:Label ID="lblTotalSuppliers" runat="server" Text="4" />
                </div>
                <span class="stat-description">Approved  suppliers</span>
            </div>
        </div>

        <div class="col-xl-3 col-md-6">
            <div class="dashboard-stat">
                <div class="stat-top">
                    <span class="stat-label">LOW STOCK ITEMS</span>
                    <div class="stat-icon icon-orange">⚠</div>
                </div>
                <div class="stat-value">
                    <asp:Label ID="lblLowStock" runat="server" Text="0" />
                </div>
                <span class="stat-description">Medicines needing restocking</span>
            </div>
        </div>

        <div class="col-xl-3 col-md-6">
            <div class="dashboard-stat">
                <div class="stat-top">
                    <span class="stat-label">EXPIRING BATCHES</span>
                    <div class="stat-icon icon-red">⌛</div>
                </div>
                <div class="stat-value">
                    <asp:Label ID="lblExpiringMedicines" runat="server" Text="0" />
                </div>
                <span class="stat-description">Batches nearing expiry</span>
            </div>
        </div>

    </div>

    <!-- SALES SUMMARY -->
    <div class="row g-4 mb-4">

        <div class="col-xl-4 col-md-6">
            <div class="dashboard-stat">
                <div class="stat-top">
                    <span class="stat-label"> SALES</span>
                    <div class="stat-icon icon-teal">🛒</div>
                </div>
                <!-- SALES -->
                <div class="stat-value">KSh <asp:Label ID="lblSalesTotal" runat="server" Text="0.00" /></div>
                <span class="stat-description"><asp:Label ID="lblSalesCount" runat="server" Text="0" /> transactions recorded</span>
            </div>
        </div>

        <div class="col-xl-4 col-md-6">
            <div class="dashboard-stat">
                <div class="stat-top">
                    <span class="stat-label">AVERAGE SALE</span>
                    <div class="stat-icon icon-blue">📊</div>
                </div>
                <!-- AVERAGE SALE -->
                <div class="stat-value">KSh <asp:Label ID="lblAverageSale" runat="server" Text="0.00" /></div>
                <span class="stat-description">Average transaction</span>

            </div>
        </div>

        <div class="col-xl-4 col-md-6">
            <div class="dashboard-stat">
                <div class="stat-top">
                    <span class="stat-label">PURCHASE VALUE</span>
                    <div class="stat-icon icon-orange">📦</div>
                </div>
                <!-- PURCHASE VALUE -->
                <div class="stat-value">KSh <asp:Label ID="lblPurchaseValue" runat="server" Text="0.00" /></div>
                <span class="stat-description"><asp:Label ID="lblPurchaseCount" runat="server" Text="0" /> purchase records</span>
            </div>
        </div>

    </div>

    <!-- RECENT SALES AND ALERTS -->
    <div class="row g-4 mb-4">

        <!-- RECENT SALES -->
        <div class="col-lg-7">
            <div class="dashboard-panel">

                <div class="panel-heading">
                    <h4>Recent Sales</h4>
                    <p class="panel-description">
                        Latest  pharmacy transactions
                    </p>
                </div>

                <div class="table-responsive">
                    <asp:GridView ID="gvRecentSales" runat="server"
                        CssClass="table table-hover align-middle dashboard-table"
                        AutoGenerateColumns="False"
                        GridLines="None"
                        EmptyDataText="No sales transactions recorded yet.">

                        <Columns>

                            <asp:BoundField DataField="SaleID"
                                HeaderText="Sale ID" />

                            <asp:BoundField DataField="SaleDate"
                                HeaderText="Date"
                                DataFormatString="{0:dd MMM yyyy}" />

                            <asp:BoundField DataField="Customer"
                                HeaderText="Customer" />

                            <asp:BoundField DataField="TotalAmount"
                                HeaderText="Amount (KSh)"
                                DataFormatString="{0:N2}" />

                        </Columns>

                    </asp:GridView>
                </div>

            </div>
        </div>

        <!-- INVENTORY ALERTS -->
        <div class="col-lg-5">
            <div class="dashboard-panel">

                <div class="panel-heading">
                    <h4>Inventory Alerts</h4>
                    <p class="panel-description">
                        Important stock notifications
                    </p>
                </div>

                <asp:Repeater ID="rptAlerts" runat="server">
                    <ItemTemplate>
                        <div class="alert-item">
                            <div class="alert-dot <%# Eval("Level") %>"></div>
                            <div class="alert-content">
                                <strong><%# Eval("Title") %></strong>
                                <span><%# Eval("Message") %></span>
                            </div>
                        </div>
                    </ItemTemplate>
                </asp:Repeater>


            </div>
        </div>

    </div>

    <!-- QUICK ACTIONS -->
    <div class="dashboard-panel quick-actions-panel">

        <div class="panel-heading">
            <h4>Quick Actions</h4>
            <p class="panel-description">
                Quickly access important pharmacy functions
            </p>
        </div>

        <div class="row g-3">

            <div class="col-xl-3 col-md-6">
                <a href="<%= ResolveUrl("~/Medicines.aspx") %>" class="quick-action">
                    <span class="quick-action-icon">💊</span>
                    <span>Add / Manage Medicines</span>
                </a>
            </div>

            <div class="col-xl-3 col-md-6">
                <a href="<%= ResolveUrl("~/Suppliers.aspx") %>" class="quick-action">
                    <span class="quick-action-icon">🚚</span>
                    <span>Manage Suppliers</span>
                </a>
            </div>

            <div class="col-xl-3 col-md-6">
                <a href="<%= ResolveUrl("~/Purchases.aspx") %>" class="quick-action">
                    <span class="quick-action-icon">📦</span>
                    <span>Record Purchase</span>
                </a>
            </div>

            <div class="col-xl-3 col-md-6">
                <a href="<%= ResolveUrl("~/Sales.aspx") %>" class="quick-action">
                    <span class="quick-action-icon">🛒</span>
                    <span>Record Sale</span>
                </a>
            </div>

        </div>

    </div>

</div>

</asp:Content>
