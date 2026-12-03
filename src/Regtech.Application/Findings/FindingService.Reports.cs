using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using Regtech.Application.Common;
using Regtech.Domain.Analytics;
using Regtech.Domain.Auditing;
using Regtech.Domain.Engagements;
using Regtech.Domain.Evidence;
using Regtech.Domain.Findings;
using Regtech.Domain.Organisations;
using Regtech.Domain.Risk;
using Regtech.Domain.Workpapers;

namespace Regtech.Application.Findings
{
    public sealed partial class FindingService
    {
        private const string ReportConflict = "This report was changed by someone else. Reload and try again.";

        // ================================================================ access

        private (AuditReport Report, EngagementAccess Engagement) LoadReport(Guid reportId, string operation, bool tracking = false)
        {
            var query = tracking ? Db.AuditReports : Db.AuditReports.AsNoTracking();
            var r = query.SingleOrDefault(x => x.Id == reportId);
            if (r == null) throw Access.Deny(null, "AuditReport", reportId, operation + ": not found");
            var e = Access.EngagementAccessFor(r.EngagementId);
            if (e == null || !e.CanView) throw Access.Deny(r.OrganisationId, "AuditReport", reportId, operation + ": not on team");
            return (r, e);
        }

        private (AuditReport Report, EngagementAccess Engagement) EditableReport(Guid reportId, string operation)
        {
            var x = LoadReport(reportId, operation, tracking: true);
            if (!(x.Engagement.IsLead || x.Engagement.IsPartner) || x.Engagement.Engagement.Status == EngagementStatus.Cancelled)
                throw Access.Deny(x.Report.OrganisationId, "AuditReport", reportId, operation + ": requires the engagement lead or a partner");
            if (x.Report.Status != ReportStatus.Draft) throw new ValidationFailedException("A signed report cannot be changed. Start a new version.");
            return x;
        }

        private List<ReportSummary> ReportSummaries(Guid engagementId)
        {
            var reports = Db.AuditReports.AsNoTracking().Where(r => r.EngagementId == engagementId).OrderByDescending(r => r.Version).ToList();
            var names = Names(reports.Select(r => r.SignedByUserId));
            return reports.Select(r => new ReportSummary
            {
                Id = r.Id, Version = r.Version, Template = r.Template, Status = r.Status, GeneratedUtc = r.GeneratedUtc, SignedUtc = r.SignedUtc, SignedBy = Name(names, r.SignedByUserId)
            }).ToList();
        }

        // ================================================================ drafts

        /// <summary>Starts a new report version (one draft at a time). Signing it later supersedes the previous signed version.</summary>
        public Guid CreateReport(Guid engagementId, ReportTemplate template)
        {
            var e = Access.LoadEngagement(engagementId, "CreateReport");
            if (!(e.IsLead || e.IsPartner) || e.Engagement.Status == EngagementStatus.Cancelled)
                throw Access.Deny(e.Engagement.OrganisationId, "Engagement", engagementId, "CreateReport: requires the engagement lead or a partner");
            new Validation()
                .Defined(template, "Template")
                .Check(!Db.AuditReports.Any(r => r.EngagementId == engagementId && r.Status == ReportStatus.Draft), "A draft report already exists for this engagement.")
                .ThrowIfInvalid();
            return InTransaction(() => NewReport(e.Engagement, template), "Another report version was started at the same time. Reload and try again.");
        }

        private Guid NewReport(Engagement e, ReportTemplate template)
        {
            var engagementId = e.Id;
            var r = new AuditReport
            {
                Id = Guid.NewGuid(),
                OrganisationId = e.OrganisationId,
                EngagementId = engagementId,
                Version = (Db.AuditReports.Where(x => x.EngagementId == engagementId).Select(x => (int?)x.Version).Max() ?? 0) + 1,
                Template = template,
                Status = ReportStatus.Draft,
                CreatedUtc = DateTime.UtcNow,
                CreatedByUserId = Access.CurrentUserId
            };
            Db.AuditReports.Add(r);
            Db.SaveChanges();
            Audit(AuditActions.ReportDraftChanged, r.OrganisationId, "AuditReport", r.Id, "Created; Version=" + r.Version + "; Template=" + r.Template);
            return r.Id;
        }

        internal static ReportTemplate DefaultTemplate(AuditType type) =>
            type == AuditType.ConcurrentAudit ? ReportTemplate.ConcurrentAudit : ReportTemplate.InternalAudit;

        /// <summary>The human-written executive summary and limitations. Changing them discards the generated content.</summary>
        public void UpdateReportDraft(Guid reportId, string executiveSummary, string limitations, byte[] rowVersion)
        {
            var (r, _) = EditableReport(reportId, "UpdateReport");
            var summary = Validation.Clean(executiveSummary);
            var lim = Validation.Clean(limitations);
            new Validation()
                .Optional(summary, "Executive summary", AuditReport.TextMaxLength)
                .Optional(lim, "Limitations", AuditReport.TextMaxLength)
                .ThrowIfInvalid();
            SetRowVersion(Db, r, rowVersion);
            if (summary != r.ExecutiveSummary) r.SummaryAdoptedFromAi = summary != null && summary == r.AiDraftSummary;
            r.ExecutiveSummary = summary;
            r.Limitations = lim;
            ClearContent(r);
            InTransaction(() =>
            {
                Db.SaveChanges();
                Audit(AuditActions.ReportDraftChanged, r.OrganisationId, "AuditReport", r.Id, "Edited; SummaryAdoptedFromAi=" + r.SummaryAdoptedFromAi);
            }, ReportConflict);
        }

        /// <summary>Copies the approved AI draft summary into the executive summary, where a human may still edit it.</summary>
        public void AdoptAiSummary(Guid reportId, byte[] rowVersion)
        {
            var (r, _) = EditableReport(reportId, "AdoptReportSummary");
            if (r.AiDraftSummary == null) throw new ValidationFailedException("There is no AI draft summary to adopt.");
            SetRowVersion(Db, r, rowVersion);
            r.ExecutiveSummary = r.AiDraftSummary;
            r.SummaryAdoptedFromAi = true;
            ClearContent(r);
            InTransaction(() =>
            {
                Db.SaveChanges();
                Audit(AuditActions.ReportDraftChanged, r.OrganisationId, "AuditReport", r.Id, "AiSummaryAdopted; Approval=" + r.AiDraftApprovalId);
            }, ReportConflict);
        }

        private static void ClearContent(AuditReport r)
        {
            r.ContentHtml = null;
            r.ContentSha256 = null;
            r.GeneratedUtc = null;
            r.GeneratedByUserId = null;
            r.UnresolvedCount = 0;
        }

        /// <summary>Assembles the report snapshot from the records (deterministic for the same records and day) and stores it with its SHA-256.</summary>
        public void GenerateReport(Guid reportId, byte[] rowVersion)
        {
            var (r, e) = EditableReport(reportId, "GenerateReport");
            var built = Build(r, e.Engagement);
            SetRowVersion(Db, r, rowVersion);
            r.ContentHtml = built.Html;
            r.ContentSha256 = Sha256(built.Html);
            r.UnresolvedCount = built.Unresolved.Count;
            r.GeneratedUtc = DateTime.UtcNow;
            r.GeneratedByUserId = Access.CurrentUserId;
            InTransaction(() =>
            {
                Db.SaveChanges();
                Audit(AuditActions.ReportGenerated, r.OrganisationId, "AuditReport", r.Id,
                    "Version=" + r.Version + "; Sha256=" + r.ContentSha256 + "; Findings=" + built.FindingCount + "; Unresolved=" + r.UnresolvedCount + "; Templates=" + ReportTemplates.Version);
            }, ReportConflict);
        }

        /// <summary>
        /// Sign-off by an Engagement partner who neither created nor generated the report. The content is rebuilt and must
        /// reproduce the stored hash; summary, limitations and a sign-off note are required; unresolved items must be acknowledged.
        /// The previous signed version is superseded. Signed reports are immutable.
        /// </summary>
        public void SignReport(Guid reportId, string signOffNote, bool unresolvedAcknowledged, byte[] rowVersion)
        {
            var x = LoadReport(reportId, "SignReport", tracking: true);
            var r = x.Report;
            var e = x.Engagement;
            if (!e.IsPartner || e.Engagement.Status == EngagementStatus.Cancelled)
                throw Access.Deny(r.OrganisationId, "AuditReport", reportId, "SignReport: requires the Engagement partner role");
            RequireDifferentPerson(r.OrganisationId, "AuditReport", reportId, "SignReport", r.CreatedByUserId, r.GeneratedByUserId);
            var note = Validation.Clean(signOffNote);
            var problems = SignProblems(r);
            new Validation()
                .Check(r.Status == ReportStatus.Draft, "This report is already signed.")
                .Check(problems.Count == 0, string.Join(" ", problems))
                .Required(note, "Sign-off note", AuditReport.NoteMaxLength)
                .Check(r.UnresolvedCount == 0 || unresolvedAcknowledged, "Acknowledge the unresolved items listed in section 8 before signing.")
                .ThrowIfInvalid();
            var rebuilt = Build(r, e.Engagement);
            if (Sha256(rebuilt.Html) != r.ContentSha256 || Sha256(r.ContentHtml) != r.ContentSha256)
                throw new ValidationFailedException("The records have changed since the report was generated. Generate it again, review it, then sign.");
            SetRowVersion(Db, r, rowVersion);
            r.Status = ReportStatus.Signed;
            r.SignedUtc = DateTime.UtcNow;
            r.SignedByUserId = Access.CurrentUserId;
            r.SignOffNote = note;
            var engagementId = r.EngagementId;
            var previous = Db.AuditReports.Where(p => p.EngagementId == engagementId && p.Status == ReportStatus.Signed && p.Id != r.Id).ToList();
            foreach (var p in previous) { p.Status = ReportStatus.Superseded; p.SupersededUtc = r.SignedUtc; }
            InTransaction(() =>
            {
                Db.SaveChanges();
                Audit(AuditActions.ReportSigned, r.OrganisationId, "AuditReport", r.Id,
                    "Version=" + r.Version + "; Sha256=" + r.ContentSha256 + "; Unresolved=" + r.UnresolvedCount + (previous.Count > 0 ? "; Superseded=" + string.Join(",", previous.Select(p => p.Version)) : ""));
            }, ReportConflict);
        }

        private static List<string> SignProblems(AuditReport r)
        {
            var p = new List<string>();
            if (r.Status != ReportStatus.Draft) return p;
            if (string.IsNullOrWhiteSpace(r.ExecutiveSummary)) p.Add("Write (or adopt) the executive summary.");
            if (string.IsNullOrWhiteSpace(r.Limitations)) p.Add("Record the limitations.");
            if (r.ContentHtml == null) p.Add("Generate the report.");
            return p;
        }

        public ReportDetail GetReport(Guid reportId)
        {
            var (r, e) = LoadReport(reportId, "ViewReport");
            var names = Names(new[] { r.GeneratedByUserId, r.SignedByUserId });
            var verified = r.ContentHtml != null && Sha256(r.ContentHtml) == r.ContentSha256;
            var manager = (e.IsLead || e.IsPartner) && e.Engagement.Status != EngagementStatus.Cancelled;
            var userId = Access.CurrentUserId;
            string banner;
            if (r.Status == ReportStatus.Draft) banner = "DRAFT – not signed. Not a final report.";
            else if (r.Status == ReportStatus.Superseded) banner = "Superseded by a later signed version. Signed by " + Name(names, r.SignedByUserId) + " on " + r.SignedUtc.Value.ToString("yyyy-MM-dd HH:mm") + " UTC.";
            else banner = "Signed by " + Name(names, r.SignedByUserId) + " on " + r.SignedUtc.Value.ToString("yyyy-MM-dd HH:mm") + " UTC.";
            if (r.ContentHtml != null && !verified) banner += " INTEGRITY FAILURE: the stored content does not match its SHA-256.";
            var problems = SignProblems(r);
            return new ReportDetail
            {
                Id = r.Id,
                EngagementId = r.EngagementId,
                EngagementReference = e.Engagement.Reference,
                Version = r.Version,
                Template = r.Template,
                TemplateName = ReportTemplates.Name(r.Template),
                Status = r.Status,
                Banner = banner,
                IsDraft = r.Status == ReportStatus.Draft,
                ExecutiveSummary = r.ExecutiveSummary,
                SummaryAdoptedFromAi = r.SummaryAdoptedFromAi,
                AiDraftSummary = r.Status == ReportStatus.Draft ? r.AiDraftSummary : null,
                Limitations = r.Limitations,
                ContentHtml = verified ? r.ContentHtml : null,
                ContentSha256 = r.ContentSha256,
                HashVerified = verified,
                UnresolvedCount = r.UnresolvedCount,
                GeneratedBy = Name(names, r.GeneratedByUserId),
                GeneratedUtc = r.GeneratedUtc,
                SignedBy = Name(names, r.SignedByUserId),
                SignedUtc = r.SignedUtc,
                SignOffNote = r.SignOffNote,
                CanEdit = manager && r.Status == ReportStatus.Draft,
                CanSign = e.IsPartner && e.Engagement.Status != EngagementStatus.Cancelled && r.Status == ReportStatus.Draft &&
                          userId != r.CreatedByUserId && userId != r.GeneratedByUserId && problems.Count == 0,
                SignProblems = problems,
                RowVersion = r.RowVersion
            };
        }

        internal static string Sha256(string text)
        {
            if (text == null) return null;
            using (var sha = SHA256.Create())
            {
                var hash = sha.ComputeHash(Encoding.UTF8.GetBytes(text));
                var sb = new StringBuilder(64);
                foreach (var b in hash) sb.Append(b.ToString("x2", CultureInfo.InvariantCulture));
                return sb.ToString();
            }
        }

        // ================================================================ content (deterministic)

        private sealed class BuiltReport
        {
            public string Html;
            public List<string> Unresolved;
            public int FindingCount;
        }

        private static string H(string s) => WebUtility.HtmlEncode(s ?? "");
        private static string D(DateTime? d) => d.HasValue ? d.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : "–";

        /// <summary>
        /// Builds the report from the records. No clock time, user agent or random value enters the content; only "today"
        /// (for overdue markers), so the same records give the same hash on the same day. Every value is HTML-encoded.
        /// </summary>
        private BuiltReport Build(AuditReport report, Engagement e)
        {
            var today = Today;
            var engagementId = e.Id;
            var entity = Db.RegulatedEntities.AsNoTracking().Single(x => x.Id == e.RegulatedEntityId);
            var scope = ScopeUnits(engagementId);
            var all = Db.Findings.AsNoTracking().Where(f => f.EngagementId == engagementId).ToList();
            var included = all.Where(f => FindingRules.IsFinal(f.Status)).OrderByDescending(f => f.Rating).ThenBy(f => f.Number).ToList();
            if (included.Any(f => f.Origin == FindingOrigin.AiSuggestion && f.AiConfirmedUtc == null))
                throw new ValidationFailedException("An unconfirmed AI suggestion cannot appear in a report.");
            var ids = all.Select(f => f.Id).ToList();
            var links = Db.FindingLinks.AsNoTracking().Where(l => ids.Contains(l.FindingId)).ToList();
            var linkTexts = LinkTexts(links);
            var clauses = Db.FindingClauses.AsNoTracking().Where(c => ids.Contains(c.FindingId)).ToList();
            var citations = _library.ValidCitations(clauses.Select(c => c.ClauseId));
            var responses = Db.FindingResponses.AsNoTracking().Where(r => ids.Contains(r.FindingId)).ToList().ToLookup(r => r.FindingId);
            var actions = Db.RemediationActions.AsNoTracking().Where(a => ids.Contains(a.FindingId)).ToList().ToLookup(a => a.FindingId);
            var notes = Db.FindingReviewNotes.AsNoTracking().Where(n => ids.Contains(n.FindingId) && n.Status != ReviewNoteStatus.Cleared).ToList();
            var units = UnitNames(e.OrganisationId, all.Where(f => f.BusinessUnitId.HasValue).Select(f => f.BusinessUnitId.Value));
            var sections = ReportTemplates.Sections(report.Template);
            var sb = new StringBuilder();
            var s = 0;

            sb.Append("<article class=\"audit-report\" data-template=\"").Append(H(ReportTemplates.Version)).Append("\">");
            sb.Append("<h1>").Append(H(ReportTemplates.Name(report.Template))).Append(" – ").Append(H(e.Reference)).Append(" (version ").Append(report.Version).Append(")</h1>");

            // 1. Engagement
            sb.Append("<h2>").Append(H(sections[s++])).Append("</h2><table class=\"table table-sm\">");
            Row(sb, "Regulated entity", entity.LegalName + " (" + entity.Category + ")");
            Row(sb, "Engagement", e.Reference + " – " + e.Title);
            Row(sb, "Audit type", e.AuditType.ToString());
            Row(sb, "Period", D(e.PeriodStart) + " to " + D(e.PeriodEnd));
            Row(sb, "Objectives", e.Objectives);
            Row(sb, "Scope", e.Scope);
            Row(sb, "Branches / units in scope", scope.Count == 0 ? "(none recorded)" : string.Join("; ", scope.Select(u => u.Text)));
            sb.Append("</table>");

            // 2. Executive summary
            sb.Append("<h2>").Append(H(sections[s++])).Append("</h2>");
            Para(sb, report.ExecutiveSummary ?? "(not yet written)");
            if (report.SummaryAdoptedFromAi) sb.Append("<p class=\"provenance\">Drafted by an AI agent, reviewed and adopted by the engagement lead or partner.</p>");

            // 3. Methodology
            sb.Append("<h2>").Append(H(sections[s++])).Append("</h2>");
            var entityId = e.RegulatedEntityId;
            var orgId = e.OrganisationId;
            var methodology = Db.RiskMethodologies.AsNoTracking().Where(m => m.OrganisationId == orgId && m.RegulatedEntityId == entityId && m.Status == MethodologyStatus.Approved)
                .OrderByDescending(m => m.VersionNumber).FirstOrDefault();
            var periodStart = e.PeriodStart;
            var periodEnd = e.PeriodEnd;
            var plan = Db.AuditPlans.AsNoTracking().Where(p => p.OrganisationId == orgId && p.RegulatedEntityId == entityId && p.Status == PlanStatus.Published &&
                                                             p.PeriodStart <= periodEnd && p.PeriodEnd >= periodStart)
                .OrderByDescending(p => p.PeriodStart).FirstOrDefault();
            sb.Append("<table class=\"table table-sm\">");
            Row(sb, "Risk methodology", methodology == null ? "No approved risk methodology is recorded for the entity."
                : methodology.Name + " (version " + methodology.VersionNumber + ", " + methodology.Basis + "), Board / ACB reference " + methodology.BoardApprovalReference);
            Row(sb, "Audit plan", plan == null ? "No published audit plan covers the period." : plan.Title + " (" + D(plan.PeriodStart) + " to " + D(plan.PeriodEnd) + "), Board / ACB reference " + plan.BoardApprovalReference);
            Row(sb, "Finding rules", FindingRules.Version);
            sb.Append("</table>");

            // 4. Populations and samples
            sb.Append("<h2>").Append(H(sections[s++])).Append("</h2>");
            var workpapers = Db.Workpapers.AsNoTracking().Where(w => w.EngagementId == engagementId).OrderBy(w => w.Number).ToList();
            if (workpapers.Count == 0) Para(sb, "No workpapers.");
            else
            {
                sb.Append("<table class=\"table table-sm\"><tr><th>Workpaper</th><th>Population</th><th>Sampling</th><th>Status</th><th>Outcome</th></tr>");
                foreach (var w in workpapers)
                {
                    sb.Append("<tr><td>").Append(H("WP-" + w.Number + " " + w.Title)).Append("</td><td>").Append(H((w.PopulationSize?.ToString(CultureInfo.InvariantCulture) ?? "–") + " " + (w.PopulationDescription ?? "")))
                      .Append("</td><td>").Append(H(w.SamplingMethod + (w.SampleSize.HasValue ? ", n=" + w.SampleSize : "") + (w.SampleSeed.HasValue ? ", seed " + w.SampleSeed : "")))
                      .Append("</td><td>").Append(H(w.Status.ToString())).Append("</td><td>").Append(H(w.Outcome.ToString())).Append("</td></tr>");
                }
                sb.Append("</table>");
            }
            var imports = Db.AnalyticsImports.AsNoTracking().Where(i => i.EngagementId == engagementId && i.Status == ImportStatus.Accepted).OrderBy(i => i.Number).ToList();
            var samples = Db.AnalyticsSamples.AsNoTracking().Where(x => x.EngagementId == engagementId).OrderBy(x => x.Number).ToList();
            if (imports.Count > 0)
            {
                sb.Append("<table class=\"table table-sm\"><tr><th>Accepted import</th><th>File (SHA-256)</th><th>Rows accepted / rejected</th></tr>");
                foreach (var i in imports)
                    sb.Append("<tr><td>").Append(H("IMP-" + i.Number + " " + i.Dataset)).Append("</td><td>").Append(H(i.FileName + " (" + i.FileSha256 + ")"))
                      .Append("</td><td>").Append(i.RowsAccepted).Append(" / ").Append(i.RowsRejected).Append("</td></tr>");
                sb.Append("</table>");
            }
            if (samples.Count > 0)
            {
                sb.Append("<table class=\"table table-sm\"><tr><th>Sample</th><th>Method</th><th>Population</th><th>Selected</th><th>Seed</th></tr>");
                foreach (var x in samples)
                    sb.Append("<tr><td>SMP-").Append(x.Number).Append("</td><td>").Append(H(x.Method.ToString())).Append("</td><td>").Append(x.PopulationSize)
                      .Append("</td><td>").Append(x.SelectedCount).Append("</td><td>").Append(x.Seed).Append("</td></tr>");
                sb.Append("</table>");
            }

            // 5. Findings
            sb.Append("<h2>").Append(H(sections[s++])).Append("</h2>");
            if (included.Count == 0) Para(sb, "No approved findings.");
            foreach (var f in included)
            {
                sb.Append("<section class=\"finding\"><h3>").Append(H(Ref(f.Number) + " " + f.Title)).Append("</h3>");
                sb.Append("<p class=\"provenance\">").Append(H(FindingRules.LabelText(FindingRules.Label(f))))
                  .Append(H(f.Origin == FindingOrigin.AiSuggestion ? " – originated as an AI suggestion, confirmed by an auditor against the evidence" : "")).Append("</p>");
                sb.Append("<table class=\"table table-sm\">");
                Row(sb, "Rating", f.Rating.ToString());
                Row(sb, "Branch / unit", f.BusinessUnitId.HasValue && units.TryGetValue(f.BusinessUnitId.Value, out var un) ? un : "–");
                Row(sb, "Area", f.Area ?? "–");
                var cites = clauses.Where(c => c.FindingId == f.Id).Select(c => citations.TryGetValue(c.ClauseId, out var t) ? t : "(clause no longer verified)").OrderBy(t => t, StringComparer.Ordinal).ToList();
                Row(sb, "Criteria", string.Join("; ", cites.Concat(f.CriteriaNote != null ? new[] { f.CriteriaNote } : new string[0])));
                Row(sb, "Condition", f.Condition);
                Row(sb, "Cause", f.Cause == null ? "Not established." : f.Cause + " (basis: " + f.CauseBasis + ")");
                Row(sb, "Effect / risk", f.Effect);
                Row(sb, "Recommendation", f.Recommendation);
                if (f.Serious || f.SuspectedIrregularity)
                    Row(sb, "Escalation", (f.SuspectedIrregularity ? "Suspected irregularity – requires investigation. " : "Serious. ") +
                        (f.EscalatedOn.HasValue ? "Escalated to " + f.EscalatedTo + " on " + D(f.EscalatedOn) + (f.EscalationReference != null ? " (" + f.EscalationReference + ")" : "") : "Escalation not recorded."));
                var evidence = links.Where(l => l.FindingId == f.Id).OrderBy(l => l.Kind).Select(l => linkTexts.TryGetValue(l.TargetId, out var t) ? t : "(missing)").ToList();
                Row(sb, "Evidence", string.Join("; ", evidence));
                sb.Append("</table></section>");
            }

            // 5a / 5b (concurrent audit)
            if (report.Template == ReportTemplate.ConcurrentAudit)
            {
                var exceptions = (from x in Db.WorkpaperExceptions.AsNoTracking() join w in Db.Workpapers.AsNoTracking() on x.WorkpaperId equals w.Id
                                  where w.EngagementId == engagementId orderby w.Number, x.CreatedUtc
                                  select new { w.Number, x.Description, x.Severity, x.Disposition, x.DispositionReference, x.SuspectedIrregularity }).ToList();
                sb.Append("<h2>").Append(H(sections[s++])).Append("</h2>");
                var rectified = exceptions.Where(x => x.Disposition == ExceptionDisposition.RectifiedOnSpot).ToList();
                if (rectified.Count == 0) Para(sb, "None recorded.");
                else { sb.Append("<ul>"); foreach (var x in rectified) sb.Append("<li>").Append(H("WP-" + x.Number + ": " + x.Description)).Append("</li>"); sb.Append("</ul>"); }

                sb.Append("<h2>").Append(H(sections[s++])).Append("</h2>");
                var referred = exceptions.Where(x => x.Disposition == ExceptionDisposition.ReferredForInvestigation).Select(x => "WP-" + x.Number + ": " + x.Description + (x.DispositionReference != null ? " (" + x.DispositionReference + ")" : ""))
                    .Concat((from x in Db.AnalyticsExceptions.AsNoTracking() join r in Db.AnalyticsRuns.AsNoTracking() on x.RunId equals r.Id
                             where x.EngagementId == engagementId && x.Disposition == AnalyticsDisposition.Referred orderby r.Number, x.Sequence
                             select new { r.Number, x.Sequence, x.Title, x.DispositionReference }).ToList()
                        .Select(x => "RUN-" + x.Number + " #" + x.Sequence + ": " + x.Title + (x.DispositionReference != null ? " (" + x.DispositionReference + ")" : "")))
                    .Concat(included.Where(f => f.SuspectedIrregularity).Select(f => Ref(f.Number) + ": " + f.Title)).ToList();
                if (referred.Count == 0) Para(sb, "None recorded.");
                else { sb.Append("<ul>"); foreach (var x in referred) sb.Append("<li>").Append(H(x)).Append("</li>"); sb.Append("</ul>"); }
            }

            // 6. Responses and remediation
            sb.Append("<h2>").Append(H(sections[s++])).Append("</h2>");
            var issued = included.Where(f => f.Status != FindingStatus.Approved).ToList();
            if (issued.Count == 0) Para(sb, "No findings have been issued to management.");
            foreach (var f in issued)
            {
                sb.Append("<h3>").Append(H(Ref(f.Number) + " " + f.Title)).Append("</h3>");
                var resp = responses[f.Id].OrderBy(r => r.RecordedUtc).LastOrDefault();
                if (resp == null) Para(sb, "No management response recorded (due " + D(f.ResponseDueDate) + ").");
                else Para(sb, "Management response (" + resp.Stance + ", " + D(resp.RecordedUtc) + ", " +
                              (resp.Source == ResponseSource.Management ? "entered by management" : "recorded by the audit team on management's behalf: " + resp.ReceivedFrom) + "): " + resp.Text);
                var acts = actions[f.Id].OrderBy(a => a.Sequence).ToList();
                if (acts.Count > 0)
                {
                    sb.Append("<table class=\"table table-sm\"><tr><th>#</th><th>Action</th><th>Owner</th><th>Target</th><th>Status</th></tr>");
                    foreach (var a in acts)
                        sb.Append("<tr><td>").Append(a.Sequence).Append("</td><td>").Append(H(a.Description)).Append("</td><td>").Append(H(a.Owner ?? "–"))
                          .Append("</td><td>").Append(H(D(a.TargetDate))).Append("</td><td>").Append(H(a.Status + (FindingRules.IsOverdue(a, today) ? " (overdue)" : ""))).Append("</td></tr>");
                    sb.Append("</table>");
                }
                if (f.Status == FindingStatus.Closed) Para(sb, "Closed on " + D(f.ClosedUtc) + (f.ClosureNote != null ? ": " + f.ClosureNote : "."));
            }

            // 7. Limitations
            sb.Append("<h2>").Append(H(sections[s++])).Append("</h2>");
            Para(sb, report.Limitations ?? "(not yet recorded)");

            // 8. Unresolved items
            var unresolved = new List<string>();
            foreach (var f in all.Where(f => f.Status == FindingStatus.Draft || f.Status == FindingStatus.InReview).OrderBy(f => f.Number))
                unresolved.Add(Ref(f.Number) + " is not approved (" + FindingRules.LabelText(FindingRules.Label(f)) + ") and is not included.");
            foreach (var g in notes.GroupBy(n => n.FindingId))
                unresolved.Add(Ref(all.Single(f => f.Id == g.Key).Number) + " has " + g.Count() + " open review note(s).");
            var wpNotes = (from n in Db.ReviewNotes.AsNoTracking() join w in Db.Workpapers.AsNoTracking() on n.WorkpaperId equals w.Id
                           where w.EngagementId == engagementId && n.Status != ReviewNoteStatus.Cleared select w.Number).ToList();
            foreach (var g in wpNotes.GroupBy(n => n).OrderBy(g => g.Key)) unresolved.Add("WP-" + g.Key + " has " + g.Count() + " open review note(s).");
            foreach (var w in workpapers.Where(w => w.Status != WorkpaperStatus.Reviewed)) unresolved.Add("WP-" + w.Number + " is not signed off (" + w.Status + ").");
            foreach (var f in all.Where(f => f.Status == FindingStatus.Issued && !responses[f.Id].Any()).OrderBy(f => f.Number))
                unresolved.Add(Ref(f.Number) + " has no management response" + (FindingRules.IsResponseOverdue(f, false, today) ? " (overdue)" : "") + ".");
            foreach (var f in included.OrderBy(f => f.Number))
                foreach (var a in actions[f.Id].Where(a => !FindingRules.IsTerminal(a.Status)).OrderBy(a => a.Sequence))
                    unresolved.Add(Ref(f.Number) + " action " + a.Sequence + " is " + a.Status + (FindingRules.IsOverdue(a, today) ? " and overdue" : "") + ".");
            foreach (var f in all.Where(f => f.Status != FindingStatus.Withdrawn && FindingRules.NeedsEscalation(f)).OrderBy(f => f.Number))
                unresolved.Add(Ref(f.Number) + " is serious or a suspected irregularity and has no escalation record.");
            var missing = new[] { EvidenceRequestStatus.Requested, EvidenceRequestStatus.PartiallyReceived, EvidenceRequestStatus.Rejected, EvidenceRequestStatus.Unreadable };
            var requests = Db.EvidenceRequests.AsNoTracking().Where(q => q.EngagementId == engagementId && missing.Contains(q.Status)).OrderBy(q => q.Title).Select(q => new { q.Title, q.Status }).ToList();
            foreach (var q in requests) unresolved.Add("Evidence request \"" + q.Title + "\" is " + q.Status + ".");

            sb.Append("<h2>").Append(H(sections[s++])).Append("</h2>");
            if (unresolved.Count == 0) Para(sb, "None.");
            else { sb.Append("<ul>"); foreach (var u in unresolved) sb.Append("<li>").Append(H(u)).Append("</li>"); sb.Append("</ul>"); }
            sb.Append("</article>");

            return new BuiltReport { Html = sb.ToString(), Unresolved = unresolved, FindingCount = included.Count };
        }

        private static void Row(StringBuilder sb, string label, string value) =>
            sb.Append("<tr><th scope=\"row\">").Append(H(label)).Append("</th><td>").Append(H(string.IsNullOrEmpty(value) ? "–" : value)).Append("</td></tr>");

        private static void Para(StringBuilder sb, string text) => sb.Append("<p>").Append(H(text)).Append("</p>");
    }
}
