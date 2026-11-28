<%@ Page Title="My organisations" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeBehind="Default.aspx.cs" Inherits="Regtech._Default" %>

<asp:Content ID="BodyContent" ContentPlaceHolderID="MainContent" runat="server">
    <main>
        <h2 class="mt-3">My organisations</h2>
        <asp:Repeater runat="server" ID="OrganisationsList" ItemType="Regtech.Application.MyOrganisation">
            <HeaderTemplate><table class="table"><thead><tr><th>Organisation</th><th>Your roles</th><th></th></tr></thead><tbody></HeaderTemplate>
            <ItemTemplate>
                <tr>
                    <td><%#: Item.Name %></td>
                    <td><%#: Regtech.Code.Display.Roles(Item.Roles) %></td>
                    <td>
                        <a href="/Engagements/List?org=<%#: Item.OrganisationId %>">Engagements</a> |
                        <a href="/Org/Entities?org=<%#: Item.OrganisationId %>">Entities and units</a> |
                        <a href="/Org/Members?org=<%#: Item.OrganisationId %>">Members</a>
                    </td>
                </tr>
            </ItemTemplate>
            <FooterTemplate></tbody></table></FooterTemplate>
        </asp:Repeater>
        <asp:PlaceHolder runat="server" ID="NoOrganisations" Visible="false">
            <p>You are not an active member of any organisation. Ask your organisation administrator for access.</p>
        </asp:PlaceHolder>
    </main>
</asp:Content>
