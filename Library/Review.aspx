<%@ Page Title="Library review queue" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeBehind="Review.aspx.cs" Inherits="Regtech.Library.Review" %>

<asp:Content ID="BodyContent" ContentPlaceHolderID="MainContent" runat="server">
    <p class="mt-3"><a href="/Library/">&larr; Regulatory library</a></p>
    <h2>Review queue</h2>
    <p class="text-muted">Items you prepared are marked: another reviewer must review them.</p>

    <h3 class="h5">Draft versions (<asp:Literal runat="server" ID="VersionCount" />)</h3>
    <asp:GridView runat="server" ID="VersionsGrid" AutoGenerateColumns="false" CssClass="table table-sm"
        ItemType="Regtech.Application.Library.ReviewItem" EmptyDataText="None.">
        <Columns>
            <asp:TemplateField HeaderText="Version"><ItemTemplate><a href="/Library/Version?id=<%#: Item.Id %>"><%#: Item.Title %></a></ItemTemplate></asp:TemplateField>
            <asp:BoundField DataField="Context" HeaderText="Reference" />
            <asp:TemplateField HeaderText=""><ItemTemplate><%#: Item.IsOwnWork ? "Your own work" : "" %></ItemTemplate></asp:TemplateField>
        </Columns>
    </asp:GridView>

    <h3 class="h5">Clauses to verify (<asp:Literal runat="server" ID="ClauseCount" />)</h3>
    <asp:GridView runat="server" ID="ClausesGrid" AutoGenerateColumns="false" CssClass="table table-sm"
        ItemType="Regtech.Application.Library.ReviewItem" EmptyDataText="None.">
        <Columns>
            <asp:TemplateField HeaderText="Clause"><ItemTemplate><a href="/Library/Clause?id=<%#: Item.Id %>"><%#: Item.Title %></a></ItemTemplate></asp:TemplateField>
            <asp:BoundField DataField="Context" HeaderText="Document version" />
            <asp:TemplateField HeaderText=""><ItemTemplate><%#: Item.IsOwnWork ? "Your own work" : "" %></ItemTemplate></asp:TemplateField>
        </Columns>
    </asp:GridView>

    <h3 class="h5">Proposed obligations (<asp:Literal runat="server" ID="ObligationCount" />)</h3>
    <asp:GridView runat="server" ID="ObligationsGrid" AutoGenerateColumns="false" CssClass="table table-sm"
        ItemType="Regtech.Application.Library.ReviewItem" EmptyDataText="None.">
        <Columns>
            <asp:TemplateField HeaderText="Statement"><ItemTemplate><a href="/Library/Obligation?id=<%#: Item.Id %>"><%#: Item.Title %></a></ItemTemplate></asp:TemplateField>
            <asp:BoundField DataField="Context" HeaderText="Document version" />
            <asp:TemplateField HeaderText=""><ItemTemplate><%#: Item.IsOwnWork ? "Your own work" : "" %></ItemTemplate></asp:TemplateField>
        </Columns>
    </asp:GridView>
</asp:Content>
