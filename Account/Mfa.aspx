<%@ Page Title="Multi-factor authentication" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeBehind="Mfa.aspx.cs" Inherits="Regtech.Account.Mfa" %>

<asp:Content ID="BodyContent" ContentPlaceHolderID="MainContent" runat="server">
    <h2 class="mt-3">Multi-factor authentication</h2>

    <asp:PlaceHolder runat="server" ID="RequiredNotice" Visible="false">
        <div class="alert alert-warning">This site requires an authenticator app. Set it up to continue.</div>
    </asp:PlaceHolder>

    <asp:Panel runat="server" ID="CodesPanel" Visible="false">
        <div class="alert alert-success">Multi-factor authentication is on.</div>
        <h3 class="h5">Your recovery codes</h3>
        <p>Each code signs you in once if you lose your phone. Keep them somewhere safe and offline. <strong>They are not shown again.</strong></p>
        <asp:BulletedList runat="server" ID="RecoveryCodesList" CssClass="font-monospace" />
        <p><a href="/" class="btn btn-primary">Continue</a></p>
    </asp:Panel>

    <asp:Panel runat="server" ID="EnrolPanel" Visible="false" DefaultButton="ConfirmButton" CssClass="col-md-7">
        <ol>
            <li>Open an authenticator app on your phone (any app that supports time-based codes).</li>
            <li>Add an account by entering this key manually. Choose a time-based key.
                <div class="font-monospace fs-5 my-2"><asp:Literal runat="server" ID="KeyText" Mode="Encode" /></div>
                <details class="small text-muted mb-2"><summary>Set-up link (for apps or tools that accept one)</summary>
                    <code class="text-break"><asp:Literal runat="server" ID="UriText" Mode="Encode" /></code></details>
            </li>
            <li>Enter the 6-digit code the app shows.</li>
        </ol>
        <div class="mb-3">
            <asp:Label runat="server" AssociatedControlID="ConfirmCode" CssClass="form-label">Code</asp:Label>
            <asp:TextBox runat="server" ID="ConfirmCode" CssClass="form-control" autocomplete="one-time-code" MaxLength="16" />
        </div>
        <asp:Button runat="server" ID="ConfirmButton" Text="Turn on" CssClass="btn btn-primary" OnClick="Confirm_Click" />
    </asp:Panel>

    <asp:Panel runat="server" ID="EnabledPanel" Visible="false" DefaultButton="DisableButton" CssClass="col-md-5">
        <p><asp:Literal runat="server" ID="EnabledText" Mode="Encode" /></p>
        <h3 class="h5">Turn off or move to a new phone</h3>
        <p class="text-muted small">Turning it off needs your password and a current code or a recovery code. If the site requires
           multi-factor authentication, you set it up again straight away.</p>
        <div class="mb-3">
            <asp:Label runat="server" AssociatedControlID="DisablePassword" CssClass="form-label">Password</asp:Label>
            <asp:TextBox runat="server" ID="DisablePassword" TextMode="Password" CssClass="form-control" autocomplete="current-password" />
        </div>
        <div class="mb-3">
            <asp:Label runat="server" AssociatedControlID="DisableCode" CssClass="form-label">Code or recovery code</asp:Label>
            <asp:TextBox runat="server" ID="DisableCode" CssClass="form-control" autocomplete="one-time-code" MaxLength="32" />
        </div>
        <asp:Button runat="server" ID="DisableButton" Text="Turn off" CssClass="btn btn-outline-danger" OnClick="Disable_Click" />
    </asp:Panel>
</asp:Content>
