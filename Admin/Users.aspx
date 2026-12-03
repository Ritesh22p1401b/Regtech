<%@ Page Title="Users and sign-in security" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeBehind="Users.aspx.cs" Inherits="Regtech.Admin.Users" %>

<asp:Content ID="BodyContent" ContentPlaceHolderID="MainContent" runat="server">
    <p class="mt-3"><a href="/Admin/Organisations">&larr; Platform administration</a></p>
    <h2>Users and sign-in security</h2>
    <p class="text-muted">Resetting multi-factor authentication removes the user's authenticator and recovery codes and ends their
       sessions; they set it up again at the next sign-in. Use it for a lost phone or after restoring onto a new server.
       You cannot reset your own.</p>

    <asp:GridView runat="server" ID="UsersGrid" AutoGenerateColumns="false" CssClass="table table-sm"
        ItemType="Regtech.Application.Platform.UserSecuritySummary" EmptyDataText="No users."
        OnRowCommand="Users_RowCommand">
        <Columns>
            <asp:BoundField DataField="DisplayName" HeaderText="Name" />
            <asp:BoundField DataField="Email" HeaderText="Email" />
            <asp:TemplateField HeaderText="MFA"><ItemTemplate><%#: Item.MfaEnabled ? "On" : "Off" %></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Locked until (UTC)"><ItemTemplate><%#: Item.LockedOutUntilUtc.HasValue ? Item.LockedOutUntilUtc.Value.ToString("yyyy-MM-dd HH:mm") : "" %></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Platform administrator"><ItemTemplate><%#: Item.PlatformAdministrator ? "Yes" : "" %></ItemTemplate></asp:TemplateField>
            <asp:TemplateField>
                <ItemTemplate>
                    <asp:Button runat="server" CommandName="ResetMfa" CommandArgument='<%#: Item.UserId %>' Text="Reset MFA"
                        Visible='<%# Item.MfaEnabled %>' CssClass="btn btn-outline-danger btn-sm" />
                </ItemTemplate>
            </asp:TemplateField>
        </Columns>
    </asp:GridView>
</asp:Content>
