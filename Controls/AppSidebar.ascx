<%@ Control Language="C#" AutoEventWireup="true" CodeBehind="AppSidebar.ascx.cs" Inherits="Regtech.Controls.AppSidebar" %>
<%-- Shared by Site.Master and Site.Mobile.Master. Navigation is advisory: every page and service re-checks access. --%>
<svg xmlns="http://www.w3.org/2000/svg" style="display:none" aria-hidden="true">
    <symbol id="i-home" viewBox="0 0 24 24"><path d="M3 11l9-8 9 8"/><path d="M5 10v10h5v-6h4v6h5V10"/></symbol>
    <symbol id="i-shield" viewBox="0 0 24 24"><path d="M12 3l8 3v6c0 5-3.5 8-8 9-4.5-1-8-4-8-9V6z"/><path d="M9 12l2 2 4-4"/></symbol>
    <symbol id="i-clipboard" viewBox="0 0 24 24"><rect x="5" y="4" width="14" height="17" rx="2"/><path d="M9 3h6v3H9z"/><path d="M9 11h6M9 15h4"/></symbol>
    <symbol id="i-folder" viewBox="0 0 24 24"><path d="M3 7a2 2 0 0 1 2-2h4l2 2h8a2 2 0 0 1 2 2v8a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2z"/></symbol>
    <symbol id="i-flag" viewBox="0 0 24 24"><path d="M5 21V4"/><path d="M5 4h12l-2.5 4L17 12H5"/></symbol>
    <symbol id="i-check" viewBox="0 0 24 24"><circle cx="12" cy="12" r="9"/><path d="M8 12.5l3 3 5-6"/></symbol>
    <symbol id="i-book" viewBox="0 0 24 24"><path d="M5 4.5A1.5 1.5 0 0 1 6.5 3H19v15H6.5A1.5 1.5 0 0 0 5 19.5z"/><path d="M5 19.5A1.5 1.5 0 0 0 6.5 21H19v-3"/></symbol>
    <symbol id="i-building" viewBox="0 0 24 24"><rect x="4" y="3" width="16" height="18" rx="1.5"/><path d="M9 7h1M14 7h1M9 11h1M14 11h1M9 15h1M14 15h1M10.5 21v-3h3v3"/></symbol>
    <symbol id="i-users" viewBox="0 0 24 24"><circle cx="9" cy="8" r="3.5"/><path d="M2.5 20c.8-3.5 3.4-5.5 6.5-5.5s5.7 2 6.5 5.5"/><path d="M16 4.5a3.5 3.5 0 0 1 0 7M18 14.8c2 .8 3.2 2.6 3.5 5.2"/></symbol>
    <symbol id="i-lock" viewBox="0 0 24 24"><rect x="5" y="11" width="14" height="10" rx="2"/><path d="M8 11V8a4 4 0 0 1 8 0v3"/></symbol>
    <symbol id="i-cpu" viewBox="0 0 24 24"><rect x="6" y="6" width="12" height="12" rx="2"/><path d="M10 10h4v4h-4z"/><path d="M9 2v4M15 2v4M9 18v4M15 18v4M2 9h4M2 15h4M18 9h4M18 15h4"/></symbol>
    <symbol id="i-key" viewBox="0 0 24 24"><circle cx="8" cy="15" r="4"/><path d="M11 12l9-9M16 7l3 3"/></symbol>
    <symbol id="i-info" viewBox="0 0 24 24"><circle cx="12" cy="12" r="9"/><path d="M12 11v6M12 7.5v.5"/></symbol>
    <symbol id="i-menu" viewBox="0 0 24 24"><path d="M4 6h16M4 12h16M4 18h16"/></symbol>
    <symbol id="i-chart" viewBox="0 0 24 24"><path d="M4 20V4"/><path d="M4 20h16"/><path d="M8 16v-5M12 16V8M16 16v-3"/></symbol>
    <symbol id="i-briefcase" viewBox="0 0 24 24"><rect x="3" y="7" width="18" height="13" rx="2"/><path d="M9 7V5a2 2 0 0 1 2-2h2a2 2 0 0 1 2 2v2"/><path d="M3 13h18"/></symbol>
    <symbol id="i-mark" viewBox="0 0 24 24"><path d="M12 3l7 3v5.5c0 4.6-3 7.6-7 8.5-4-.9-7-3.9-7-8.5V6z"/><path d="M8.8 12l2.2 2.2 4.2-4.4"/></symbol>
</svg>
<aside class="app-sidebar" id="appSidebar" aria-label="Main navigation">
    <a class="app-brand" href="/">
        <span class="app-brand-mark"><svg class="app-icon" style="stroke:#fff"><use href="#i-mark"/></svg></span>
        <span>ReguAudit AI<small>Bank audit platform</small></span>
    </a>
    <nav class="app-nav">
        <% if (Nav.SignedIn) { %>
        <div class="app-nav-section">Overview</div>
        <a href="/" class="<%= Active("=/", "=/Default", "/Engagements", "/Org/", "/Analytics", "/Agents") %>"><svg><use href="#i-home"/></svg>Home</a>

        <div class="app-nav-section">Planning</div>
        <a href="/Risk/" class="<%= Active("/Risk") %>"><svg><use href="#i-shield"/></svg>Risk and audit plan</a>
        <a href="/Audit/Procedures" class="<%= Active("/Audit") %>"><svg><use href="#i-clipboard"/></svg>Audit procedures</a>

        <div class="app-nav-section">Fieldwork</div>
        <a href="/Evidence/Mine" class="<%= Active("/Evidence") %>"><svg><use href="#i-folder"/></svg>My evidence requests</a>
        <a href="/Findings/Mine" class="<%= Active("/Findings/Mine", "/Findings/Finding", "/Findings/Report", "=/Findings/", "=/Findings/Default") %>"><svg><use href="#i-flag"/></svg>My audit findings</a>
        <a href="/Findings/Tracker" class="<%= Active("/Findings/Tracker") %>"><svg><use href="#i-check"/></svg>Remediation tracker</a>

        <div class="app-nav-section">Reference</div>
        <a href="/Library/" class="<%= Active("/Library") %>"><svg><use href="#i-book"/></svg>Regulatory library</a>

        <% if (Nav.PlatformAdministrator) { %>
        <div class="app-nav-section">Administration</div>
        <a href="/Admin/Organisations" class="<%= Active("/Admin/Organisation") %>"><svg><use href="#i-building"/></svg>Organisations</a>
        <a href="/Admin/Users" class="<%= Active("/Admin/Users") %>"><svg><use href="#i-users"/></svg>Users</a>
        <a href="/Admin/Security" class="<%= Active("/Admin/Security") %>"><svg><use href="#i-lock"/></svg>Security</a>
        <a href="/Admin/Ai/" class="<%= Active("/Admin/Ai") %>"><svg><use href="#i-cpu"/></svg>AI providers</a>
        <a href="/Admin/LibraryRoles" class="<%= Active("/Admin/LibraryRoles") %>"><svg><use href="#i-key"/></svg>Library roles</a>
        <% } %>
        <% } %>
        <div class="app-nav-section">Help</div>
        <a href="/About" class="<%= Active("/About") %>"><svg><use href="#i-info"/></svg>About</a>
    </nav>
    <% if (Nav.SignedIn) { %>
    <div class="app-user">
        <div class="app-user-name"><span class="app-avatar"><%: Nav.Initials %></span><span><%: Nav.DisplayName %></span></div>
        <a href="/Account/Mfa">Authenticator</a><a href="/Account/ChangePassword">Password</a><a href="/Account/Logout">Sign out</a>
    </div>
    <% } %>
</aside>
<div class="app-backdrop" onclick="document.body.classList.remove('nav-open')"></div>
