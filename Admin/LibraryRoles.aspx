<%@ Page Title="Library roles" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeBehind="LibraryRoles.aspx.cs" Inherits="Regtech.Admin.LibraryRoles" %>

<asp:Content ID="BodyContent" ContentPlaceHolderID="MainContent" runat="server">
    <p class="mt-3"><a href="/Admin/Organisations">&larr; Platform administration</a></p>
    <h2>Regulatory library roles</h2>
    <p class="text-muted">Librarians prepare documents, versions, clauses and obligation proposals. Reviewers verify clauses,
       publish versions, record repeals and approve obligations, but never their own work.
       These roles are platform-wide: the library is shared by every organisation.</p>

    <asp:GridView runat="server" ID="HoldersGrid" AutoGenerateColumns="false" CssClass="table table-sm"
        ItemType="Regtech.Application.Library.LibraryRoleHolder" EmptyDataText="No one holds a library role yet."
        OnRowCommand="Holders_RowCommand">
        <Columns>
            <asp:BoundField DataField="DisplayName" HeaderText="Name" />
            <asp:BoundField DataField="Email" HeaderText="Email" />
            <asp:TemplateField HeaderText="Role"><ItemTemplate><%#: Regtech.Code.Display.Name(Item.Role) %></ItemTemplate></asp:TemplateField>
            <asp:TemplateField>
                <ItemTemplate>
                    <asp:LinkButton runat="server" CommandName="Revoke" CommandArgument='<%#: Item.UserId + "|" + Item.Role %>' Text="Revoke" CssClass="btn btn-link btn-sm p-0" />
                </ItemTemplate>
            </asp:TemplateField>
        </Columns>
    </asp:GridView>

    <asp:Panel runat="server" DefaultButton="GrantButton" CssClass="row g-2 col-md-9 align-items-end">
        <h3 class="h5">Grant a role</h3>
        <div class="col-md-6">
            <asp:Label runat="server" AssociatedControlID="GrantEmail" CssClass="form-label">Existing user's email</asp:Label>
            <asp:TextBox runat="server" ID="GrantEmail" TextMode="Email" CssClass="form-control" MaxLength="256" />
        </div>
        <div class="col-md-4">
            <asp:Label runat="server" AssociatedControlID="GrantRole" CssClass="form-label">Role</asp:Label>
            <asp:DropDownList runat="server" ID="GrantRole" CssClass="form-select" />
        </div>
        <div class="col-md-2"><asp:Button runat="server" ID="GrantButton" Text="Grant" CssClass="btn btn-primary" OnClick="Grant_Click" /></div>
    </asp:Panel>
</asp:Content>
