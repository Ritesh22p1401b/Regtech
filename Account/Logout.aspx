<%@ Page Title="Sign out" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeBehind="Logout.aspx.cs" Inherits="Regtech.Account.Logout" %>

<asp:Content ID="BodyContent" ContentPlaceHolderID="MainContent" runat="server">
    <h2 class="mt-3">Sign out</h2>
    <p>Sign out of ReguAudit AI on this browser?</p>
    <asp:Button runat="server" ID="SignOutButton" Text="Sign out" CssClass="btn btn-primary" OnClick="SignOut_Click" />
</asp:Content>
