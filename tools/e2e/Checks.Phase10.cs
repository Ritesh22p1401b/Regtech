using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Phase 10: findings (evidence rule, cause basis, review notes, four-eyes approval, escalation before issue), the client's
/// response and remediation, verification and closure, the remediation tracker, report generation and partner sign-off, and isolation.
/// </summary>
static partial class Checks
{
    static void Phase10(State s, Browser auditor, Browser lead, Browser reviewer, Browser partner, Browser client, Browser outsider)
    {
        var home = "/Findings/?engagement=" + s.EngagementId;

        // ------------------------------------------------ navigation and empty state
        auditor.Get("/Engagements/Detail?id=" + s.EngagementId);
        Check("findings: engagement links to findings and reports", auditor.Links("^/Findings/\\?engagement=").Count == 1);
        Check("nav: desktop master links My audit findings and the tracker", auditor.Links("^/Findings/Mine$").Count == 1 && auditor.Links("^/Findings/Tracker$").Count == 1);
        auditor.Get(home);
        Check("findings: overview opens empty", auditor.Status == 200 && auditor.Text().Contains("No findings yet") && auditor.Text().Contains("No report versions yet"), Why(auditor));
        Check("findings: auditor cannot start a report", !auditor.HasButton("re:=Start a report version"));

        // ------------------------------------------------ draft: evidence rule and cause basis
        auditor.Post("re:=Start finding", new()
        {
            ["TitleBox"] = "Cash register not reconciled <5 days & more (E2E)", ["RatingList"] = "text:High",
            ["ConditionBox"] = "E2E synthetic: the cash register was not reconciled on 12 of 20 sampled days."
        });
        Check("finding: created as an auditor draft", Saved(auditor) && auditor.Url.Contains("/Findings/Finding?id=") && auditor.Text().Contains("OBS-1") && auditor.Text().Contains("Auditor draft"), Why(auditor));
        var findingUrl = auditor.Url.Split('&')[0];
        Check("finding: title is encoded, not markup", auditor.Body.Contains("not reconciled &lt;5 days &amp; more") && !auditor.Body.Contains("<5 days & more"));
        Check("finding: submission problems list evidence and criteria", auditor.Text().Contains("Evidence (at least one") && auditor.Text().Contains("Criteria (a cited clause"));
        auditor.Post("SubmitButton");
        Check("finding: submit refused without evidence", auditor.Errors().Contains("Evidence"), Why(auditor));

        var content = new Dictionary<string, string>
        {
            ["CriteriaBox"] = "E2E synthetic cash policy CP-1, para 4 (daily reconciliation).",
            ["EffectBox"] = "Differences in cash may go undetected (synthetic).",
            ["RecommendationBox"] = "Reconcile the cash register daily and record the reviewer's sign-off.",
            ["CauseBox"] = "No second-person check at the branch (synthetic)."
        };
        auditor.Get(findingUrl);
        auditor.Post("SaveButton", content);
        Check("finding: a cause without its basis is refused", auditor.Errors().Contains("basis"), Why(auditor));
        auditor.Get(findingUrl);
        content["BasisBox"] = "Walkthrough with the branch manager (E2E synthetic).";
        auditor.Post("SaveButton", content, new() { ["SeriousBox"] = true });
        Check("finding: content saved with cause, basis and the serious flag", Saved(auditor), Why(auditor));
        auditor.Post("re:=Link$", new() { ["LinkList"] = "text:purchase_invoices_planted.csv" });
        Check("finding: evidence file linked", Saved(auditor) && auditor.Links("^/Evidence/Download\\?id=").Count == 1, Why(auditor));
        auditor.Post("SubmitButton");
        Check("finding: submitted for review", Saved(auditor) && auditor.Text().Contains("In review") && auditor.Text().Contains("Auditor-confirmed, awaiting approval"), Why(auditor));
        Check("finding: the preparer gets no approve or note buttons", !auditor.HasButton("ApproveButton") && !auditor.HasButton("RaiseNoteButton"));

        // ------------------------------------------------ review notes and four-eyes approval
        reviewer.Get(findingUrl);
        reviewer.Post("RaiseNoteButton", new() { ["ReviewNoteBox"] = "E2E: attach the list of sampled days." });
        Check("review: reviewer raises a note", Saved(reviewer) && reviewer.Text().Contains("attach the list of sampled days"), Why(reviewer));
        Check("review: the reviewer role cannot approve", !reviewer.HasButton("ApproveButton"));
        lead.Get(findingUrl);
        lead.Post("ApproveButton");
        Check("review: approval refused while a note is open", lead.Errors().Contains("review note"), Why(lead));
        reviewer.Get(findingUrl);
        reviewer.Post("re:NotesRepeater\\$ctl00\\$[^=]*=Clear");
        Check("review: the raiser clears the note", Saved(reviewer) && reviewer.Text().Contains("cleared by"), Why(reviewer));
        lead.Get(findingUrl);
        lead.Post("ApproveButton");
        Check("review: the lead approves; the finding is final", Saved(lead) && lead.Text().Contains("Final (approved)"), Why(lead));

        // ------------------------------------------------ escalation before issue
        Check("issue: serious finding shows escalation not recorded", lead.Text().Contains("Record the escalation before the finding is issued"));
        lead.Post("re:=Issue finding", new() { ["ResponderList"] = "text:Cy Client", ["DueBox"] = DateTime.UtcNow.Date.AddDays(14).ToString("yyyy-MM-dd") });
        Check("issue: refused before escalation is recorded", lead.Errors().Contains("escalation"), Why(lead));
        lead.Get(findingUrl);
        lead.Post("re:=Record escalation", new() { ["EscalatedToBox"] = "E2E Audit Committee secretary", ["EscalationRefBox"] = "E2E-ESC-1" });
        Check("issue: escalation recorded", Saved(lead) && lead.Text().Contains("Escalated to E2E Audit Committee secretary"), Why(lead));
        lead.Post("re:=Issue finding", new() { ["ResponderList"] = "text:Cy Client", ["DueBox"] = DateTime.UtcNow.Date.AddDays(14).ToString("yyyy-MM-dd") });
        Check("issue: issued to the client contributor", Saved(lead) && lead.Text().Contains("Issued") && lead.Text().Contains("Responder: Cy Client"), Why(lead));

        // ------------------------------------------------ the client responds and remediates
        client.Get("/Findings/Mine");
        Check("client: My audit findings lists the issued finding", client.Links("^/Findings/Finding\\?id=").Count == 1 && client.Text().Contains("OBS-1"), Why(client));
        client.Get(findingUrl);
        Check("client: sees the finding without internal review material", client.Status == 200 && !client.Text().Contains("Review and approval") && !client.Text().Contains("Criteria and evidence")
            && !client.Text().Contains("attach the list of sampled days") && !client.Text().Contains("E2E Audit Committee"), Why(client));
        Check("client: no team-only buttons", !client.HasButton("ApproveButton") && !client.HasButton("SaveButton"));
        client.Post("re:=Record response", new() { ["StanceList"] = "text:Agreed", ["ResponseTextBox"] = "E2E: management agrees; daily reconciliation starts at once." });
        Check("client: response recorded and labelled as management's", Saved(client) && client.Text().Contains("Entered by management"), Why(client));
        client.Post("re:=Add$", new() { ["NewActionBox"] = "E2E: start daily reconciliation with sign-off.", ["NewOwnerBox"] = "Branch manager (synthetic)", ["NewTargetBox"] = DateTime.UtcNow.Date.AddDays(-1).ToString("yyyy-MM-dd") });
        Check("client: action added; past target shows overdue", Saved(client) && client.Text().Contains("start daily reconciliation") && client.Text().Contains("Overdue"), Why(client));

        partner.Get("/Findings/Tracker");
        Check("tracker: partner sees the overdue action", partner.Status == 200 && partner.Text().Contains("Action 1: E2E: start daily reconciliation") && partner.Text().Contains("Overdue"), Why(partner));
        client.Get("/Findings/Tracker");
        Check("tracker: the client is pointed to My audit findings", client.Status == 200 && client.Text().Contains("The tracker is for audit-firm members"), Why(client));

        client.Get(findingUrl);
        client.Post("re:ActionsRepeater\\$ctl00\\$[^=]*=Update", new() { ["re:ActionsRepeater\\$ctl00\\$ActionStatusList"] = "text:Implemented" });
        Check("client: implemented needs a note", client.Errors().Contains("What was implemented"), Why(client));
        client.Get(findingUrl);
        client.Post("re:ActionsRepeater\\$ctl00\\$[^=]*=Update", new()
        {
            ["re:ActionsRepeater\\$ctl00\\$ActionStatusList"] = "text:Implemented", ["re:ActionsRepeater\\$ctl00\\$ImplementedBox"] = "E2E: reconciliations signed daily since this week."
        });
        Check("client: action marked implemented", Saved(client) && client.Text().Contains("Implemented (Cy Client)"), Why(client));
        Check("client: cannot verify their own action", !client.HasButton("re:=Verify and close"));

        // ------------------------------------------------ verification and closure
        lead.Get(findingUrl);
        lead.Post("re:ActionsRepeater\\$ctl00\\$[^=]*=Verify and close", new() { ["re:ActionsRepeater\\$ctl00\\$VerifyBox"] = "E2E: inspected five daily reconciliations." });
        Check("remediation: the lead verifies and closes the action", Saved(lead) && lead.Text().Contains("Verified and closed by"), Why(lead));
        lead.Post("re:=Close finding");
        Check("closure: the lead closes the finding", Saved(lead) && lead.Text().Contains("Closed by"), Why(lead));

        // ------------------------------------------------ report: draft, generate, partner sign-off
        lead.Get(home);
        lead.Post("re:=Start a report version");
        Check("report: draft started with the concurrent-audit template", Saved(lead) && lead.Url.Contains("/Findings/Report?id=") && lead.Text().Contains("Concurrent audit report"), Why(lead));
        var reportUrl = lead.Url.Split('&')[0];
        Check("report: draft banner", lead.Text().Contains("DRAFT – not signed. Not a final report."));
        lead.Post("SaveButton", new() { ["SummaryBox"] = "E2E synthetic summary: one high-rated observation on cash, remediated and closed.", ["LimitationsBox"] = "E2E: sample-based testing on synthetic data." });
        Check("report: summary and limitations saved", Saved(lead), Why(lead));
        lead.Post("GenerateButton");
        Check("report: generated with a verified SHA-256", Saved(lead) && lead.Text().Contains("(verified)") && lead.Text().Contains("OBS-1"), Why(lead));
        Check("report: lists paras 22 and 24 sections", lead.Text().Contains("para 22") && lead.Text().Contains("para 24"));
        Check("report: content is encoded", lead.Body.Contains("not reconciled &lt;5 days &amp; more") && !lead.Body.Contains("<5 days & more"));
        Check("report: never says fraud", !lead.Text().ToLowerInvariant().Contains("fraud"));
        Check("report: the lead cannot sign", !lead.HasButton("re:=Sign report"));
        partner.Get(reportUrl);
        partner.Post("re:=Sign report", new() { ["SignNoteBox"] = "E2E sign-off." });
        var needsAck = partner.Errors().Contains("Acknowledge");
        if (needsAck)
        {
            Check("report: unresolved items must be acknowledged", true);
            partner.Get(reportUrl);
            partner.Post("re:=Sign report", new() { ["SignNoteBox"] = "E2E sign-off." }, new() { ["AcknowledgeBox"] = true });
        }
        Check("report: the partner signs", Saved(partner) && partner.Text().Contains("Signed by Pat Partner"), Why(partner));
        lead.Get(reportUrl);
        Check("report: signed report has no edit or generate buttons", !lead.HasButton("SaveButton") && !lead.HasButton("GenerateButton"));

        // ------------------------------------------------ isolation
        foreach (var (who, b, urls) in new[] { ("client contributor", client, new[] { home, reportUrl }), ("other organisation", outsider, new[] { home, reportUrl, findingUrl }) })
        {
            foreach (var url in urls)
            {
                b.Get(url);
                Check($"{who}: {url.Split('?')[0]} is 404", NotFound(b), "HTTP " + b.Status);
            }
        }
        outsider.Get("/Findings/Tracker?org=" + s.OrgId);
        Check("other organisation: tracker is 404", NotFound(outsider), "HTTP " + outsider.Status);
        auditor.Get("/Findings/Finding?id=" + Guid.NewGuid());
        Check("unknown finding id is 404", NotFound(auditor), "HTTP " + auditor.Status);
        auditor.Get("/Findings/Report?id=not-a-guid");
        Check("malformed report id is 404", NotFound(auditor), "HTTP " + auditor.Status);
        var anon = new Browser("anon10");
        anon.Get(findingUrl, follow: false);
        Check("anonymous finding redirects to sign-in", anon.Status == 302 && (anon.Location ?? "").Contains("/Account/Login"));
    }
}
