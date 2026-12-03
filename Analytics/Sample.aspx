<%@ Page Title="Sample" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeBehind="Sample.aspx.cs" Inherits="Regtech.Analytics.SamplePage" %>

<asp:Content ID="BodyContent" ContentPlaceHolderID="MainContent" runat="server">
    <p class="mt-3"><asp:HyperLink runat="server" ID="BackLink" Text="&larr; Analytics" /></p>
    <h2><asp:Literal runat="server" ID="HeadingText" Mode="Encode" /></h2>
    <asp:PlaceHolder runat="server" ID="StatusMessage"><div class="alert alert-success"><asp:Literal runat="server" ID="StatusMessageText" Mode="Encode" /></div></asp:PlaceHolder>
    <asp:Panel runat="server" ID="ReproPanel"><asp:Literal runat="server" ID="ReproText" Mode="Encode" /></asp:Panel>

    <dl class="row small">
        <dt class="col-sm-3">Population</dt><dd class="col-sm-9"><asp:HyperLink runat="server" ID="ImportLink" /> <asp:Literal runat="server" ID="PopulationText" Mode="Encode" /></dd>
        <dt class="col-sm-3">Method</dt><dd class="col-sm-9"><asp:Literal runat="server" ID="MethodText" Mode="Encode" /></dd>
        <dt class="col-sm-3">Selection</dt><dd class="col-sm-9"><asp:Literal runat="server" ID="SelectionText" Mode="Encode" /></dd>
        <dt class="col-sm-3">Rationale</dt><dd class="col-sm-9"><asp:Literal runat="server" ID="RationaleText" Mode="Encode" /></dd>
        <dt class="col-sm-3">Hashes and versions</dt><dd class="col-sm-9"><code><asp:Literal runat="server" ID="HashText" Mode="Encode" /></code></dd>
        <dt class="col-sm-3">Drawn</dt><dd class="col-sm-9"><asp:Literal runat="server" ID="DrawnText" Mode="Encode" /></dd>
    </dl>

    <asp:GridView runat="server" ID="RowsGrid" AutoGenerateColumns="false" CssClass="table table-sm" GridLines="None" EmptyDataText="Nothing was selected.">
        <Columns>
            <asp:BoundField DataField="Sequence" HeaderText="#" />
            <asp:TemplateField HeaderText="Stratum"><ItemTemplate><%#: Regtech.Code.Display.Name(Eval("Stratum")) %></ItemTemplate></asp:TemplateField>
            <asp:BoundField DataField="RowNumber" HeaderText="Source row" />
            <asp:BoundField DataField="TransactionKey" HeaderText="Key" />
            <asp:BoundField DataField="Amount" HeaderText="Amount" DataFormatString="{0:N2}" />
        </Columns>
    </asp:GridView>
    <p class="small text-muted">Test each selected item in a workpaper. The sample records what was selected and why; it does not record results.</p>
</asp:Content>
