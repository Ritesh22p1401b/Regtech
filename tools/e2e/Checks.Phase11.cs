using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

/// <summary>
/// Phase 11: the synthetic pack through the pages. Watermarked files are uploaded as evidence, imported at header row 2, the
/// policy parameters recorded with a source, and the three new rules find the planted exceptions and nothing else.
/// </summary>
static partial class Checks
{
    static string PackDir() => Path.GetFullPath(Path.Combine(FixtureDir(), "..", "..", "Validation", "Pack"));

    static void Phase11(State s, Browser auditor, Browser lead, Browser client, Browser outsider)
    {
        var pack = PackDir();
        var home = "/Analytics/?engagement=" + s.EngagementId;

        // ------------------------------------------------ evidence: request, send, upload the pack files
        lead.Get("/Evidence/?engagement=" + s.EngagementId);
        lead.Post("CreateRequestButton", new()
        {
            ["Category"] = "Advances", ["RequestTitle"] = "Phase 11 synthetic pack (E2E)", ["DueDate"] = DateTime.UtcNow.Date.AddDays(14).ToString("yyyy-MM-dd")
        });
        Check("p11 evidence: request created", Saved(lead) && lead.Url.Contains("/Evidence/Request?id="), Why(lead));
        var requestUrl = lead.Url.Split('&')[0];
        lead.Post("SendButton");
        Check("p11 evidence: request sent", Saved(lead), Why(lead));
        var names = new[] { "customer_kyc.csv", "loan_sanctions.csv" }
            .Concat(Directory.GetFiles(pack, "*.pdf").Select(Path.GetFileName).OrderBy(n => n, StringComparer.Ordinal)).ToList();
        var uploaded = 0;
        foreach (var name in names)
        {
            auditor.Get(requestUrl);
            auditor.Upload("UploadButton", "EvidenceUpload", name, File.ReadAllBytes(Path.Combine(pack, name)));
            if (Saved(auditor) && auditor.Text().Contains(name)) uploaded++;
        }
        Check("p11 evidence: 2 extracts and 10 sanction letters uploaded", uploaded == 12, uploaded + " of 12");
        auditor.Get(requestUrl);
        var download = auditor.Links("^/Evidence/Download\\?id=").FirstOrDefault();
        if (download != null) auditor.Get(download);
        Check("p11 evidence: a downloaded pack file carries the watermark", download != null && auditor.Status == 200 && auditor.Body.Contains("SYNTHETIC TEST DATA"), Why(auditor));

        // ------------------------------------------------ imports at header row 2 (row 1 is the watermark)
        foreach (var (file, dataset, rows) in new[] { ("loan_sanctions.csv", "Loan sanctions", 12), ("customer_kyc.csv", "Customer KYC", 20) })
        {
            auditor.Get(home);
            auditor.Post("re:=Start import", new() { ["FileList"] = "text:" + file, ["DatasetList"] = "text:" + dataset });
            Check("p11 import: " + file + " created", Saved(auditor) && auditor.Url.Contains("/Analytics/Import?id="), Why(auditor));
            auditor.Post("re:=Save layout and mapping", new() { ["HeaderRowBox"] = "2" });
            Check("p11 import: " + file + " header row 2 re-suggests the mapping", Saved(auditor) && auditor.FieldValue("MappingRepeater$ctl00$ColumnList") != "-1", Why(auditor));
            auditor.Post("re:=Validate rows");
            Check("p11 import: " + file + " " + rows + " rows read, none rejected", Saved(auditor) && auditor.Text().Contains(rows + " read") && auditor.Text().Contains("0 rejected"), Why(auditor));
            auditor.Post("re:=Record control totals", new() { ["CompletenessBox"] = "E2E: synthetic pack, row count from the Phase 11 manifest." });
            auditor.Post("re:=Accept population");
            Check("p11 import: " + file + " accepted", Saved(auditor) && auditor.Text().Contains("accepted by"), Why(auditor));
        }

        // ------------------------------------------------ policy parameters (lead, with a source)
        var authority = RuleItem("LOAN-SANCTION-AUTHORITY");
        var kyc = RuleItem("KYC-FIELDS");
        lead.Get(home);
        lead.Post("re:" + authority + "[^=]*=Save parameters", new()
        {
            ["re:" + authority + "ParamsRepeater\\$ctl01\\$ValueBox"] = "BM", ["re:" + authority + "SourceBox"] = "E2E synthetic delegation SYN-DOP (test values)"
        });
        Check("p11 parameters: malformed delegation matrix refused", lead.Errors().Contains("CODE=amount"), Why(lead));
        lead.Get(home);
        lead.Post("re:" + authority + "[^=]*=Save parameters", new()
        {
            ["re:" + authority + "ParamsRepeater\\$ctl01\\$ValueBox"] = "rm=50,00,000; BM=10,00,000; ZM=2,00,00,000", ["re:" + authority + "SourceBox"] = "E2E synthetic delegation SYN-DOP (test values)"
        });
        Check("p11 parameters: delegation matrix recorded in canonical form", Saved(lead) && lead.Body.Contains("value=\"BM=1000000; RM=5000000; ZM=20000000\""), Why(lead));
        lead.Get(home);
        lead.Post("re:" + kyc + "[^=]*=Save parameters", new()
        {
            ["re:" + kyc + "ParamsRepeater\\$ctl01\\$ValueBox"] = "name, dateOfBirth, address, idDocumentType, idDocumentRef, riskCategory",
            ["re:" + kyc + "SourceBox"] = "E2E synthetic KYC policy SYN-KYC (test values)"
        });
        Check("p11 parameters: KYC required fields recorded", Saved(lead) && lead.Text().Contains("Parameters from E2E synthetic KYC policy SYN-KYC"), Why(lead));

        // ------------------------------------------------ runs: planted exceptions and clean controls
        string Run(string code)
        {
            auditor.Get(home);
            auditor.Post("re:" + RuleItem(code) + "[^=]*=Run rule");
            return auditor.Text();
        }
        var t = Run("LOAN-SANCTION-EVIDENCE");
        Check("p11 run: LOAN-SANCTION-EVIDENCE flags SYNLN0004 and SYNLN0010 (P1) only",
            Saved(auditor) && t.Contains("No sanction evidence for loan SYNLN0004") && t.Contains("No sanction evidence for loan SYNLN0010") && !t.Contains("loan SYNLN0012") && !t.Contains("#3"), Why(auditor));
        Check("p11 run: P1 cites loan_sanctions.csv row 6", t.Contains("loan_sanctions.csv row 6"));
        t = Run("LOAN-SANCTION-AUTHORITY");
        Check("p11 run: LOAN-SANCTION-AUTHORITY flags SYNLN0006 (P2) only, not the boundary loans",
            Saved(auditor) && t.Contains("Loan SYNLN0006 sanctioned above the BM limit") && t.Contains("excess 500,000.00") && !t.Contains("SYNLN0003") && !t.Contains("SYNLN0011") && !t.Contains("#2"), Why(auditor));
        t = Run("KYC-FIELDS");
        Check("p11 run: KYC-FIELDS flags SYNC0007 and SYNC0015 (P6) only",
            Saved(auditor) && t.Contains("Customer SYNC0007") && t.Contains("Customer SYNC0015") && !t.Contains("SYNC0011") && !t.Contains("#3"), Why(auditor));
        Check("p11 run: P6 cites customer_kyc.csv rows 9 and 17", t.Contains("customer_kyc.csv row 9") && t.Contains("customer_kyc.csv row 17"));
        Check("p11 run: never says fraud", !t.ToLowerInvariant().Contains("fraud"));
        var runUrl = auditor.Url.Split('&')[0];

        // ------------------------------------------------ isolation
        foreach (var (who, b) in new[] { ("client contributor", client), ("other organisation", outsider) })
        {
            b.Get(runUrl);
            Check($"p11 {who}: KYC run is 404", NotFound(b), "HTTP " + b.Status);
        }
    }
}
