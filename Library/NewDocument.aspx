<%@ Page Title="Add regulatory document" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeBehind="NewDocument.aspx.cs" Inherits="Regtech.Library.NewDocument" %>
<%@ Register Src="~/Library/DocumentForm.ascx" TagPrefix="ra" TagName="DocumentForm" %>

<asp:Content ID="BodyContent" ContentPlaceHolderID="MainContent" runat="server">
    <p class="mt-3"><a href="/Library/">&larr; Regulatory library</a></p>
    <h2>Add regulatory document</h2>
    <p class="text-muted">Record the document as its official source describes it. Versions, scope and clauses are added next.</p>
    <asp:Panel runat="server" DefaultButton="CreateButton" CssClass="col-md-9">
        <ra:DocumentForm runat="server" ID="DocumentFields" />
        <asp:Button runat="server" ID="CreateButton" Text="Add document" CssClass="btn btn-primary mt-3" OnClick="Create_Click" />
    </asp:Panel>
</asp:Content>
