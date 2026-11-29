<%@ Page Title="AI execution log" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeBehind="Logs.aspx.cs" Inherits="Regtech.Admin.AiLogs" %>

<asp:Content ID="BodyContent" ContentPlaceHolderID="MainContent" runat="server">
    <p class="mt-3"><a href="/Admin/Ai/">&larr; AI providers</a></p>
    <h2>AI execution log</h2>
    <p class="text-muted">The latest 200 provider calls, health checks and refusals. Prompts and replies are never stored: each row keeps hashes,
       character and token counts, the data classification, the outcome and a sanitised error.</p>

    <div class="table-responsive">
    <asp:GridView runat="server" ID="LogsGrid" AutoGenerateColumns="false" CssClass="table table-sm small"
        ItemType="Regtech.Application.Ai.AiExecutionLogView" EmptyDataText="No AI calls have been made.">
        <Columns>
            <asp:TemplateField HeaderText="Started (UTC)"><ItemTemplate><%#: Regtech.Code.Display.DateTimeUtc(Item.StartedUtc) %></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Operation"><ItemTemplate><%#: Regtech.Code.Display.Name(Item.Operation) %> · <%#: Item.Purpose %></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Connection / profile"><ItemTemplate><%#: Item.ConnectionName %><br /><%#: Item.ProfileName %></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Model"><ItemTemplate><code><%#: Item.ModelId %></code></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Data"><ItemTemplate><%#: Item.Classification == Regtech.Domain.Ai.AiDataClassifications.None ? "" : Regtech.Code.Display.Name(Item.Classification) %></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Outcome"><ItemTemplate><span class="<%#: Regtech.Code.Display.AiCss(Item.Status) %>"><%#: Regtech.Code.Display.Name(Item.Status) %></span></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Tokens (est. / in / out)"><ItemTemplate><%#: Item.EstimatedInputTokens %> / <%#: Item.InputTokens %> / <%#: Item.OutputTokens %></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="ms"><ItemTemplate><%#: Item.DurationMs %></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="User"><ItemTemplate><%#: Item.UserName %></ItemTemplate></asp:TemplateField>
            <asp:TemplateField HeaderText="Detail"><ItemTemplate><%#: Item.ErrorCategory %> <%#: Item.ErrorMessage %> <%#: Item.FinishReason %></ItemTemplate></asp:TemplateField>
        </Columns>
    </asp:GridView>
    </div>
</asp:Content>
