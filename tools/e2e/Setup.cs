using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;

sealed class State
{
    public string Password { get; set; }
    public string OrgId { get; set; }
    public string OtherOrgId { get; set; }
    public string BankId { get; set; }
    public string SfbId { get; set; }
    public string EngagementId { get; set; }
    public const string File = "state.json";
    public static State Load() => JsonSerializer.Deserialize<State>(System.IO.File.ReadAllText(File));
    public void Save() => System.IO.File.WriteAllText(File, JsonSerializer.Serialize(this));
}

static class Setup
{
    static void Ok(Browser b, string step)
    {
        var err = b.Errors();
        if (b.Status >= 400 || err.Length > 0 || !b.Url.Contains("msg="))
            throw new Exception($"{step} failed: HTTP {b.Status} {b.Url}\n  errors: {err}\n  text: {b.Text().Substring(0, Math.Min(1500, b.Text().Length))}");
        Console.WriteLine($"  setup: {step} -> {b.Url.Replace(Browser.Base, "")}");
    }

    public static void Run()
    {
        var resume = File.Exists(State.File);
        var s = resume ? State.Load() : new State { Password = "E2e!" + Convert.ToHexString(RandomNumberGenerator.GetBytes(8)) + "aA1" };
        var pw = s.Password;

        if (!resume)
        {
            var b = new Browser();
            b.Get("/Setup");
            b.Post("CreateButton", new() { ["Email"] = "admin@e2e.test", ["DisplayName"] = "E2E Platform Admin", ["Password"] = pw, ["ConfirmPassword"] = pw });
            Ok(b, "platform administrator");
            s.Save();
        }
        var admin = Browser.Login("admin@e2e.test", pw, "admin");

        string CreateOrg(string name, string adminEmail, string adminName)
        {
            admin.Get("/Admin/Organisations");
            admin.Post("CreateButton", new() { ["Name"] = name, ["Jurisdiction"] = "IN", ["Kind"] = "text:Audit", ["AdminEmail"] = adminEmail, ["AdminDisplayName"] = adminName, ["AdminPassword"] = pw });
            Ok(admin, "organisation " + name);
            admin.Get("/");
            var orgAdmin = Browser.Login(adminEmail, pw, adminName);
            orgAdmin.Get("/");
            var link = orgAdmin.Links("org=").First();
            return Browser.QueryValue(link, "org");
        }

        s.OrgId = CreateOrg("E2E Audit Firm", "orgadmin@e2e.test", "E2E Org Admin");
        s.OtherOrgId = CreateOrg("E2E Other Firm", "otheradmin@e2e.test", "E2E Other Admin");
        s.Save();

        void AddMember(Browser orgAdmin, string orgId, string email, string name, string roles)
        {
            orgAdmin.Get("/Org/Members?org=" + orgId);
            orgAdmin.Post("AddButton", new() { ["Email"] = email, ["DisplayName"] = name, ["InitialPassword"] = pw }, new() { ["NewRoles"] = roles });
            Ok(orgAdmin, "member " + email);
        }
        var oa = Browser.Login("orgadmin@e2e.test", pw, "orgadmin");
        oa.Get("/Org/Members?org=" + s.OrgId);
        var roleLabels = string.Join(" / ", System.Text.RegularExpressions.Regex.Matches(oa.Body, "<label for=\"[^\"]*NewRoles_\\d+\">([^<]*)</label>").Select(m => m.Groups[1].Value));
        Console.WriteLine("  role labels: " + roleLabels);
        AddMember(oa, s.OrgId, "partner@e2e.test", "Pat Partner", "Engagement partner");
        AddMember(oa, s.OrgId, "lead@e2e.test", "Lee Lead", "Audit manager");
        AddMember(oa, s.OrgId, "reviewer@e2e.test", "Rae Reviewer", "Audit manager");
        AddMember(oa, s.OrgId, "auditor@e2e.test", "Ash Auditor", "Auditor");
        AddMember(oa, s.OrgId, "client@e2e.test", "Cy Client", "Client contributor");
        var other = Browser.Login("otheradmin@e2e.test", pw, "otheradmin");
        AddMember(other, s.OtherOrgId, "outsider@e2e.test", "Oz Outsider", "Engagement partner|Audit manager");

        // Entities and units (the org admin manages entities).
        string CreateEntity(string legal, string shortName, string category)
        {
            oa.Get("/Org/Entities?org=" + s.OrgId);
            oa.Post("CreateButton", new() { ["LegalName"] = legal, ["ShortName"] = shortName, ["Category"] = "text:" + category, ["Jurisdiction"] = "IN", ["RegistrationReference"] = "E2E-" + shortName });
            Ok(oa, "entity " + legal);
            var id = Browser.QueryValue(oa.Url, "id");
            if (id == "") id = Browser.QueryValue(oa.Links("Entity\\?id=").Last(), "id");
            return id;
        }
        s.BankId = CreateEntity("E2E Commercial Bank Ltd", "E2ECB", "Commercial");
        s.SfbId = CreateEntity("E2E Small Finance Bank Ltd", "E2ESFB", "Small");
        s.Save();
        void AddUnit(string entityId, string code, string name, string type)
        {
            oa.Get("/Org/Entity?id=" + entityId);
            oa.Post("AddUnitButton", new() { ["UnitCode"] = code, ["UnitName"] = name, ["UnitType"] = "text:" + type, ["UnitLocation"] = "Mumbai" });
            Ok(oa, "unit " + code);
        }
        AddUnit(s.BankId, "HO", "Head Office", "Head");
        AddUnit(s.BankId, "BR001", "Fort Branch", "Branch");
        AddUnit(s.BankId, "BR002", "Andheri Branch", "Branch");
        AddUnit(s.SfbId, "SB01", "SFB Branch", "Branch");

        // Engagement: created by the lead (audit manager), concurrent audit of the commercial bank.
        var lead = Browser.Login("lead@e2e.test", pw, "lead");
        lead.Get("/Engagements/New?org=" + s.OrgId);
        lead.Post("CreateButton", new()
        {
            ["EntityList"] = "text:E2E Commercial", ["Reference"] = "E2E-CA-2026-01", ["TitleBox"] = "Concurrent audit Q3 2026", ["AuditTypeList"] = "text:Concurrent",
            ["PeriodStart"] = "2026-07-01", ["PeriodEnd"] = "2026-09-30", ["Objectives"] = "E2E test engagement (synthetic data)."
        });
        Ok(lead, "engagement");
        s.EngagementId = Browser.QueryValue(lead.Url, "id");
        s.Save();
        foreach (var (who, role) in new[] { ("Ash Auditor", "Auditor"), ("Rae Reviewer", "Reviewer") })
        {
            lead.Get("/Engagements/Detail?id=" + s.EngagementId);
            lead.Post("AddTeamButton", new() { ["Candidate"] = "text:" + who, ["TeamRole"] = "text:" + role });
            Ok(lead, "team " + who);
        }
        lead.Get("/Engagements/Detail?id=" + s.EngagementId);
        Console.WriteLine("  team page mentions lead: " + lead.Text().Contains("Lee Lead"));
        Console.WriteLine("Setup done.");
    }
}
