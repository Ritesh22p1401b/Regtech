<%@ Page Title="Home" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeBehind="Default.aspx.cs" Inherits="Regtech._Default" %>

<asp:Content ID="BodyContent" ContentPlaceHolderID="MainContent" runat="server">
    <div class="page-head">
        <div>
            <h2>My organisations</h2>
            <p>Engagements, regulated entities and members of the audit firms you belong to.</p>
        </div>
    </div>

    <div class="row g-3 mb-4">
        <div class="col-sm-6 col-xl-3">
            <a class="tile-link" href="/Risk/"><span class="stat-icon"><svg class="app-icon"><use href="#i-shield"/></svg></span>
                <span><strong>Risk and audit plan</strong><span class="desc">Audit universe, risk assessments and the annual plan.</span></span></a>
        </div>
        <div class="col-sm-6 col-xl-3">
            <a class="tile-link" href="/Evidence/Mine"><span class="stat-icon"><svg class="app-icon"><use href="#i-folder"/></svg></span>
                <span><strong>Evidence requests</strong><span class="desc">Requests sent to you and files you have provided.</span></span></a>
        </div>
        <div class="col-sm-6 col-xl-3">
            <a class="tile-link" href="/Findings/Tracker"><span class="stat-icon"><svg class="app-icon"><use href="#i-check"/></svg></span>
                <span><strong>Remediation tracker</strong><span class="desc">Open actions, responses and follow-up.</span></span></a>
        </div>
        <div class="col-sm-6 col-xl-3">
            <a class="tile-link" href="/Library/"><span class="stat-icon"><svg class="app-icon"><use href="#i-book"/></svg></span>
                <span><strong>Regulatory library</strong><span class="desc">Published directions and verified clauses.</span></span></a>
        </div>
    </div>

    <asp:Repeater runat="server" ID="OrganisationsList" ItemType="Regtech.Application.MyOrganisation">
        <HeaderTemplate><div class="row g-3"></HeaderTemplate>
        <ItemTemplate>
            <div class="col-md-6 col-xxl-4">
                <div class="card h-100">
                    <div class="card-body">
                        <div class="d-flex align-items-center gap-3 mb-3">
                            <span class="stat-icon" style="width:42px;height:42px;border-radius:.6rem;display:grid;place-items:center;background:#eef3ff;color:#1f4fd1"><svg class="app-icon"><use href="#i-building"/></svg></span>
                            <div>
                                <div class="fw-semibold"><%#: Item.Name %></div>
                                <div class="small text-muted"><%#: Regtech.Code.Display.Roles(Item.Roles) %></div>
                            </div>
                        </div>
                        <div class="d-flex flex-wrap gap-2">
                            <a class="btn btn-primary btn-sm" href="/Engagements/List?org=<%#: Item.OrganisationId %>">Engagements</a>
                            <a class="btn btn-outline-secondary btn-sm" href="/Org/Entities?org=<%#: Item.OrganisationId %>">Entities and units</a>
                            <a class="btn btn-outline-secondary btn-sm" href="/Org/Members?org=<%#: Item.OrganisationId %>">Members</a>
                        </div>
                    </div>
                </div>
            </div>
        </ItemTemplate>
        <FooterTemplate></div></FooterTemplate>
    </asp:Repeater>
    <asp:PlaceHolder runat="server" ID="NoOrganisations" Visible="false">
        <div class="empty-state">
            <div class="stat-icon"><svg class="app-icon"><use href="#i-building"/></svg></div>
            <h3>You are not a member of any audit firm yet</h3>
            <p>Engagements, risk assessments and evidence belong to an organisation. Ask your organisation administrator to add you as a member.
                Platform administrators can create organisations under <a href="/Admin/Organisations">Organisations</a>.</p>
        </div>
    </asp:PlaceHolder>
</asp:Content>
