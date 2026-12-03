<%@ Page Title="Sign in" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeBehind="Login.aspx.cs" Inherits="Regtech.Account.Login" %>

<asp:Content ID="BodyContent" ContentPlaceHolderID="MainContent" runat="server">
    <h2 class="h4 mb-1">Sign in</h2>
    <p class="text-muted mb-4">Use the account your organisation administrator created for you.</p>
    <asp:Panel runat="server" DefaultButton="SignInButton">
        <div class="mb-3">
            <asp:Label runat="server" AssociatedControlID="Email" CssClass="form-label">Email</asp:Label>
            <asp:TextBox runat="server" ID="Email" TextMode="Email" CssClass="form-control" autocomplete="username" MaxLength="256" />
        </div>
        <div class="mb-4">
            <asp:Label runat="server" AssociatedControlID="Password" CssClass="form-label">Password</asp:Label>
            <asp:TextBox runat="server" ID="Password" TextMode="Password" CssClass="form-control" autocomplete="current-password" />
        </div>
        <asp:Button runat="server" ID="SignInButton" Text="Sign in" CssClass="btn btn-primary w-100" OnClick="SignIn_Click" />
    </asp:Panel>
    <p class="mt-4 mb-0 small text-muted">There is no self-registration. If your authenticator is lost, a platform administrator can reset it.</p>
</asp:Content>
