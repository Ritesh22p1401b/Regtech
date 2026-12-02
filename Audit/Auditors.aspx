<%@ Page Title="Concurrent auditors" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeBehind="Auditors.aspx.cs" Inherits="Regtech.Audit.AuditorsPage" %>

<asp:Content ID="BodyContent" ContentPlaceHolderID="MainContent" runat="server">
    <h2 class="mt-3">Concurrent-auditor register <small class="text-muted"><asp:Literal runat="server" ID="EntityText" Mode="Encode" /></small></h2>
    <asp:PlaceHolder runat="server" ID="StatusMessage"><div class="alert alert-success"><asp:Literal runat="server" ID="StatusMessageText" Mode="Encode" /></div></asp:PlaceHolder>
    <asp:ValidationSummary runat="server" CssClass="alert alert-danger" />

    <asp:Panel runat="server" ID="ChoosePanel">
        <p>Choose a regulated entity. The register and the rotation rules are kept per entity.</p>
        <asp:GridView runat="server" ID="EntitiesGrid" AutoGenerateColumns="false" CssClass="table table-sm" GridLines="None" EmptyDataText="You are not an audit member of any organisation with entities.">
            <Columns>
                <asp:TemplateField HeaderText="Entity"><ItemTemplate><a href='<%#: "/Audit/Auditors?entity=" + Eval("Id") %>'><%#: Eval("Text") %></a></ItemTemplate></asp:TemplateField>
            </Columns>
        </asp:GridView>
    </asp:Panel>

    <asp:Panel runat="server" ID="RegisterPanel" Visible="false">
        <div class="alert alert-secondary small">
            <asp:Literal runat="server" ID="ApplicabilityText" Mode="Encode" />
            Violations are reported, not blocked, so that past assignments can be recorded. Planned end dates are checked too: a breach after the as-of date shows as planned.
            The readings of "exceeds five years" and "exceeds 70 years" used here are listed in the Phase 8 design and still need your confirmation.
        </div>
        <div class="row g-2 mb-3 align-items-end">
            <div class="col-md-3"><label class="form-label">Check as of</label><asp:TextBox runat="server" ID="AsOfBox" CssClass="form-control" TextMode="Date" /></div>
            <div class="col-md-2"><asp:Button runat="server" Text="Recheck" CssClass="btn btn-outline-primary" OnClick="AsOf_Click" /></div>
            <div class="col-md-7 text-end"><span class="fs-5"><asp:Literal runat="server" ID="ViolationsText" Mode="Encode" /></span></div>
        </div>

        <div class="card card-body mb-3">
            <h3 class="h5">Board / ACB-approved concurrent-audit policy (para 13)</h3>
            <p class="small mb-2"><asp:Literal runat="server" ID="PolicyText" Mode="Encode" /></p>
            <asp:Panel runat="server" ID="PolicyPanel" CssClass="row g-2">
                <asp:HiddenField runat="server" ID="PolicyRowVersionField" />
                <div class="col-md-3"><asp:TextBox runat="server" ID="PolicyReferenceBox" CssClass="form-control" MaxLength="200" placeholder="Policy / Board resolution reference" /></div>
                <div class="col-md-2"><asp:TextBox runat="server" ID="PolicyDateBox" CssClass="form-control" TextMode="Date" ToolTip="Approved on" /></div>
                <div class="col-md-2"><asp:TextBox runat="server" ID="BreakMonthsBox" CssClass="form-control" TextMode="Number" min="0" ToolTip="Months of break that end continuous tenure" placeholder="Break (months)" /></div>
                <div class="col-md-3"><asp:TextBox runat="server" ID="PolicyNoteBox" CssClass="form-control" MaxLength="2000" placeholder="Note" /></div>
                <div class="col-md-2"><asp:Button runat="server" Text="Record policy" CssClass="btn btn-primary" OnClick="Policy_Click" /></div>
            </asp:Panel>
        </div>

        <asp:Repeater runat="server" ID="AuditorsRepeater">
            <ItemTemplate>
                <div class="card card-body mb-3">
                    <div>
                        <strong><%#: Eval("Name") %></strong>
                        <span class="badge text-bg-secondary ms-1"><%#: Regtech.Code.Display.Name(Eval("Kind")) %></span>
                        <%# (bool)Eval("IsActive") ? "" : "<span class=\"badge text-bg-light ms-1\">Inactive</span>" %>
                        <%# (int)Eval("Violations") > 0 ? "<span class=\"badge text-bg-danger ms-1\">" + Eval("Violations") + " violation(s)</span>" : "" %>
                        <%# CanEdit ? "<a class=\"ms-2 small\" href=\"/Audit/Auditors?entity=" + EntityId + "&amp;edit=" + Eval("Id") + "\">Edit</a>" : "" %>
                    </div>
                    <div class="small text-muted">
                        <%#: Eval("DateOfBirth") == null ? "" : "Born " + Regtech.Code.Display.Date(Eval("DateOfBirth")) + " · " %>
                        <%#: Eval("HomeUnit") == null ? "" : "Home unit " + Eval("HomeUnit") + " · " %>
                        <%#: (bool)Eval("PartnerIsBankDirector") ? "A partner is a director of the bank · " : "" %>
                        <%#: Eval("Note") %>
                    </div>
                    <table class="table table-sm mt-2 mb-1">
                        <thead><tr><th>Branch / unit</th><th>From</th><th>To</th><th>Note</th><th></th></tr></thead>
                        <tbody>
                            <asp:Repeater runat="server" DataSource='<%# Eval("Assignments") %>' OnItemCommand="Assignments_ItemCommand">
                                <ItemTemplate>
                                    <tr>
                                        <td><%#: Eval("Unit") %></td>
                                        <td><%#: Regtech.Code.Display.Date(Eval("StartDate")) %></td>
                                        <td><%#: Eval("EndDate") == null ? "open" : Regtech.Code.Display.Date(Eval("EndDate")) %></td>
                                        <td class="small"><%#: Eval("Note") %></td>
                                        <td><asp:Button runat="server" CommandName="Remove" CommandArgument='<%# DataBinder.Eval(((RepeaterItem)Container.Parent.Parent).DataItem, "Id") + "|" + Eval("Id") %>' Text="Remove" CssClass="btn btn-sm btn-outline-danger" Visible='<%# CanEdit %>' /></td>
                                    </tr>
                                </ItemTemplate>
                            </asp:Repeater>
                        </tbody>
                    </table>
                    <ul class="small mb-0">
                        <asp:Repeater runat="server" DataSource='<%# Eval("Results") %>'>
                            <ItemTemplate>
                                <li><span class='<%#: RuleCss(Eval("Severity")) %>'><%#: Regtech.Code.Display.Name(Eval("Severity")) %></span>
                                    <%#: (bool)Eval("Planned") ? "(planned) " : "" %><%#: "Para " + Eval("Para") + ": " + Eval("Message") %></li>
                            </ItemTemplate>
                        </asp:Repeater>
                    </ul>
                </div>
            </ItemTemplate>
        </asp:Repeater>
        <asp:Literal runat="server" ID="EmptyText" Mode="Encode" />

        <asp:Panel runat="server" ID="EditPanel">
            <div class="card card-body mb-3">
                <h3 class="h5"><asp:Literal runat="server" ID="AuditorFormHeading" Mode="Encode" Text="Add an auditor" /></h3>
                <asp:HiddenField runat="server" ID="AuditorRowVersionField" />
                <div class="row g-2">
                    <div class="col-md-4"><asp:TextBox runat="server" ID="NameBox" CssClass="form-control" MaxLength="200" placeholder="Name (firm or person)" /></div>
                    <div class="col-md-3"><asp:DropDownList runat="server" ID="KindList" CssClass="form-select" /></div>
                    <div class="col-md-2"><asp:TextBox runat="server" ID="BirthBox" CssClass="form-control" TextMode="Date" ToolTip="Date of birth (retired staff)" /></div>
                    <div class="col-md-3"><asp:DropDownList runat="server" ID="HomeUnitList" CssClass="form-select" ToolTip="Home unit (bank staff)" /></div>
                    <div class="col-md-5"><asp:TextBox runat="server" ID="AuditorNoteBox" CssClass="form-control" MaxLength="2000" placeholder="Note" /></div>
                    <div class="col-md-4 pt-2"><asp:CheckBox runat="server" ID="DirectorBox" Text=" A partner of the firm is a director of the bank (para 14)" /></div>
                    <div class="col-md-1 pt-2"><asp:CheckBox runat="server" ID="ActiveBox" Text=" Active" Checked="true" /></div>
                    <div class="col-md-2"><asp:Button runat="server" ID="SaveAuditorButton" Text="Add auditor" CssClass="btn btn-primary" OnClick="SaveAuditor_Click" /></div>
                </div>
            </div>
            <asp:Panel runat="server" ID="AssignmentPanel" CssClass="card card-body mb-3">
                <h3 class="h5">Add an assignment</h3>
                <div class="row g-2">
                    <div class="col-md-3"><asp:DropDownList runat="server" ID="AssignAuditorList" CssClass="form-select" /></div>
                    <div class="col-md-3"><asp:DropDownList runat="server" ID="AssignUnitList" CssClass="form-select" /></div>
                    <div class="col-md-2"><asp:TextBox runat="server" ID="StartBox" CssClass="form-control" TextMode="Date" ToolTip="Start" /></div>
                    <div class="col-md-2"><asp:TextBox runat="server" ID="EndBox" CssClass="form-control" TextMode="Date" ToolTip="End (planned or actual; leave empty if open)" /></div>
                    <div class="col-md-2"><asp:Button runat="server" Text="Add assignment" CssClass="btn btn-outline-primary" OnClick="AddAssignment_Click" /></div>
                    <div class="col-md-10"><asp:TextBox runat="server" ID="AssignNoteBox" CssClass="form-control" MaxLength="2000" placeholder="Note (e.g. appointment letter reference)" /></div>
                </div>
            </asp:Panel>
        </asp:Panel>
    </asp:Panel>
</asp:Content>
