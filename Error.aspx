<%@ Page Language="C#" EnableViewState="false" EnableSessionState="False" %>
<%-- Phase 12: generic error page for customErrors (ResponseRewrite needs an .aspx). Deliberately no master page,
     no database and no code-behind: it must render even when the application cannot. It shows no details. --%>
<% Response.StatusCode = 500; Response.TrySkipIisCustomErrors = true; Response.Cache.SetCacheability(HttpCacheability.NoCache); Response.Cache.SetNoStore(); %>
<!DOCTYPE html>
<html lang="en">
<head>
    <meta charset="utf-8" />
    <title>Something went wrong - ReguAudit AI</title>
</head>
<body>
    <h1>Something went wrong</h1>
    <p>The request could not be completed. No details are shown here; the error has been logged for the administrators.</p>
    <p><a href="/">Home</a></p>
</body>
</html>
