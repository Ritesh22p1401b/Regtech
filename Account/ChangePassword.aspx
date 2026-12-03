<%@ Page Title="Change password" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeBehind="ChangePassword.aspx.cs" Inherits="Regtech.Account.ChangePassword" %>

<asp:Content ID="BodyContent" ContentPlaceHolderID="MainContent" runat="server">
    <h2 class="mt-3">Change password</h2>
    <p class="text-muted">At least 12 characters, with upper- and lower-case letters, a digit and a symbol. Changing your password signs you out everywhere.</p>
    <asp:Panel runat="server" DefaultButton="ChangeButton" CssClass="col-md-5">
        <div class="mb-3">
            <asp:Label runat="server" AssociatedControlID="CurrentPassword" CssClass="form-label">Current password</asp:Label>
            <asp:TextBox runat="server" ID="CurrentPassword" TextMode="Password" CssClass="form-control" autocomplete="current-password" />
        </div>
        <div class="mb-3">
            <asp:Label runat="server" AssociatedControlID="NewPassword" CssClass="form-label">New password</asp:Label>
            <asp:TextBox runat="server" ID="NewPassword" TextMode="Password" CssClass="form-control" autocomplete="new-password" />
        </div>
        <div class="mb-3">
            <asp:Label runat="server" AssociatedControlID="ConfirmPassword" CssClass="form-label">Confirm new password</asp:Label>
            <asp:TextBox runat="server" ID="ConfirmPassword" TextMode="Password" CssClass="form-control" autocomplete="new-password" />
        </div>
        <asp:Button runat="server" ID="ChangeButton" Text="Change password" CssClass="btn btn-primary" OnClick="Change_Click" />
    </asp:Panel>
</asp:Content>
