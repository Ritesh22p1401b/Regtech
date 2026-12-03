<%@ Page Title="First-run setup" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeBehind="Setup.aspx.cs" Inherits="Regtech.Setup" %>

<asp:Content ID="BodyContent" ContentPlaceHolderID="MainContent" runat="server">
    <h2 class="mt-3">First-run setup</h2>
    <p>Create the first platform administrator. This page works only from the server itself, only while
       <code>ReguAudit.FirstRunSetupEnabled</code> is true, and only until the first account exists.</p>
    <p class="text-muted">Platform administrators provision organisations. They cannot see any organisation's engagements.</p>
    <asp:Panel runat="server" DefaultButton="CreateButton" CssClass="col-md-5">
        <div class="mb-3">
            <asp:Label runat="server" AssociatedControlID="Email" CssClass="form-label">Email</asp:Label>
            <asp:TextBox runat="server" ID="Email" TextMode="Email" CssClass="form-control" MaxLength="256" autocomplete="username" />
        </div>
        <div class="mb-3">
            <asp:Label runat="server" AssociatedControlID="DisplayName" CssClass="form-label">Display name</asp:Label>
            <asp:TextBox runat="server" ID="DisplayName" CssClass="form-control" MaxLength="200" />
        </div>
        <div class="mb-3">
            <asp:Label runat="server" AssociatedControlID="Password" CssClass="form-label">Password</asp:Label>
            <asp:TextBox runat="server" ID="Password" TextMode="Password" CssClass="form-control" autocomplete="new-password" />
        </div>
        <div class="mb-3">
            <asp:Label runat="server" AssociatedControlID="ConfirmPassword" CssClass="form-label">Confirm password</asp:Label>
            <asp:TextBox runat="server" ID="ConfirmPassword" TextMode="Password" CssClass="form-control" autocomplete="new-password" />
        </div>
        <asp:Button runat="server" ID="CreateButton" Text="Create administrator" CssClass="btn btn-primary" OnClick="Create_Click" />
    </asp:Panel>
</asp:Content>
