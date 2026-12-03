using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

static partial class Checks
{
    static int _pass, _fail;

    static void Check(string name, bool ok, string detail = null)
    {
        if (ok) _pass++; else _fail++;
        Console.WriteLine((ok ? "PASS " : "FAIL ") + name + (ok || detail == null ? "" : "\n       " + detail));
    }

    static bool Saved(Browser b) => b.Status == 200 && b.Url.Contains("msg=") && b.Errors() == "";
    static string Why(Browser b) => $"HTTP {b.Status} {b.Url.Replace(Browser.Base, "")} errors: {b.Errors()}";
    static bool NotFound(Browser b) => b.Status == 404;

    static string Row(int i) => "ItemsRepeater\\$ctl" + i.ToString("00") + "\\$";

    static List<int> PopulationIndices(Browser b) =>
        Regex.Matches(b.Text(), "pop\\. #(\\d+)").Cast<Match>().Select(m => int.Parse(m.Groups[1].Value)).ToList();

    public static int Run()
    {
        var s = State.Load();
        var pw = s.Password;
        var auditor = Browser.Login("auditor@e2e.test", pw, "auditor");
        var lead = Browser.Login("lead@e2e.test", pw, "lead");
        var reviewer = Browser.Login("reviewer@e2e.test", pw, "reviewer");
        var partner = Browser.Login("partner@e2e.test", pw, "partner");
        var client = Browser.Login("client@e2e.test", pw, "client");
        var outsider = Browser.Login("outsider@e2e.test", pw, "outsider");
        var today = DateTime.UtcNow.Date.ToString("yyyy-MM-dd");

        // ------------------------------------------------ navigation and anonymous access
        auditor.Get("/");
        Check("nav: desktop master links Audit procedures", auditor.Links("^/Audit/Procedures$").Count == 1);
        var mobile = new Browser("anon-mobile", "Mozilla/5.0 (iPhone; CPU iPhone OS 17_0 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/17.0 Mobile/15E148 Safari/604.1");
        var anon = new Browser("anon");
        anon.Get("/Audit/Procedures", follow: false);
        Check("anonymous /Audit/Procedures redirects to sign-in", anon.Status == 302 && (anon.Location ?? "").Contains("/Account/Login"), $"HTTP {anon.Status} {anon.Location}");
        anon.Get("/Engagements/Workpaper?id=" + Guid.NewGuid(), follow: false);
        Check("anonymous workpaper redirects to sign-in", anon.Status == 302 && (anon.Location ?? "").Contains("/Account/Login"));

        // ------------------------------------------------ procedure library
        auditor.Get("/Audit/Procedures");
        Check("procedures: organisation chooser lists the firm", auditor.Text().Contains("E2E Audit Firm") && !auditor.Text().Contains("E2E Other Firm"));
        auditor.Get("/Audit/Procedures?org=" + s.OrgId);
        Check("procedures: library opens for the auditor", auditor.Status == 200 && auditor.HasButton("CreateButton") == false && auditor.Body.Contains("New procedure"), Why(auditor));
        auditor.Post("re:\\$ctl\\d+=Add starter drafts");
        Check("starter: added", Saved(auditor) && auditor.Text().Contains("Starter drafts added"), Why(auditor));
        var starterLinks = auditor.Links("^/Audit/Procedure\\?id=");
        Check("starter: 14 draft procedures listed", starterLinks.Count == 14, "count " + starterLinks.Count);
        auditor.Post("re:\\$ctl\\d+=Add starter drafts");
        Check("starter: second run adds nothing (codes skipped)", auditor.Links("^/Audit/Procedure\\?id=").Count == 14);

        lead.Get(starterLinks[0]);
        Check("starter draft: shows starter warning and missing fields", lead.Text().Contains("Created from the para 11 starter") && lead.Text().Contains("Needed before approval"));
        Check("starter draft: incomplete, so no Approve button for a manager", !lead.HasButton("ApproveButton"));

        client.Get("/Audit/Procedures?org=" + s.OrgId);
        Check("client contributor: procedure library is 404", NotFound(client), "HTTP " + client.Status);
        client.Get(starterLinks[0]);
        Check("client contributor: procedure is 404", NotFound(client), "HTTP " + client.Status);
        outsider.Get(starterLinks[0]);
        Check("other organisation: procedure is 404", NotFound(outsider), "HTTP " + outsider.Status);
        outsider.Get("/Audit/Procedures?org=" + s.OrgId);
        Check("other organisation: library is 404", NotFound(outsider), "HTTP " + outsider.Status);

        // A complete procedure written by the auditor.
        auditor.Get("/Audit/Procedures?org=" + s.OrgId);
        auditor.Post("re:\\$ctl\\d+=Create draft", new() { ["CodeBox"] = "E2E-CASH", ["AreaBox"] = "Cash", ["TitleBox"] = "Cash balance verification (E2E)" });
        Check("procedure: created by auditor", Saved(auditor) && auditor.Url.Contains("/Audit/Procedure?id="), Why(auditor));
        var procUrl = auditor.Url.Split('&')[0];
        var fields = new Dictionary<string, string>
        {
            ["ObjectiveBox"] = "Confirm vault cash agrees with the cash balance in the books.",
            ["CriterionBox"] = "Physical cash equals the GL cash balance within the tolerance.",
            ["EvidenceBox"] = "Cash balance book, GL extract, vault register.",
            ["PopulationBox"] = "Daily cash balances for the quarter.",
            ["StepsBox"] = "1. Extract daily balances.\n2. Compare with vault register.\n3. Count cash physically on the visit day.",
            ["ExpectedBox"] = "No differences beyond the tolerance.",
            ["ExceptionsBox"] = "Any difference above the tolerance; any unrecorded excess or shortage.",
            ["LimitationsBox"] = "Counts reflect the visit day only.",
            ["SourceBox"] = "Bank concurrent-audit policy (synthetic E2E data).",
            ["SamplingList"] = "text:Random",
            ["ToleranceBox"] = "1",
        };
        auditor.Post("SaveButton", fields, new() { ["PhysicalBox"] = true, ["AuditTypesList"] = "Concurrent Audit", ["CategoriesList"] = "Commercial Bank" });
        Check("procedure: all fields saved", Saved(auditor) && !auditor.Text().Contains("Needed before approval"), Why(auditor) + " / " + auditor.Text().Substring(0, 400));
        Check("procedure: author sees no Approve button", !auditor.HasButton("ApproveButton"));
        auditor.Post("SaveButton", new() { ["ClausesBox"] = Guid.NewGuid().ToString() });
        Check("procedure: unverified clause citation refused", auditor.Errors().Contains("verified in a published version"), Why(auditor));

        lead.Get(procUrl);
        Check("procedure: manager sees Approve", lead.HasButton("ApproveButton"));
        lead.Post("ApproveButton");
        Check("procedure: approved by manager", Saved(lead) && lead.Text().Contains("Approved") && lead.Text().Contains("approved by Lee Lead"), Why(lead));
        Check("procedure: approved version is read-only (no Save)", !lead.HasButton("SaveButton") && lead.HasButton("RetireButton"));
        auditor.Get(procUrl);
        Check("procedure: auditor may start a new version", auditor.HasButton("NewVersionButton"));
        auditor.Post("NewVersionButton");
        Check("procedure: new version v2 is a draft", Saved(auditor) && auditor.Text().Contains("E2E-CASH v2") && auditor.HasButton("SaveButton"), Why(auditor));

        // ------------------------------------------------ workpapers
        var wpListUrl = "/Engagements/Workpapers?engagement=" + s.EngagementId;
        lead.Get("/Engagements/Detail?id=" + s.EngagementId);
        Check("engagement page links Workpapers", lead.Links("^/Engagements/Workpapers\\?engagement=").Count == 1);
        auditor.Get(wpListUrl);
        var procOptions = auditor.OptionTexts("ProcedureList");
        Check("workpapers: only the approved applicable procedure is offered", procOptions.Count == 2 && procOptions[1].StartsWith("E2E-CASH v1"), string.Join(" / ", procOptions));
        auditor.Post("re:\\$ctl\\d+=Create", new() { ["ProcedureList"] = "text:E2E-CASH v1", ["UnitList"] = "text:BR001" });
        Check("workpaper: created", Saved(auditor) && auditor.Url.Contains("/Engagements/Workpaper?id="), Why(auditor));
        var wpUrl = auditor.Url.Split('&')[0];
        Check("workpaper: shows procedure, unit and physical-verification card", auditor.Text().Contains("WP-1") && auditor.Text().Contains("BR001 Fort Branch") && auditor.Text().Contains("Physical verification"));

        client.Get(wpUrl);
        Check("client contributor: workpaper is 404", NotFound(client), "HTTP " + client.Status);
        outsider.Get(wpUrl);
        Check("other organisation: workpaper is 404", NotFound(outsider), "HTTP " + outsider.Status);
        outsider.Get(wpListUrl);
        Check("other organisation: workpaper list is 404", NotFound(outsider), "HTTP " + outsider.Status);
        partner.Get(wpUrl);
        Check("partner (org role) can open the workpaper", partner.Status == 200);

        auditor.Get(wpUrl);
        auditor.Post("SavePopulationButton", new()
        {
            ["PopulationBox"] = "Daily cash balances, Q3 2026", ["SourceBox"] = "CBS report CASH-01", ["SizeBox"] = "50",
            ["CompletenessBox"] = "Row count agreed to the CBS day-end log (92 days, 50 working days with balances).", ["MethodList"] = "text:Random"
        });
        Check("population: saved", Saved(auditor), Why(auditor));
        auditor.Post("re:\\$ctl\\d+=Draw / redraw sample", new() { ["SampleSizeBox"] = "5", ["SeedBox"] = "42" });
        var first = PopulationIndices(auditor);
        Check("sampling: 5 items drawn with seed 42", Saved(auditor) && first.Count == 5 && auditor.Text().Contains("seed 42"), Why(auditor) + " indices " + string.Join(",", first));
        auditor.Post("re:\\$ctl\\d+=Draw / redraw sample", new() { ["SampleSizeBox"] = "5", ["SeedBox"] = "42" });
        var second = PopulationIndices(auditor);
        Check("sampling: same seed redraw selects the same items", first.SequenceEqual(second), string.Join(",", first) + " vs " + string.Join(",", second));
        auditor.Post("re:\\$ctl\\d+=Draw / redraw sample", new() { ["SampleSizeBox"] = "5", ["SeedBox"] = "43" });
        var third = PopulationIndices(auditor);
        auditor.Post("re:\\$ctl\\d+=Draw / redraw sample", new() { ["SampleSizeBox"] = "5", ["SeedBox"] = "42" });
        Check("sampling: different seed differs; seed 42 restored", !third.SequenceEqual(first) && PopulationIndices(auditor).SequenceEqual(first));
        Check("submission: blocked while items untested (no Submit button)", !auditor.HasButton("SubmitButton") && auditor.Text().Contains("item(s) have no result yet"));

        // Results: item 0 compared within tolerance, item 1 compared outside, others manual.
        auditor.Post("re:" + Row(0) + ".*=Record", new() { ["re:" + Row(0) + "ExpectedBox$"] = "100000", ["re:" + Row(0) + "ObservedBox$"] = "100000.50" });
        Check("result: within tolerance computed as Pass", Saved(auditor) && Regex.IsMatch(auditor.Body, "ItemsRepeater_ResultList_0\"[^>]*>(?:(?!</select>).)*selected=\"selected\" value=\"1\"", RegexOptions.Singleline) , Why(auditor));
        auditor.Post("re:" + Row(1) + ".*=Record", new() { ["re:" + Row(1) + "ExpectedBox$"] = "100000", ["re:" + Row(1) + "ObservedBox$"] = "98000", ["re:" + Row(1) + "ResultList$"] = "text:Pass" });
        Check("result: difference beyond tolerance computed as Exception (manual Pass ignored)",
            Saved(auditor) && Regex.IsMatch(auditor.Body, "ItemsRepeater_ResultList_1\"[^>]*>(?:(?!</select>).)*selected=\"selected\" value=\"2\"", RegexOptions.Singleline) && auditor.Text().Contains("Value Comparison"), Why(auditor));
        auditor.Post("re:" + Row(2) + ".*=Record", new() { ["re:" + Row(2) + "ResultList$"] = "text:Not Applicable" });
        Check("result: Not applicable without a note refused", auditor.Errors().Contains("not applicable"), Why(auditor));
        auditor.Get(wpUrl);
        foreach (var i in new[] { 2, 3, 4 })
        {
            auditor.Post("re:" + Row(i) + ".*=Record", new() { ["re:" + Row(i) + "ResultList$"] = "text:Pass", ["re:" + Row(i) + "NoteBox$"] = "Agreed to vault register." });
            if (!Saved(auditor)) Check("result: manual pass item " + i, false, Why(auditor));
        }
        Check("submission: exception record required", auditor.Text().Contains("Item 2 is an exception: record the exception"));
        Check("submission: physical verification required", auditor.Text().Contains("must record it. Documents alone are not physical verification"));

        auditor.Post("re:\\$ctl\\d+=Add exception", new() { ["ExceptionItemList"] = "text:Item 2", ["ExceptionTextBox"] = "Cash short by 2,000 against the GL balance.", ["SeverityList"] = "text:Major" }, new() { ["SuspectedBox"] = true });
        Check("exception: recorded (Major, suspected)", Saved(auditor) && auditor.Text().Contains("Suspected irregularity"), Why(auditor));
        auditor.Post("re:ExceptionsRepeater\\$ctl00\\$.*=Dispose", new() { ["re:ExceptionsRepeater\\$ctl00\\$DispositionList$"] = "text:Rectified", ["re:ExceptionsRepeater\\$ctl00\\$DispNoteBox$"] = "Rectified" });
        Check("exception: major/suspected cannot be 'rectified on the spot'", auditor.Errors().Length > 0, Why(auditor));
        auditor.Get(wpUrl);
        auditor.Post("re:ExceptionsRepeater\\$ctl00\\$.*=Dispose", new()
        {
            ["re:ExceptionsRepeater\\$ctl00\\$DispositionList$"] = "text:Investigation", ["re:ExceptionsRepeater\\$ctl00\\$DispNoteBox$"] = "Referred to IAD (HO) and the CVO.",
            ["re:ExceptionsRepeater\\$ctl00\\$DispRefBox$"] = "IAD/E2E/001", ["re:ExceptionsRepeater\\$ctl00\\$DispDateBox$"] = today
        });
        Check("exception: referred for investigation", Saved(auditor) && auditor.Text().Contains("IAD/E2E/001"), Why(auditor));
        Check("wording: the workpaper page never says 'fraud'", !Regex.IsMatch(auditor.Text(), "fraud", RegexOptions.IgnoreCase));

        auditor.Post("re:\\$ctl\\d+=I performed it", new() { ["PhysicalDateBox"] = today, ["PhysicalPlaceBox"] = "BR001 vault", ["PhysicalNoteBox"] = "Counted cash with the branch manager present." });
        Check("physical verification: recorded by the auditor", Saved(auditor) && auditor.Text().Contains("Performed by Ash Auditor"), Why(auditor));
        auditor.Post("SaveNarrativeButton", new() { ["NarrativeBox"] = "Five daily balances tested; one shortage referred for investigation." });
        Check("narrative: saved", Saved(auditor), Why(auditor));
        Check("submission: allowed now", auditor.HasButton("SubmitButton"), string.Join(" | ", Regex.Matches(auditor.Body, "text-warning small\">(.*?)</ul>", RegexOptions.Singleline).Cast<Match>().Select(m => m.Value)));
        auditor.Post("SubmitButton");
        Check("submit: workpaper submitted with 'Exceptions noted'", Saved(auditor) && auditor.Text().Contains("Submitted") && auditor.Text().Contains("matches the result stored at submission"), Why(auditor));
        Check("submit: preparer cannot review or sign off", !auditor.HasButton("SignOffButton") && !auditor.HasButton("re:=Raise note") && !auditor.HasButton("re:ItemsRepeater.*=Record"));

        // ------------------------------------------------ review
        reviewer.Get(wpUrl);
        Check("review: reviewer sees sign-off", reviewer.HasButton("SignOffButton"));
        reviewer.Post("re:\\$ctl\\d+=Raise note", new() { ["ReviewNoteBox"] = "Attach the vault register page for item 2." });
        Check("review: note raised; sign-off hidden while open", Saved(reviewer) && !reviewer.HasButton("SignOffButton"), Why(reviewer));
        reviewer.Post("re:\\$ctl\\d+=Return", new() { ["ReviewNoteBox"] = "Respond to the note, then resubmit." });
        Check("review: returned to draft", Saved(reviewer) && reviewer.Text().Contains("Draft"), Why(reviewer));
        auditor.Get(wpUrl);
        Check("return: preparer sees the return note", auditor.Text().Contains("Returned by the reviewer: Respond to the note"));
        auditor.Post("re:NotesRepeater\\$ctl00\\$.*=Respond", new() { ["re:NotesRepeater\\$ctl00\\$ResponseBox$"] = "Vault register page linked in the file." });
        Check("return: preparer responds to the note", Saved(auditor) && auditor.Text().Contains("Response (Ash Auditor)"), Why(auditor));
        auditor.Post("SubmitButton");
        Check("return: resubmitted", Saved(auditor) && auditor.Text().Contains("Submitted"), Why(auditor));

        lead.Get(wpUrl);
        Check("sign-off: lead (not a tester) also could review", lead.HasButton("re:=Raise note"));
        reviewer.Get(wpUrl);
        reviewer.Post("re:NotesRepeater\\$ctl00\\$.*=Clear");
        Check("review: note cleared", Saved(reviewer) && reviewer.HasButton("SignOffButton"), Why(reviewer));
        reviewer.Post("SignOffButton");
        Check("sign-off: reviewed by the reviewer", Saved(reviewer) && reviewer.Text().Contains("Reviewed") && reviewer.Text().Contains("reviewed by Rae Reviewer"), Why(reviewer));
        auditor.Get(wpUrl);
        Check("reviewed: immutable for the preparer (no edit buttons)", !auditor.HasButton("re:=Record") && !auditor.HasButton("SubmitButton") && !auditor.HasButton("SaveNarrativeButton"));
        auditor.Get(wpListUrl);
        Check("workpaper list: shows Reviewed and Exceptions Noted", auditor.Text().Contains("Reviewed") && auditor.Text().Contains("Exceptions Noted"), auditor.Text());

        // ------------------------------------------------ concurrent-auditor register
        var regUrl = "/Audit/Auditors?entity=" + s.BankId;
        auditor.Get("/Audit/Auditors");
        Check("register: entity chooser lists both entities", auditor.Text().Contains("E2E Commercial Bank Ltd") && auditor.Text().Contains("E2E Small Finance Bank Ltd"));
        auditor.Get(regUrl);
        Check("register: auditor can view but not edit", auditor.Status == 200 && !auditor.HasButton("SaveAuditorButton") && !auditor.Body.Contains("Record policy"));
        client.Get(regUrl);
        Check("register: client contributor gets 404", NotFound(client), "HTTP " + client.Status);
        outsider.Get(regUrl);
        Check("register: other organisation gets 404", NotFound(outsider), "HTTP " + outsider.Status);
        lead.Get(regUrl);
        Check("register: manager edits, but only a partner records the policy", lead.HasButton("SaveAuditorButton") && !lead.HasButton("re:=Record policy"));
        Check("register: no policy shows the strictest reading", lead.Text().Contains("No policy recorded"));
        partner.Get(regUrl);
        partner.Post("re:\\$ctl\\d+=Record policy", new() { ["PolicyReferenceBox"] = "Board res. E2E/2026/07", ["PolicyDateBox"] = "2026-04-15", ["BreakMonthsBox"] = "12" });
        Check("register: partner records the policy", Saved(partner) && partner.Text().Contains("Board res. E2E/2026/07"), Why(partner));

        lead.Get(regUrl);
        lead.Post("SaveAuditorButton", new() { ["NameBox"] = "E2E & Co Chartered Accountants", ["KindList"] = "text:External" });
        Check("register: external firm added (name encoded)", Saved(lead) && lead.Body.Contains("E2E &amp; Co Chartered Accountants"), Why(lead));
        lead.Post("re:\\$ctl\\d+=Add assignment", new() { ["AssignAuditorList"] = "text:E2E & Co", ["AssignUnitList"] = "text:BR001", ["StartBox"] = "2022-04-01" });
        Check("rotation: >3 years at one branch flagged (para 18(2))", Saved(lead) && Regex.IsMatch(lead.Text(), "Violation (\\(planned\\) )?Para 18\\(2\\)"), Why(lead) + " " + Regex.Match(lead.Text(), "E2E & Co.{0,600}").Value);
        lead.Post("re:\\$ctl\\d+=Add assignment", new() { ["AssignAuditorList"] = "text:E2E & Co", ["AssignUnitList"] = "text:BR002", ["StartBox"] = "2020-04-01", ["EndBox"] = "2022-03-31" });
        Check("rotation: >5 years continuous tenure with the bank flagged (para 18(1))", Saved(lead) && lead.Text().Contains("Para 18(1)"), Why(lead));
        lead.Post("SaveAuditorButton", new() { ["NameBox"] = "Retd. Officer E2E", ["KindList"] = "text:Retired", ["BirthBox"] = "1955-06-01" });
        lead.Post("re:\\$ctl\\d+=Add assignment", new() { ["AssignAuditorList"] = "text:Retd. Officer", ["AssignUnitList"] = "text:BR002", ["StartBox"] = "2025-04-01", ["EndBox"] = "2026-03-31" });
        Check("age: retired staff over 70 flagged (para 18(3))", Saved(lead) && lead.Text().Contains("Para 18(3)"), Why(lead));
        Check("register: violation count shown", Regex.IsMatch(lead.Text(), "[1-9]\\d* violation\\(s\\) as of"));
        var editLink = lead.Links("edit=").FirstOrDefault();
        lead.Get(editLink);
        lead.Post("SaveAuditorButton", new() { ["AuditorNoteBox"] = "Edited in E2E" });
        Check("register: auditor edited", Saved(lead) && lead.Text().Contains("Edited in E2E"), Why(lead));
        var before = Regex.Matches(lead.Body, "=Remove|value=\"Remove\"").Count;
        lead.Post("re:AuditorsRepeater\\$ctl\\d+\\$.*=Remove");
        Check("register: assignment removed", Saved(lead) && Regex.Matches(lead.Body, "value=\"Remove\"").Count == before - 1, Why(lead));
        lead.Get(regUrl + "&asof=2023-01-01");
        Check("register: as-of date rechecks (2023)", lead.Text().Contains("as of 01 Jan 2023"));
        lead.Get("/Audit/Auditors?entity=" + s.SfbId);
        Check("register: small finance bank shows rules not evaluated (para 3)", lead.Text().Contains("Not evaluated") && lead.Text().Contains("commercial banks only"));
        lead.Get(regUrl + "&edit=" + Guid.NewGuid());
        Check("register: unknown auditor id in edit is 404", NotFound(lead), "HTTP " + lead.Status);

        Phase9(s, auditor, lead, reviewer, client, outsider);
        Phase10(s, auditor, lead, reviewer, partner, client, outsider);
        Phase11(s, auditor, lead, client, outsider);
        Phase12(s, auditor, outsider);

        // ------------------------------------------------ health
        anon.Get("/Health.ashx");
        Check("health: 200", anon.Status == 200);
        mobile.Get("/Account/Login");
        mobile = Browser.Login("auditor@e2e.test", pw, "mobile");
        var m2 = new Browser("m2", "Mozilla/5.0 (iPhone; CPU iPhone OS 17_0 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/17.0 Mobile/15E148 Safari/604.1");
        m2.Get("/Account/Login");
        m2.Post("SignInButton", new() { ["Email"] = "auditor@e2e.test", ["Password"] = pw });
        m2.Get("/");
        Check("nav: mobile master links Audit procedures", m2.Body.Contains("<h1>ReguAudit AI</h1>") && m2.Links("^/Audit/Procedures$").Count == 1, m2.Url);

        Console.WriteLine($"\n{_pass} passed, {_fail} failed");
        return _fail == 0 ? 0 : 1;
    }
}
