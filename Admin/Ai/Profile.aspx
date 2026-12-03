<%@ Page Title="AI model profile" Language="C#" Async="true" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeBehind="Profile.aspx.cs" Inherits="Regtech.Admin.AiProfilePage" %>

<asp:Content ID="BodyContent" ContentPlaceHolderID="MainContent" runat="server">
    <p class="mt-3"><asp:HyperLink runat="server" ID="BackLink" Text="&larr; Connection" /></p>
    <h2><asp:Literal runat="server" ID="HeadingText" Mode="Encode" /></h2>
    <p class="text-muted">
        <asp:Literal runat="server" ID="ConnectionText" Mode="Encode" />
        <asp:Label runat="server" ID="ConnectionBadge" CssClass="ms-2" />
    </p>

    <div class="card card-body mb-4">
        <h3 class="h5">Settings</h3>
        <asp:HiddenField runat="server" ID="RowVersionField" />
        <div class="row g-3">
            <div class="col-md-4">
                <asp:Label runat="server" AssociatedControlID="NameBox" CssClass="form-label">Name</asp:Label>
                <asp:TextBox runat="server" ID="NameBox" CssClass="form-control" MaxLength="100" />
            </div>
            <div class="col-md-4">
                <asp:Label runat="server" AssociatedControlID="PurposeList" CssClass="form-label">Purpose</asp:Label>
                <asp:DropDownList runat="server" ID="PurposeList" CssClass="form-select" />
            </div>
            <div class="col-md-4">
                <asp:Label runat="server" AssociatedControlID="ModelBox" CssClass="form-label">Provider model id</asp:Label>
                <asp:TextBox runat="server" ID="ModelBox" CssClass="form-control" MaxLength="200" />
            </div>
            <div class="col-md-3">
                <asp:Label runat="server" AssociatedControlID="MaxInBox" CssClass="form-label">Max input tokens</asp:Label>
                <asp:TextBox runat="server" ID="MaxInBox" TextMode="Number" CssClass="form-control" />
            </div>
            <div class="col-md-3">
                <asp:Label runat="server" AssociatedControlID="MaxOutBox" CssClass="form-label">Max output tokens</asp:Label>
                <asp:TextBox runat="server" ID="MaxOutBox" TextMode="Number" CssClass="form-control" />
            </div>
            <div class="col-md-3">
                <asp:Label runat="server" AssociatedControlID="TimeoutBox" CssClass="form-label">Timeout (seconds, 5–600)</asp:Label>
                <asp:TextBox runat="server" ID="TimeoutBox" TextMode="Number" CssClass="form-control" />
            </div>
            <div class="col-md-3">
                <asp:Label runat="server" AssociatedControlID="TemperatureBox" CssClass="form-label">Temperature (0–2)</asp:Label>
                <asp:TextBox runat="server" ID="TemperatureBox" CssClass="form-control" />
            </div>
            <div class="col-md-6">
                <span class="form-label d-block">Enabled capabilities (only those the adapter implements are listed)</span>
                <asp:CheckBoxList runat="server" ID="CapabilitiesList" RepeatLayout="UnorderedList" CssClass="list-unstyled" />
                <div class="form-text">Enable a capability only if the model supports it (check the provider's model card). Requests needing anything not enabled are refused.</div>
            </div>
            <div class="col-md-6">
                <span class="form-label d-block">Data this profile may receive</span>
                <asp:CheckBoxList runat="server" ID="ClassesList" RepeatLayout="UnorderedList" CssClass="list-unstyled" />
                <div class="form-text text-danger">Allowing Internal, Confidential or Restricted data sends bank information to this provider. Decide only after checking the provider's
                    contract and data-use terms. The change is recorded in the audit trail.</div>
            </div>
            <div class="col-md-12">
                <asp:CheckBox runat="server" ID="EnabledBox" Text=" Enabled" CssClass="me-4" />
                <asp:CheckBox runat="server" ID="DefaultBox" Text=" Default profile for its purpose (replaces the current default)" />
            </div>
        </div>
        <div><asp:Button runat="server" ID="SaveButton" Text="Save profile" CssClass="btn btn-primary mt-3" OnClick="Save_Click" /></div>
    </div>

    <asp:Panel runat="server" CssClass="card card-body mb-4" DefaultButton="TestButton">
        <h3 class="h5">Test this profile</h3>
        <p class="small text-warning-emphasis">Synthetic test data only. Do not type real bank, customer or personal data: the prompt is sent to the provider
            classified as <em>synthetic test data</em>. The prompt and reply are not stored; the execution log keeps only hashes and counts.</p>
        <asp:TextBox runat="server" ID="PromptBox" TextMode="MultiLine" Rows="4" CssClass="form-control" MaxLength="4000" />
        <div><asp:Button runat="server" ID="TestButton" Text="Send test prompt" CssClass="btn btn-outline-primary mt-2" OnClick="Test_Click" /></div>
        <asp:Panel runat="server" ID="ResultPanel" Visible="false" CssClass="mt-3">
            <p><asp:Label runat="server" ID="ResultBadge" /> <span class="small text-muted"><asp:Literal runat="server" ID="ResultMeta" Mode="Encode" /></span></p>
            <p class="small text-muted mb-1">Draft output for human review:</p>
            <pre class="border rounded p-2 bg-light" style="white-space: pre-wrap"><asp:Literal runat="server" ID="ResultText" Mode="Encode" /></pre>
        </asp:Panel>
    </asp:Panel>
</asp:Content>
