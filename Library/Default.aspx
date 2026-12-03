<%@ Page Title="Regulatory library" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeBehind="Default.aspx.cs" Inherits="Regtech.Library.Default" %>

<asp:Content ID="BodyContent" ContentPlaceHolderID="MainContent" runat="server">
    <h2 class="mt-3">Regulatory library</h2>
    <p class="text-muted">Official RBI and ICAI sources, by version. A version applies to an entity only if it is
       published, its stated scope includes the entity's category, and the date falls within its effective dates.
       The library records what sources say; it does not interpret them.</p>

    <asp:Panel runat="server" ID="CuratorLinks" CssClass="mb-3">
        <asp:HyperLink runat="server" ID="NewDocumentLink" NavigateUrl="/Library/NewDocument" CssClass="btn btn-outline-primary btn-sm" Text="Add document" />
        <asp:HyperLink runat="server" ID="ReviewLink" NavigateUrl="/Library/Review" CssClass="btn btn-outline-primary btn-sm" Text="Review queue" />
        <asp:Button runat="server" ID="ImportButton" Text="Import starter catalogue (drafts)" CssClass="btn btn-outline-secondary btn-sm" OnClick="Import_Click" />
    </asp:Panel>

    <asp:Panel runat="server" DefaultButton="SearchButton" CssClass="row g-2 align-items-end mb-3">
        <div class="col-md-4">
            <asp:Label runat="server" AssociatedControlID="SearchText" CssClass="form-label">Title, reference or clause text</asp:Label>
            <asp:TextBox runat="server" ID="SearchText" CssClass="form-control" MaxLength="200" />
        </div>
        <div class="col-md-2">
            <asp:Label runat="server" AssociatedControlID="IssuerFilter" CssClass="form-label">Issuer</asp:Label>
            <asp:DropDownList runat="server" ID="IssuerFilter" CssClass="form-select" />
        </div>
        <div class="col-md-2">
            <asp:Label runat="server" AssociatedControlID="CategoryFilter" CssClass="form-label">Entity category</asp:Label>
            <asp:DropDownList runat="server" ID="CategoryFilter" CssClass="form-select" />
        </div>
        <div class="col-md-2">
            <asp:Label runat="server" AssociatedControlID="AsOf" CssClass="form-label">Status as of</asp:Label>
            <asp:TextBox runat="server" ID="AsOf" TextMode="Date" CssClass="form-control" />
        </div>
        <div class="col-md-1 form-check ms-2">
            <asp:CheckBox runat="server" ID="InForceOnly" Text="In force only" />
        </div>
        <div class="col-md-auto">
            <asp:Button runat="server" ID="SearchButton" Text="Search" CssClass="btn btn-primary" OnClick="Search_Click" />
        </div>
    </asp:Panel>

    <asp:GridView runat="server" ID="ResultsGrid" AutoGenerateColumns="false" CssClass="table table-sm"
        ItemType="Regtech.Application.Library.DocumentSummary" EmptyDataText="No documents match.">
        <Columns>
            <asp:TemplateField HeaderText="Document">
                <ItemTemplate>
                    <a href="/Library/Document?id=<%#: Item.Id %>"><%#: Item.Title %></a>
                    <div class="small text-muted"><%#: Item.ReferenceNumber %></div>
                </ItemTemplate>
            </asp:TemplateField>
            <asp:TemplateField HeaderText="Issuer"><ItemTemplate><%#: Regtech.Code.Display.Name(Item.Issuer) %></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Stated scope"><ItemTemplate><%#: Regtech.Code.Display.List(Item.Categories, "Not recorded") %></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Status on date">
                <ItemTemplate>
                    <%#: Item.StatusOnDate.HasValue ? Regtech.Code.Display.Name(Item.StatusOnDate.Value) : "No published version" %>
                    <div class="small text-muted"><%#: Item.InForceVersionLabel %></div>
                </ItemTemplate>
            </asp:TemplateField>
            <asp:TemplateField HeaderText="Versions">
                <ItemTemplate><%#: Item.VersionCount %><%#: Item.DraftVersionCount > 0 ? " (" + Item.DraftVersionCount + " draft)" : "" %></ItemTemplate>
            </asp:TemplateField>
            <asp:TemplateField HeaderText="Matching clauses"><ItemTemplate><%#: Item.MatchingClauseCount > 0 ? Item.MatchingClauseCount.ToString() : "" %></ItemTemplate></asp:TemplateField>
        </Columns>
    </asp:GridView>
</asp:Content>
