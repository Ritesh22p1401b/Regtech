<%@ Page Title="Verify sign-in" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeBehind="Verify.aspx.cs" Inherits="Regtech.Account.Verify" %>

<asp:Content ID="BodyContent" ContentPlaceHolderID="MainContent" runat="server">
    <h2 class="mt-3">Verify sign-in</h2>
    <p class="text-muted">Enter the 6-digit code from your authenticator app, or one of your recovery codes. Each code works once.</p>
    <asp:Panel runat="server" DefaultButton="VerifyButton" CssClass="col-md-5">
        <div class="mb-3">
            <asp:Label runat="server" AssociatedControlID="Code" CssClass="form-label">Code</asp:Label>
            <asp:TextBox runat="server" ID="Code" CssClass="form-control" autocomplete="one-time-code" MaxLength="32" />
        </div>
        <asp:Button runat="server" ID="VerifyButton" Text="Verify" CssClass="btn btn-primary" OnClick="Verify_Click" />
        <a href="/Account/Login" class="btn btn-link">Start again</a>
    </asp:Panel>
</asp:Content>
