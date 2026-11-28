<%@ Page Title="Sign in" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeBehind="Login.aspx.cs" Inherits="Regtech.Account.Login" %>

<asp:Content ID="BodyContent" ContentPlaceHolderID="MainContent" runat="server">
    <h2 class="mt-3">Sign in</h2>
    <asp:Panel runat="server" DefaultButton="SignInButton" CssClass="col-md-5">
        <div class="mb-3">
            <asp:Label runat="server" AssociatedControlID="Email" CssClass="form-label">Email</asp:Label>
            <asp:TextBox runat="server" ID="Email" TextMode="Email" CssClass="form-control" autocomplete="username" MaxLength="256" />
        </div>
        <div class="mb-3">
            <asp:Label runat="server" AssociatedControlID="Password" CssClass="form-label">Password</asp:Label>
            <asp:TextBox runat="server" ID="Password" TextMode="Password" CssClass="form-control" autocomplete="current-password" />
        </div>
        <asp:Button runat="server" ID="SignInButton" Text="Sign in" CssClass="btn btn-primary" OnClick="SignIn_Click" />
    </asp:Panel>
    <p class="mt-3 text-muted">Accounts are created by your organisation administrator. There is no self-registration.</p>
</asp:Content>
