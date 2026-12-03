using System;
using System.Data.SqlClient;
using System.Linq;
using System.Security.Cryptography;
using System.Xml.Linq;
using Regtech.Application;
using Regtech.Application.Common;
using Regtech.Application.Evidence;
using Regtech.Application.Risk;
using Regtech.Domain.Engagements;
using Regtech.Domain.Entities;
using Regtech.Domain.Organisations;
using Regtech.Domain.Risk;

namespace Regtech.Demo
{
    /// <summary>
    /// ReguAuditDemo seed --owner &lt;email&gt; [--config &lt;connectionStrings.config&gt;]
    ///
    /// Creates one clearly synthetic audit firm with the owner (an existing platform administrator) as organisation
    /// administrator and engagement partner, plus demo colleagues, a synthetic commercial bank, an engagement, evidence
    /// requests, an approved risk methodology, risk assessments and an annual audit plan. Every step uses the application
    /// services, so access rules, four-eyes approvals and audit events apply. Refuses to run twice and never runs against
    /// a database whose name does not start with "ReguAudit". The frequencies below are illustrative demo values set by
    /// the fictional firm; RBI prescribes none.
    /// </summary>
    internal static class Program
    {
        private const string FirmName = "Demo Audit Firm (synthetic)";
        private const string BoardRef = "DEMO-ACB-RES-001 (synthetic)";

        private static int Main(string[] args)
        {
            if (args.Length == 0 || args[0] != "seed") { Console.Error.WriteLine("Usage: ReguAuditDemo seed --owner <email> [--config <connectionStrings.config>]"); return 2; }
            var owner = Arg(args, "--owner");
            var config = Arg(args, "--config") ?? System.IO.Path.GetFullPath(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, @"..\..\..\..\..\..\connectionStrings.config"));
            if (string.IsNullOrWhiteSpace(owner)) { Console.Error.WriteLine("--owner is required."); return 2; }

            var cs = XDocument.Load(config).Root.Elements("add").Single(e => (string)e.Attribute("name") == "ReguAudit").Attribute("connectionString").Value;
            var db = new SqlConnectionStringBuilder(cs).InitialCatalog;
            if (!db.StartsWith("ReguAudit", StringComparison.OrdinalIgnoreCase)) { Console.Error.WriteLine("Refusing: database " + db + " is not a ReguAudit database."); return 2; }
            Console.WriteLine("Database: " + db);

            try { return new Seeder(cs).Run(owner); }
            catch (Exception ex) { Console.Error.WriteLine(ex.GetType().Name + ": " + ex.Message); return 1; }
        }

        private static string Arg(string[] args, string name)
        {
            var i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        private sealed class Seeder
        {
            private readonly string _cs;
            public Seeder(string cs) { _cs = cs; }

            private ReguAuditApplication As(string userId) => new ReguAuditApplication(_cs, new FixedUserContext(userId));

            private string UserId(string email)
            {
                using (var c = new SqlConnection(_cs))
                using (var cmd = new SqlCommand("SELECT Id FROM dbo.AspNetUsers WHERE Email = @e", c))
                {
                    cmd.Parameters.AddWithValue("@e", email);
                    c.Open();
                    return cmd.ExecuteScalar() as string;
                }
            }

            private bool FirmExists()
            {
                using (var c = new SqlConnection(_cs))
                using (var cmd = new SqlCommand("SELECT COUNT(*) FROM org.Organisations WHERE Name = @n", c))
                {
                    cmd.Parameters.AddWithValue("@n", FirmName);
                    c.Open();
                    return (int)cmd.ExecuteScalar() > 0;
                }
            }

            /// <summary>A random password nobody is told; demo colleagues exist to approve work, not to sign in.</summary>
            private static string RandomPassword()
            {
                var bytes = new byte[24];
                using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(bytes);
                return "Dm!" + Convert.ToBase64String(bytes);
            }

            public int Run(string ownerEmail)
            {
                var owner = UserId(ownerEmail);
                if (owner == null) { Console.Error.WriteLine("No user with that email."); return 2; }
                if (FirmExists()) { Console.Error.WriteLine("The demo firm already exists; nothing to do."); return 0; }

                Guid org;
                using (var app = As(owner))
                {
                    if (!app.Platform.IsPlatformAdministrator()) { Console.Error.WriteLine("The owner must be a platform administrator."); return 2; }
                    org = app.Platform.CreateOrganisation(FirmName, OrganisationKind.AuditFirm, "IN", ownerEmail, "Owner", null);
                }
                Step("Firm " + FirmName + " (you are organisation administrator)");

                string manager, auditor, reviewer, client, riskManager;
                Guid bank, branchA, branchB, branchC;
                using (var app = As(owner))
                {
                    var me = app.Organisations.ListMembers(org).Single(m => m.UserId == owner);
                    app.Organisations.UpdateMember(me.MemberId, OrganisationRole.OrganisationAdministrator | OrganisationRole.EngagementPartner, true);

                    manager = Member(app, org, "demo.manager@demo-firm.test", "Asha Menon (demo manager)", OrganisationRole.AuditManager);
                    reviewer = Member(app, org, "demo.reviewer@demo-firm.test", "Vikram Rao (demo reviewer)", OrganisationRole.AuditManager);
                    auditor = Member(app, org, "demo.auditor@demo-firm.test", "Neha Kulkarni (demo auditor)", OrganisationRole.Auditor);
                    riskManager = Member(app, org, "demo.risk@demo-firm.test", "Rahul Iyer (demo risk manager)", OrganisationRole.RiskManager);
                    client = Member(app, org, "demo.client@demo-bank.test", "Priya Shah (demo bank contact)", OrganisationRole.ClientContributor);

                    bank = app.Organisations.CreateEntity(org, "Demo Commercial Bank Ltd (synthetic)", "DCB", EntityCategory.CommercialBank, "IN", null);
                    branchA = app.Organisations.CreateUnit(bank, "DCB001", "Andheri branch (synthetic)", BusinessUnitType.Branch, null, "Mumbai");
                    branchB = app.Organisations.CreateUnit(bank, "DCB002", "Kothrud branch (synthetic)", BusinessUnitType.Branch, null, "Pune");
                    branchC = app.Organisations.CreateUnit(bank, "DCB003", "Indiranagar branch (synthetic)", BusinessUnitType.Branch, null, "Bengaluru");
                }
                Step("Members, synthetic bank and three branches");

                Guid engagement;
                using (var app = As(manager))
                {
                    engagement = app.Engagements.CreateEngagement(new CreateEngagementRequest
                    {
                        OrganisationId = org,
                        RegulatedEntityId = bank,
                        Reference = "DEMO-CA-2026-Q4",
                        Title = "Concurrent audit Q4 2026 (demo)",
                        AuditType = AuditType.ConcurrentAudit,
                        PeriodStart = new DateTime(2026, 10, 1),
                        PeriodEnd = new DateTime(2026, 12, 31),
                        Objectives = "Examine advances, cash and KYC transactions soon after they occur.",
                        Scope = "Advances, cash and KYC at the three synthetic branches."
                    });
                    app.Engagements.SetScope(engagement, new[] { branchA, branchB, branchC });
                    app.Engagements.AddTeamMember(engagement, owner, EngagementRole.Reviewer);
                    app.Engagements.AddTeamMember(engagement, reviewer, EngagementRole.Reviewer);
                    app.Engagements.AddTeamMember(engagement, auditor, EngagementRole.Auditor);

                    var today = DateTime.UtcNow.Date;
                    Request(app, engagement, "Advances", "Sanction letters for loans above the branch limit", branchA, today.AddDays(7), client, send: true);
                    Request(app, engagement, "Cash", "Cash balance register, October to November 2026", branchB, today.AddDays(-3), client, send: true);
                    Request(app, engagement, "KYC", "KYC files for accounts opened in November 2026", branchC, today.AddDays(14), client, send: true);
                    Request(app, engagement, "Advances", "Delegation of powers matrix in force during the period", null, today.AddDays(10), null, send: false);
                }
                Step("Engagement DEMO-CA-2026-Q4 with four evidence requests");

                Guid methodology;
                using (var app = As(manager))
                {
                    methodology = app.Risk.CreateMethodology(bank, MethodologyBasis.RbiIafDirections2026, "Demo RBIA methodology (illustrative frequencies)");
                    var d = app.Risk.GetMethodology(methodology);
                    var s = d.Settings;
                    // Illustrative values chosen by the fictional firm for the demo. RBI prescribes no frequencies or maximum interval.
                    s.MaxIntervalMonths = 36;
                    s.FrequencyLowMonths = 36; s.FrequencyMediumMonths = 24; s.FrequencyHighMonths = 12; s.FrequencyVeryHighMonths = 6; s.FrequencyExtremelyHighMonths = 3;
                    app.Risk.UpdateMethodology(methodology, s, d.RowVersion);
                    app.Risk.SubmitMethodology(methodology, app.Risk.GetMethodology(methodology).RowVersion);
                }
                using (var app = As(owner))
                    app.Risk.DecideMethodology(methodology, true, BoardRef, DateTime.UtcNow.Date.AddDays(-30), "Approved for the demo.", app.Risk.GetMethodology(methodology).RowVersion);
                Step("Methodology approved by you (partner) after the manager submitted it");

                var items = new (string Code, string Name, UniverseItemKind Kind, Guid? Unit, int Score, int Design, int? Operating, RiskTrend Trend)[]
                {
                    ("BR-DCB001", "Andheri branch", UniverseItemKind.Branch, branchA, 5, 2, 2, RiskTrend.Increasing),
                    ("BR-DCB002", "Kothrud branch", UniverseItemKind.Branch, branchB, 3, 3, 3, RiskTrend.Stable),
                    ("BR-DCB003", "Indiranagar branch", UniverseItemKind.Branch, branchC, 2, 4, 4, RiskTrend.Decreasing),
                    ("PRC-ADV", "Credit sanction and disbursement", UniverseItemKind.Process, null, 4, 2, 3, RiskTrend.Stable),
                    ("PRC-KYC", "Customer onboarding and KYC", UniverseItemKind.Process, null, 4, 3, 2, RiskTrend.Increasing),
                    ("PRC-TRS", "Treasury operations", UniverseItemKind.Process, null, 3, 4, 3, RiskTrend.Stable),
                    ("FN-IT", "IT general controls", UniverseItemKind.Function, null, 3, 2, 2, RiskTrend.Stable),
                    ("PRC-CASH", "Cash management", UniverseItemKind.Process, null, 1, 4, 4, RiskTrend.Stable),
                };
                var assessed = 0;
                foreach (var it in items)
                {
                    Guid item, assessment;
                    using (var app = As(manager))
                        item = app.Risk.CreateUniverseItem(bank, new UniverseItemInput { Kind = it.Kind, Code = it.Code, Name = it.Name + " (synthetic)", BusinessUnitId = it.Unit, RiskOwner = "Demo risk owner" });
                    using (var app = As(auditor))
                    {
                        assessment = app.Risk.StartAssessment(item);
                        var d = app.Risk.GetAssessment(assessment);
                        var input = new AssessmentInput { AsOfDate = DateTime.UtcNow.Date, Trend = it.Trend, DesignScore = it.Design, OperatingScore = it.Operating, Rationale = "Demo assessment on synthetic data." };
                        foreach (var f in d.Scores) input.Scores[f.FactorId] = new FactorScoreInput { Score = it.Score, Note = "Demo score." };
                        app.Risk.SaveAssessment(assessment, input, d.RowVersion);
                        app.Risk.SubmitAssessment(assessment, app.Risk.GetAssessment(assessment).RowVersion);
                    }
                    // The last item stays submitted, so the dashboard shows something waiting for approval.
                    if (it.Code == "PRC-CASH") continue;
                    using (var app = As(manager)) app.Risk.DecideAssessment(assessment, true, "Reviewed.", app.Risk.GetAssessment(assessment).RowVersion);
                    assessed++;
                }
                Step("Audit universe of " + items.Length + " items; " + assessed + " assessments approved, 1 awaiting approval");

                using (var app = As(manager))
                {
                    var plan = app.Risk.CreatePlan(bank, new PlanInput { Title = "Annual audit plan 2027-28 (demo)", PeriodStart = new DateTime(2027, 4, 1), PeriodEnd = new DateTime(2028, 3, 31) });
                    app.Risk.GeneratePlan(plan, app.Risk.GetPlan(plan).RowVersion);
                }
                Step("Annual audit plan 2027-28 generated (draft)");

                Console.WriteLine();
                Console.WriteLine("Done. Sign in as " + ownerEmail + " and open / or /Risk/. Demo colleagues have random passwords; reset one at /Admin/Users to sign in as them.");
                return 0;
            }

            private static string Member(ReguAuditApplication app, Guid org, string email, string name, OrganisationRole role)
            {
                app.Organisations.AddMember(org, email, name, RandomPassword(), role);
                return app.Organisations.ListMembers(org).Single(m => string.Equals(m.Email, email, StringComparison.OrdinalIgnoreCase)).UserId;
            }

            private static void Request(ReguAuditApplication app, Guid engagement, string category, string title, Guid? unit, DateTime due, string client, bool send)
            {
                var id = app.Evidence.CreateRequest(engagement, new EvidenceRequestInput
                {
                    Category = category, Title = title, BusinessUnitId = unit, DueDate = due, AssignedClientUserId = client,
                    PeriodFrom = new DateTime(2026, 10, 1), PeriodTo = new DateTime(2026, 11, 30)
                });
                if (send) app.Evidence.SendRequest(id);
            }

            private static void Step(string text) => Console.WriteLine("  ok  " + text);
        }
    }
}
