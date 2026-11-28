<%@ Page Title="Members" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeBehind="Members.aspx.cs" Inherits="Regtech.Org.Members" %>

<asp:Content ID="BodyContent" ContentPlaceHolderID="MainContent" runat="server">
    <h2 class="mt-3">Members of <asp:Literal runat="server" ID="OrganisationName" Mode="Encode" /></h2>

    <asp:GridView runat="server" ID="MembersGrid" AutoGenerateColumns="false" CssClass="table table-sm"
        ItemType="Regtech.Application.MemberView" DataKeyNames="MemberId" OnSelectedIndexChanged="MembersGrid_SelectedIndexChanged">
        <Columns>
            <asp:BoundField DataField="DisplayName" HeaderText="Name" />
            <asp:BoundField DataField="Email" HeaderText="Email" />
            <asp:TemplateField HeaderText="Roles"><ItemTemplate><%#: Regtech.Code.Display.Roles(Item.Roles) %></ItemTemplate></asp:TemplateField>
            <asp:CheckBoxField DataField="IsActive" HeaderText="Active" />
            <asp:CommandField ShowSelectButton="true" SelectText="Edit" />
        </Columns>
    </asp:GridView>

    <asp:Panel runat="server" ID="EditPanel" Visible="false" CssClass="card card-body mb-4">
        <h3 class="h5">Edit <asp:Literal runat="server" ID="EditName" Mode="Encode" /></h3>
        <asp:CheckBoxList runat="server" ID="EditRoles" RepeatColumns="2" CssClass="mb-2" />
        <asp:CheckBox runat="server" ID="EditActive" Text=" Active member" CssClass="mb-2 d-block" />
        <div>
            <asp:Button runat="server" ID="SaveMemberButton" Text="Save member" CssClass="btn btn-primary" OnClick="SaveMember_Click" />
        </div>
    </asp:Panel>

    <asp:Panel runat="server" ID="AddPanel" DefaultButton="AddButton">
        <h3 class="mt-4">Add member</h3>
        <p class="text-muted">An existing account is added as-is; a new account needs a display name and initial password.</p>
        <div class="row g-3 col-md-8">
            <div class="col-md-6">
                <asp:Label runat="server" AssociatedControlID="Email" CssClass="form-label">Email</asp:Label>
                <asp:TextBox runat="server" ID="Email" TextMode="Email" CssClass="form-control" MaxLength="256" />
            </div>
            <div class="col-md-6">
                <asp:Label runat="server" AssociatedControlID="DisplayName" CssClass="form-label">Display name</asp:Label>
                <asp:TextBox runat="server" ID="DisplayName" CssClass="form-control" MaxLength="200" />
            </div>
            <div class="col-md-6">
                <asp:Label runat="server" AssociatedControlID="InitialPassword" CssClass="form-label">Initial password</asp:Label>
                <asp:TextBox runat="server" ID="InitialPassword" TextMode="Password" CssClass="form-control" autocomplete="new-password" />
            </div>
            <div class="col-12">
                <asp:CheckBoxList runat="server" ID="NewRoles" RepeatColumns="2" />
            </div>
            <div class="col-12">
                <asp:Button runat="server" ID="AddButton" Text="Add member" CssClass="btn btn-primary" OnClick="Add_Click" />
            </div>
        </div>
    </asp:Panel>
</asp:Content>
