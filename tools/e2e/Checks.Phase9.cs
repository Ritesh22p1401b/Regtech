using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

/// <summary>Phase 9: imports from evidence, validation and acceptance, rule runs, dispositions, parameters, samples and isolation.</summary>
static partial class Checks
{
    static string FixtureDir()
    {
        var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Regtech.slnx"))) dir = dir.Parent;
        if (dir == null) throw new Exception("run from inside the repository");
        return Path.Combine(dir.FullName, "tests", "Regtech.Tests", "Analytics", "Fixtures");
    }

    /// <summary>Index of a rule in the rules repeater (AnalyticsRules.All order).</summary>
    static string RuleItem(string code)
    {
        var order = new[] { "JE-BALANCE", "JE-HOURS", "JE-SOD", "INV-DUPLICATE", "INV-SEQUENCE", "TXN-DUPLICATE", "RECON-BANK-CASH", "RECON-CONTROL", "THREE-WAY", "EVIDENCE-GAP", "TXN-THRESHOLD", "LOAN-DPD", "LOAN-SANCTION-EVIDENCE", "LOAN-SANCTION-AUTHORITY", "KYC-FIELDS" };
        return "RulesRepeater\\$ctl" + Array.IndexOf(order, code).ToString("00") + "\\$";
    }

    static void Phase9(State s, Browser auditor, Browser lead, Browser reviewer, Browser client, Browser outsider)
    {
        var fixtures = FixtureDir();
        var home = "/Analytics/?engagement=" + s.EngagementId;

        // ------------------------------------------------ engagement link and empty state
        auditor.Get("/Engagements/Detail?id=" + s.EngagementId);
        Check("analytics: engagement links to transaction analytics", auditor.Links("^/Analytics/\\?engagement=").Count == 1);
        auditor.Get(home);
        Check("analytics: overview opens with 15 rules and no imports", auditor.Status == 200 && auditor.Text().Contains("No imports yet") && auditor.Text().Contains("LOAN-DPD") && auditor.Text().Contains("KYC-FIELDS"), Why(auditor));
        Check("analytics: no CSV/XLSX evidence yet, upload hint shown", auditor.Text().Contains("Upload the extract as engagement evidence first"));

        // ------------------------------------------------ evidence: request, send, upload the extracts
        lead.Get("/Evidence/?engagement=" + s.EngagementId);
        lead.Post("CreateRequestButton", new()
        {
            ["Category"] = "Analytics", ["RequestTitle"] = "Transaction extracts (E2E synthetic)", ["DueDate"] = DateTime.UtcNow.Date.AddDays(14).ToString("yyyy-MM-dd")
        });
        Check("evidence: extract request created", Saved(lead) && lead.Url.Contains("/Evidence/Request?id="), Why(lead));
        var requestUrl = lead.Url.Split('&')[0];
        lead.Post("SendButton");
        Check("evidence: extract request sent", Saved(lead), Why(lead));
        foreach (var name in new[] { "purchase_invoices_planted.csv", "sales_invoices_planted.xlsx" })
        {
            auditor.Get(requestUrl);
            auditor.Upload("UploadButton", "EvidenceUpload", name, File.ReadAllBytes(Path.Combine(fixtures, name)));
            Check("evidence: auditor uploads " + name, Saved(auditor) && auditor.Text().Contains(name), Why(auditor));
        }

        // ------------------------------------------------ import a CSV: validate, completeness, accept
        auditor.Get(home);
        auditor.Post("re:=Start import", new() { ["FileList"] = "text:purchase_invoices_planted.csv", ["DatasetList"] = "text:Purchase invoices" });
        Check("import: created from evidence", Saved(auditor) && auditor.Url.Contains("/Analytics/Import?id="), Why(auditor));
        var importUrl = auditor.Url.Split('&')[0];
        Check("import: draft shows file hash and suggested mapping", auditor.Text().Contains("SHA-256") && auditor.FieldValue("MappingRepeater$ctl00$ColumnList") != "-1");
        auditor.Post("re:=Validate rows");
        Check("import: validated, no rows rejected", Saved(auditor) && auditor.Text().Contains("0 rejected") && auditor.Text().Contains("Validated"), Why(auditor));
        Check("import: cannot accept before control totals or a note", auditor.Text().Contains("control totals"));
        Check("import: Accept is disabled until completeness is recorded", System.Text.RegularExpressions.Regex.IsMatch(auditor.Body, "value=\"Accept population\"[^>]*disabled"));
        auditor.Post("re:=Record control totals", new() { ["CompletenessBox"] = "E2E: synthetic extract; the source system gives no control totals." });
        Check("import: completeness note recorded", Saved(auditor), Why(auditor));
        auditor.Post("re:=Accept population");
        Check("import: accepted", Saved(auditor) && auditor.Text().Contains("accepted by"), Why(auditor));
        Check("import: accepted import offers sampling", auditor.HasButton("re:=Draw sample"));

        // ------------------------------------------------ XLSX: sheet and header row re-suggest the mapping
        auditor.Get(home);
        auditor.Post("re:=Start import", new() { ["FileList"] = "text:sales_invoices_planted.xlsx", ["DatasetList"] = "text:Sales invoices" });
        Check("xlsx import: created on the first sheet", Saved(auditor) && auditor.FieldValue("SheetList") == "Cover", Why(auditor));
        auditor.Post("re:=Save layout and mapping", new() { ["SheetList"] = "Register", ["HeaderRowBox"] = "3" });
        Check("xlsx import: Register sheet, header row 3, mapping re-suggested", Saved(auditor) && auditor.OptionTexts("MappingRepeater$ctl00$ColumnList").Contains("1: invoiceRef"), Why(auditor));
        auditor.Post("re:=Validate rows");
        Check("xlsx import: rows validated from the Register sheet", Saved(auditor) && auditor.Text().Contains("7 read"), Why(auditor));

        // ------------------------------------------------ parameters: lead only, with a source
        auditor.Get(home);
        Check("parameters: auditor has no Save parameters button", !auditor.HasButton("re:=Save parameters"));
        lead.Get(home);
        var hours = RuleItem("JE-HOURS");
        lead.Post("re:" + hours + "[^=]*=Save parameters", new()
        {
            ["re:" + hours + "ParamsRepeater\\$ctl01\\$ValueBox"] = "09:30", ["re:" + hours + "ParamsRepeater\\$ctl02\\$ValueBox"] = "18:00",
            ["re:" + hours + "ParamsRepeater\\$ctl03\\$ValueBox"] = "Mon,Tue,Wed,Thu,Fri", ["re:" + hours + "SourceBox"] = ""
        });
        Check("parameters: refused without a source", lead.Errors().Contains("Source"), Why(lead));
        lead.Get(home);
        lead.Post("re:" + hours + "[^=]*=Save parameters", new()
        {
            ["re:" + hours + "ParamsRepeater\\$ctl01\\$ValueBox"] = "09:30", ["re:" + hours + "ParamsRepeater\\$ctl02\\$ValueBox"] = "18:00",
            ["re:" + hours + "ParamsRepeater\\$ctl03\\$ValueBox"] = "Mon,Tue,Wed,Thu,Fri", ["re:" + hours + "SourceBox"] = "E2E synthetic policy SYN-HRS (test values)"
        });
        Check("parameters: recorded by the lead with a source", Saved(lead) && lead.Text().Contains("Parameters from E2E synthetic policy SYN-HRS"), Why(lead));

        // ------------------------------------------------ runs
        auditor.Get(home);
        auditor.Post("re:" + hours + "[^=]*=Run rule");
        Check("run: JE-HOURS without journal data is blocked, not clean", Saved(auditor) && auditor.Text().Contains("Blocked – missing data"), Why(auditor));
        auditor.Get(home);
        auditor.Post("re:" + RuleItem("INV-DUPLICATE") + "[^=]*=Run rule");
        Check("run: INV-DUPLICATE completed", Saved(auditor) && auditor.Url.Contains("/Analytics/Run?id=") && auditor.Text().Contains("RUN-2 · INV-DUPLICATE"), Why(auditor));
        var runUrl = auditor.Url.Split('&')[0];
        Check("run: reproduced from the stored rows", auditor.Text().Contains("Reproduced: re-running the rule"));
        Check("run: two planted duplicate pairs, with source rows", auditor.Text().Contains("#2") && !auditor.Text().Contains("#3") && auditor.Text().Contains("purchase_invoices_planted.csv row"));
        Check("run: never says fraud", !auditor.Text().ToLowerInvariant().Contains("fraud"));
        Check("run: the runner cannot dispose", !auditor.HasButton("re:=Record") && auditor.Text().Contains("You ran this rule"));

        reviewer.Get(runUrl);
        reviewer.Post("re:ExceptionsRepeater\\$ctl00\\$[^=]*=Record", new() { ["re:ExceptionsRepeater\\$ctl00\\$DispositionList"] = "text:False positive" });
        Check("dispose: false positive needs a reason", reviewer.Errors().Contains("reason the exception is a false positive"), Why(reviewer));
        reviewer.Get(runUrl);
        reviewer.Post("re:ExceptionsRepeater\\$ctl00\\$[^=]*=Record", new()
        {
            ["re:ExceptionsRepeater\\$ctl00\\$DispositionList"] = "text:Explained", ["re:ExceptionsRepeater\\$ctl00\\$NoteBox"] = "E2E: vendor re-sent the invoice; one copy unpaid."
        });
        Check("dispose: reviewer records an explanation", Saved(reviewer) && reviewer.Text().Contains("vendor re-sent the invoice"), Why(reviewer));

        // ------------------------------------------------ sample
        auditor.Get(importUrl);
        auditor.Post("re:=Draw sample", new() { ["MethodList"] = "text:Random", ["RandomSizeBox"] = "3", ["SeedBox"] = "2026", ["RationaleBox"] = "E2E: three items at random." });
        Check("sample: drawn and reproduced", Saved(auditor) && auditor.Url.Contains("/Analytics/Sample?id=") && auditor.Text().Contains("Reproduced: drawing again"), Why(auditor));
        var sampleUrl = auditor.Url.Split('&')[0];
        Check("sample: three rows selected with seed 2026", auditor.Text().Contains("3 selected") && auditor.Text().Contains("seed 2026"));

        // ------------------------------------------------ isolation
        foreach (var (who, b) in new[] { ("client contributor", client), ("other organisation", outsider) })
        {
            foreach (var url in new[] { home, importUrl, runUrl, sampleUrl })
            {
                b.Get(url);
                Check($"{who}: {url.Split('?')[0]} is 404", NotFound(b), "HTTP " + b.Status);
            }
        }
        auditor.Get("/Analytics/Run?id=" + Guid.NewGuid());
        Check("unknown run id is 404", NotFound(auditor), "HTTP " + auditor.Status);
        auditor.Get("/Analytics/Import?id=not-a-guid");
        Check("malformed import id is 404", NotFound(auditor), "HTTP " + auditor.Status);
        var anon = new Browser("anon9");
        anon.Get(home, follow: false);
        Check("anonymous analytics redirects to sign-in", anon.Status == 302 && (anon.Location ?? "").Contains("/Account/Login"));
    }
}
