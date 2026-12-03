using System;
using System.Linq;
using System.Text.RegularExpressions;
using Regtech.Domain.Evidence;
using Regtech.Domain.Organisations;

namespace Regtech.Code
{
    /// <summary>Human-readable labels for enum values and dates.</summary>
    public static class Display
    {
        private static readonly Regex WordBoundary = new Regex("(?<=[a-z])(?=[A-Z])", RegexOptions.CultureInvariant);

        public static string Name(object value)
        {
            if (value == null) return string.Empty;
            var text = value.ToString();
            switch (text)
            {
                case "Nbfc": return "NBFC";
                case "Icai": return "ICAI";
                case "ReserveBankOfIndia": return "Reserve Bank of India";
                case "HumanAuthored": return "Human-authored";
                case "RuleBasedSuggestion": return "Rule-based suggestion (draft)";
                case "AiSuggestion": return "AI suggestion (draft)";
                case "NoTextLayer": return "No text layer (scanned?)";
                case "RiskBasedInternalAudit": return "Risk-based internal audit (RBIA)";
                case "Pdf": return "PDF";
                case "Docx": return "Word (DOCX)";
                case "Xlsx": return "Excel (XLSX)";
                case "Xls": return "Excel 97-2003 (XLS)";
                case "Csv": return "CSV";
                case "Png": return "PNG image";
                case "Jpeg": return "JPEG image";
                case "ScanFailed": return "Scan failed";
                case "NotScanned": return "Not scanned";
                case "OpenAiCompatible": return "OpenAI-compatible";
                case "CustomHttps": return "Custom LLM (HTTPS)";
                case "ApiKey": return "API key (Gemini)";
                case "ApiKeyHeader": return "API key in a named header";
                case "Bearer": return "Bearer token";
                case "SyntheticTest": return "Synthetic test data";
                case "HealthCheck": return "Health check";
                case "AwaitingApproval": return "Awaiting human decision";
                case "ProposalCreated": return "Proposal for approval";
                case "InvalidReply": return "Invalid reply";
                case "ModelFailure": return "Model call failed";
                case "ToolCall": return "Tool call";
                case "EvidenceRequest": return "Evidence request";
                case "AuditProgramme": return "Audit programme";
                case "ObligationMapping": return "Applicability and obligation mapping";
                case "LoanFileReview": return "Banking loan file review";
                case "FindingsReporting": return "Findings and reporting";
                case "RemediationFollowUp": return "Remediation follow-up";
                case "NotConfigured": return "Not configured";
                case "TimedOut": return "Timed out";
                case "RbiIafDirections2026": return "RBI (Commercial Banks - Internal Audit Function) Directions, 2026";
                case "BankPolicy": return "Bank's Board-approved policy";
                case "VeryHigh": return "Very high";
                case "ExtremelyHigh": return "Extremely high";
                case "ItDependentManual": return "IT-dependent manual";
                case "BlockedMissingData": return "Blocked – missing data";
                case "NotRun": return "Not run";
                case "NotProvided": return "Not provided";
                case "InvestigationLead": return "Investigation lead";
                case "PotentialControlException": return "Potential control exception";
                case "ReconciliationException": return "Reconciliation exception";
                case "DataInconsistency": return "Data inconsistency";
                case "Confirmed": return "Confirmed exception";
                case "Explained": return "Explained";
                case "FalsePositive": return "False positive";
                case "Referred": return "Referred for investigation";
                case "RiskBased": return "Risk-based (key items + random)";
                case "YearMonthDay": return "yyyy-MM-dd";
                case "DayMonthYearDash": return "dd-MM-yyyy";
                case "DayMonthYearSlash": return "dd/MM/yyyy";
                case "MonthDayYearSlash": return "MM/dd/yyyy";
                case "DayMonthNameYear": return "dd-MMM-yyyy";
                case "InReview": return "In review";
                case "InProgress": return "In progress";
                case "PartiallyAgreed": return "Partially agreed";
                case "NotAgreed": return "Not agreed";
                case "RecordedByTeam": return "Recorded by the audit team";
                case "RiskAccepted": return "Risk accepted";
                case "EvidenceFile": return "Evidence file";
                case "WorkpaperException": return "Workpaper exception";
                case "AnalyticsException": return "Analytics exception";
                case "AuditorDraft": return "Auditor draft";
                case "AuditorConfirmed": return "Auditor confirmed";
                default: return WordBoundary.Replace(text, " ");
            }
        }

        /// <summary>
        /// A status as a coloured pill: HTML with the label encoded. Colour reflects the kind of state only (done, waiting, problem),
        /// never a judgement the platform does not make.
        /// </summary>
        public static string Badge(object value)
        {
            if (value == null) return string.Empty;
            var key = value.ToString();
            string tone;
            switch (key)
            {
                case "Approved": case "Published": case "Signed": case "Completed": case "Closed": case "Accepted": case "Verified": case "Clean":
                case "Final": case "Issued": case "Active": case "Matched": case "Extracted": case "Received": case "Implemented": case "Healthy": case "Pass":
                    tone = "s-success"; break;
                case "Submitted": case "InReview": case "UnderReview": case "Sent": case "AwaitingApproval": case "Running": case "Ready": case "Pending":
                case "Requested": case "Validated": case "InProgress": case "Fieldwork": case "Planning": case "Reporting": case "Open": case "Generated":
                    tone = "s-info"; break;
                case "Overdue": case "Rejected": case "Failed": case "Quarantined": case "Infected": case "ScanFailed": case "Unreadable": case "Exception":
                case "Unhealthy": case "Mismatch": case "High": case "Critical":
                    tone = "s-danger"; break;
                case "ReturnedForChanges": case "Returned": case "PartiallyReceived": case "Medium": case "Degraded": case "BlockedMissingData": case "NotRun":
                case "Escalated": case "Superseded": case "RiskAccepted":
                    tone = "s-warning"; break;
                default:
                    tone = "s-neutral"; break;
            }
            return "<span class=\"status-badge " + tone + "\">" + System.Web.HttpUtility.HtmlEncode(Name(value)) + "</span>";
        }

        public static string Roles(object value)
        {
            if (!(value is OrganisationRole)) return string.Empty;
            var roles = (OrganisationRole)value;
            return string.Join(", ", ((OrganisationRole[])Enum.GetValues(typeof(OrganisationRole)))
                .Where(r => r != OrganisationRole.None && (roles & r) != 0).Select(r => Name(r)));
        }

        /// <summary>Display names of the set flags of a [Flags] enum value, comma-separated ("None" when empty).</summary>
        public static string Flags(object value)
        {
            if (value == null) return string.Empty;
            var parts = value.ToString().Split(new[] { ", " }, StringSplitOptions.RemoveEmptyEntries).Where(p => p != "None").Select(Name).ToArray();
            return parts.Length == 0 ? "None" : string.Join(", ", parts);
        }

        /// <summary>Bootstrap badge class for an AI connection state or execution status.</summary>
        public static string AiCss(object value)
        {
            switch (value == null ? "" : value.ToString())
            {
                case "Healthy":
                case "Succeeded": return "badge text-bg-success";
                case "Unhealthy":
                case "Failed":
                case "TimedOut": return "badge text-bg-danger";
                case "Refused":
                case "NotConfigured": return "badge text-bg-warning";
                default: return "badge text-bg-secondary";
            }
        }

        /// <summary>Background classes for overall RBIA ratings (matrix cells and badges).</summary>
        public static string RatingCss(object value)
        {
            switch (value?.ToString())
            {
                case "Low": return "table-success";
                case "Medium": return "table-info";
                case "High": return "table-warning";
                case "VeryHigh": return "table-danger";
                case "ExtremelyHigh": return "table-danger fw-bold";
                default: return "";
            }
        }

        /// <summary>Badge classes for agent run, step and approval states.</summary>
        public static string AgentCss(object value)
        {
            switch (value == null ? "" : value.ToString())
            {
                case "Completed":
                case "Executed":
                case "Approved": return "badge text-bg-success";
                case "Failed":
                case "Denied":
                case "Error":
                case "Rejected": return "badge text-bg-danger";
                case "AwaitingApproval":
                case "Pending":
                case "Paused":
                case "ProposalCreated":
                case "Refused":
                case "Unavailable": return "badge text-bg-warning";
                case "Running":
                case "Ready": return "badge text-bg-primary";
                default: return "badge text-bg-secondary";
            }
        }

        /// <summary>Comma-separated display names, or the given text when empty.</summary>
        public static string List(System.Collections.IEnumerable values, string whenEmpty = "None")
        {
            var names = values == null ? new string[0] : values.Cast<object>().Select(Name).ToArray();
            return names.Length == 0 ? whenEmpty : string.Join(", ", names);
        }

        public static string Date(object value)
        {
            return value is DateTime ? ((DateTime)value).ToString("dd MMM yyyy") : string.Empty;
        }

        public static string DateTimeUtc(object value)
        {
            return value is DateTime ? ((DateTime)value).ToString("dd MMM yyyy HH:mm") + " UTC" : string.Empty;
        }

        public static string Bytes(long bytes)
        {
            if (bytes < 1024) return bytes + " B";
            if (bytes < 1024 * 1024) return (bytes / 1024.0).ToString("0.#") + " KB";
            return (bytes / 1024.0 / 1024.0).ToString("0.#") + " MB";
        }

        public static string Period(DateTime? from, DateTime? to)
        {
            if (!from.HasValue && !to.HasValue) return string.Empty;
            return (from.HasValue ? Date(from.Value) : "…") + " – " + (to.HasValue ? Date(to.Value) : "…");
        }

        /// <summary>Bootstrap badge classes for an evidence status: problems in red/amber, done in green.</summary>
        public static string EvidenceCss(EvidenceDisplayStatus status)
        {
            switch (status)
            {
                case EvidenceDisplayStatus.Overdue:
                case EvidenceDisplayStatus.Unreadable:
                case EvidenceDisplayStatus.Rejected: return "bg-danger";
                case EvidenceDisplayStatus.PartiallyReceived:
                case EvidenceDisplayStatus.Requested: return "bg-warning text-dark";
                case EvidenceDisplayStatus.NeedsReview:
                case EvidenceDisplayStatus.Received:
                case EvidenceDisplayStatus.Processing: return "bg-info text-dark";
                case EvidenceDisplayStatus.Accepted: return "bg-success";
                default: return "bg-secondary";
            }
        }

        public static string FileCss(FileProcessingStatus status)
        {
            switch (status)
            {
                case FileProcessingStatus.Readable: return "bg-success";
                case FileProcessingStatus.Unreadable:
                case FileProcessingStatus.Quarantined: return "bg-danger";
                default: return "bg-info text-dark";
            }
        }
    }
}
