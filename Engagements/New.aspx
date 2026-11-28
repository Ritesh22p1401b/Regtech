<%@ Page Title="New engagement" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeBehind="New.aspx.cs" Inherits="Regtech.Engagements.New" %>
<%@ Register Src="~/Engagements/EngagementForm.ascx" TagPrefix="ra" TagName="EngagementForm" %>

<asp:Content ID="BodyContent" ContentPlaceHolderID="MainContent" runat="server">
    <h2 class="mt-3">New engagement</h2>
    <p class="text-muted">The engagement starts as a Draft with you as Lead. Add business units in scope and a Reviewer before planning it.</p>
    <asp:Panel runat="server" DefaultButton="CreateButton" CssClass="col-md-10">
        <div class="row g-3 mb-3">
            <div class="col-md-6">
                <asp:Label runat="server" AssociatedControlID="EntityList" CssClass="form-label">Audited entity</asp:Label>
                <asp:DropDownList runat="server" ID="EntityList" CssClass="form-select" />
            </div>
            <div class="col-md-3">
                <asp:Label runat="server" AssociatedControlID="Reference" CssClass="form-label">Reference</asp:Label>
                <asp:TextBox runat="server" ID="Reference" CssClass="form-control" MaxLength="50" />
            </div>
        </div>
        <ra:EngagementForm runat="server" ID="DetailsForm" />
        <asp:Button runat="server" ID="CreateButton" Text="Create engagement" CssClass="btn btn-primary mt-3" OnClick="Create_Click" />
    </asp:Panel>
</asp:Content>
