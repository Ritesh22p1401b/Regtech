using System;
using System.Data.SqlClient;
using System.Linq;
using Regtech.Application.Common;
using Regtech.Application.Findings;
using Regtech.Domain.Engagements;
using Regtech.Domain.Findings;
using Regtech.Domain.Workpapers;
using Regtech.Tests.Persistence;
using Regtech.Tests.Scenarios;
using Regtech.Tests.Workpapers;
using Xunit;

namespace Regtech.Tests.Findings
{
    /// <summary>
    /// Phase 10 exit gate (workflow): the evidence rule, four-eyes approval, review notes, escalation before issue, management
    /// responses with their source, remediation verification and risk acceptance, closure, overdue derivation, the client view and
    /// the remediation tracker. Synthetic data only.
    /// </summary>
    [Collection(DatabaseCollection.Name)]
    public class FindingWorkflowTests
    {
        private static void Denied(Action action)
        {
            var ex = Assert.Throws<AccessDeniedException>(action);
            Assert.Equal(AccessDeniedException.GenericMessage, ex.Message);
        }

        private static ValidationFailedException Invalid(Action action) => Assert.Throws<ValidationFailedException>(action);

        private static void SetEngagementStatus(Guid engagement, EngagementStatus status) =>
            WorkWorld.Sql("UPDATE audit.Engagements SET Status = @s WHERE Id = @id", new SqlParameter("@s", (int)status), new SqlParameter("@id", engagement));

        private static ResponseInput Agreed(string from = null) =>
            new ResponseInput { Stance = ResponseStance.Agreed, Text = "Synthetic: management agrees and will reconcile daily.", ReceivedFrom = from };

        // ------------------------------------------------------------------ drafting

        [Fact]
        public void A_finding_needs_evidence_criteria_and_a_basis_for_any_cause_before_submission()
        {
            var w = FindingWorld.Create();
            using (var app = FindingWorld.As(w.T.Auditor))
            {
                var bad = FindingWorld.Input(); bad.Cause = "Staff shortage at the branch (synthetic)";
                Assert.Contains(Invalid(() => app.Findings.CreateFinding(w.Engagement, bad)).Errors, e => e.Contains("basis"));

                var id = app.Findings.CreateFinding(w.Engagement, FindingWorld.Input());
                var d = app.Findings.GetFinding(id);
                Assert.Equal(FindingStatus.Draft, d.Status);
                Assert.Equal(ProvenanceLabel.AuditorDraft, d.Label);
                Assert.Equal(1, d.Number);
                Assert.Contains(d.SubmissionProblems, p => p.StartsWith("Evidence"));
                Assert.Contains(d.SubmissionProblems, p => p.StartsWith("Criteria"));
                Assert.Contains("Evidence", Invalid(() => app.Findings.SubmitFinding(id, d.RowVersion)).Message);

                Invalid(() => app.Findings.AddClause(id, Guid.NewGuid()));                       // not a verified, published clause
                app.Findings.AddLink(id, FindingLinkKind.EvidenceFile, w.File);
                app.Findings.AddLink(id, FindingLinkKind.EvidenceFile, w.File);                  // idempotent
                app.Findings.AddClause(id, w.Clause);
                d = app.Findings.GetFinding(id);
                Assert.Single(d.Links);
                Assert.True(d.Clauses.Single().Valid);
                Assert.Empty(d.SubmissionProblems);

                var withCause = FindingWorld.Input(); withCause.Cause = "No second-person check (synthetic)"; withCause.CauseBasis = "Walkthrough with the branch manager, WP-1 (synthetic)";
                app.Findings.UpdateFinding(id, withCause, d.RowVersion);
                app.Findings.SubmitFinding(id, app.Findings.GetFinding(id).RowVersion);
                d = app.Findings.GetFinding(id);
                Assert.Equal(FindingStatus.InReview, d.Status);
                Assert.Equal(ProvenanceLabel.AuditorConfirmed, d.Label);
                Invalid(() => app.Findings.UpdateFinding(id, FindingWorld.Input(), d.RowVersion));     // only drafts are edited
                Invalid(() => app.Findings.AddLink(id, FindingLinkKind.EvidenceFile, w.File));
            }
            // A cause without its basis is refused by the database too.
            Assert.Throws<SqlException>(() => WorkWorld.Sql("UPDATE fnd.Findings SET Cause = N'x', CauseBasis = NULL WHERE EngagementId = @e", new SqlParameter("@e", w.Engagement)));
        }

        [Fact]
        public void Links_must_belong_to_the_engagement()
        {
            var w = FindingWorld.Create();
            var other = TestWorld.CreateEngagement(w.T);
            var otherFile = w.Upload("synthetic-other.csv", "a,b\n1,2\n", other);
            var id = w.Draft();
            using (var app = FindingWorld.As(w.T.Manager))
            {
                Denied(() => app.Findings.AddLink(id, FindingLinkKind.EvidenceFile, otherFile));
                Denied(() => app.Findings.AddLink(id, FindingLinkKind.Workpaper, Guid.NewGuid()));
                Denied(() => app.Findings.AddLink(id, FindingLinkKind.Control, Guid.NewGuid()));
                var input = FindingWorld.Input(); input.BusinessUnitId = w.T.BranchB;                      // not in scope
                Invalid(() => app.Findings.UpdateFinding(id, input, app.Findings.GetFinding(id).RowVersion));
                input.BusinessUnitId = w.T.BranchA;
                input.RepeatOfFindingId = id;                                                             // not an earlier engagement
                Invalid(() => app.Findings.UpdateFinding(id, input, app.Findings.GetFinding(id).RowVersion));
            }
        }

        [Fact]
        public void Repeat_findings_refer_to_an_earlier_engagement_of_the_same_entity()
        {
            var w = FindingWorld.Create();
            var earlier = new FindingWorld { T = w.T, Engagement = TestWorld.CreateEngagement(w.T), File = w.File, Clause = w.Clause };
            earlier.File = earlier.Upload("synthetic-earlier.csv", "a\n1\n", earlier.Engagement);
            using (var app = FindingWorld.As(w.T.Manager)) app.Engagements.AddTeamMember(earlier.Engagement, w.T.Auditor, EngagementRole.Auditor);
            var prior = earlier.Draft();
            var input = FindingWorld.Input(); input.RepeatOfFindingId = prior;
            using (var app = FindingWorld.As(w.T.Auditor))
            {
                var id = app.Findings.CreateFinding(w.Engagement, input);
                Assert.Contains("OBS-1", app.Findings.GetFinding(id).RepeatOf);
            }
        }

        // ------------------------------------------------------------------ review and approval

        [Fact]
        public void Approval_is_four_eyes_and_only_by_the_lead_or_a_partner()
        {
            var w = FindingWorld.Create();
            var byAuditor = w.Submitted();
            using (var app = FindingWorld.As(w.T.Auditor)) Denied(() => app.Findings.ApproveFinding(byAuditor, app.Findings.GetFinding(byAuditor).RowVersion));
            using (var app = FindingWorld.As(w.T.ReviewerManager)) Denied(() => app.Findings.ApproveFinding(byAuditor, app.Findings.GetFinding(byAuditor).RowVersion));
            using (var app = FindingWorld.As(w.ReadOnly)) Denied(() => app.Findings.ApproveFinding(byAuditor, app.Findings.GetFinding(byAuditor).RowVersion));

            var byManager = w.Submitted(w.T.Manager);
            using (var app = FindingWorld.As(w.T.Manager))
            {
                Assert.False(app.Findings.GetFinding(byManager).CanDecide);
                Denied(() => app.Findings.ApproveFinding(byManager, app.Findings.GetFinding(byManager).RowVersion));    // the preparer
                Denied(() => app.Findings.ReturnFinding(byManager, "Synthetic", app.Findings.GetFinding(byManager).RowVersion));
                app.Findings.ApproveFinding(byAuditor, app.Findings.GetFinding(byAuditor).RowVersion);
            }
            using (var app = FindingWorld.As(w.T.Partner))
            {
                app.Findings.ApproveFinding(byManager, app.Findings.GetFinding(byManager).RowVersion);
                var d = app.Findings.GetFinding(byManager);
                Assert.Equal(FindingStatus.Approved, d.Status);
                Assert.Equal(ProvenanceLabel.Final, d.Label);
                Assert.False(d.CanEdit);
            }
            // The database refuses an approval by the preparer.
            Assert.Throws<SqlException>(() => WorkWorld.Sql("UPDATE fnd.Findings SET ApprovedByUserId = PreparedByUserId WHERE Id = @id", new SqlParameter("@id", byManager)));
        }

        [Fact]
        public void Review_notes_block_approval_until_cleared_by_someone_other_than_the_preparer()
        {
            var w = FindingWorld.Create();
            var id = w.Submitted();
            Guid note;
            using (var app = FindingWorld.As(w.T.Auditor)) Denied(() => app.Findings.RaiseReviewNote(id, "Self review"));
            using (var app = FindingWorld.As(w.ReadOnly)) Denied(() => app.Findings.RaiseReviewNote(id, "Read-only"));
            using (var app = FindingWorld.As(w.T.ReviewerManager))
            {
                Assert.True(app.Findings.GetFinding(id).CanRaiseNote);
                note = app.Findings.RaiseReviewNote(id, "Synthetic: attach the sampled days list.");
            }
            using (var app = FindingWorld.As(w.T.Manager))
            {
                Assert.Contains("review note", Invalid(() => app.Findings.ApproveFinding(id, app.Findings.GetFinding(id).RowVersion)).Message);
                Invalid(() => app.Findings.ReturnFinding(id, " ", app.Findings.GetFinding(id).RowVersion));
                app.Findings.ReturnFinding(id, "Synthetic: answer the review note.", app.Findings.GetFinding(id).RowVersion);
            }
            using (var app = FindingWorld.As(w.T.Auditor))
            {
                var d = app.Findings.GetFinding(id);
                Assert.Equal(FindingStatus.Draft, d.Status);
                Assert.Equal("Synthetic: answer the review note.", d.ReturnNote);
                Assert.Contains(d.SubmissionProblems, p => p.StartsWith("Open review notes"));
                app.Findings.RespondReviewNote(id, note, "Synthetic: list attached as WP-1.");
                Denied(() => app.Findings.ClearReviewNote(id, note));                                     // not a reviewer
                app.Findings.SubmitFinding(id, app.Findings.GetFinding(id).RowVersion);                   // responded notes do not block submission
            }
            using (var app = FindingWorld.As(w.T.Manager))
            {
                Invalid(() => app.Findings.ApproveFinding(id, app.Findings.GetFinding(id).RowVersion)); // ... but block approval
                app.Findings.ClearReviewNote(id, note);                                                    // the lead may clear another's note
                app.Findings.ApproveFinding(id, app.Findings.GetFinding(id).RowVersion);
                var d = app.Findings.GetFinding(id);
                Assert.Equal(ReviewNoteStatus.Cleared, d.Notes.Single().Status);
                Assert.Equal(FindingStatus.Approved, d.Status);
            }
        }

        [Fact]
        public void Withdrawal_needs_a_reason_and_keeps_the_record()
        {
            var w = FindingWorld.Create();
            var id = w.Submitted();
            using (var app = FindingWorld.As(w.T.Auditor))
            {
                Invalid(() => app.Findings.WithdrawFinding(id, " ", app.Findings.GetFinding(id).RowVersion));
                app.Findings.WithdrawFinding(id, "Synthetic: duplicate of another observation.", app.Findings.GetFinding(id).RowVersion);
                var d = app.Findings.GetFinding(id);
                Assert.Equal(FindingStatus.Withdrawn, d.Status);
                Assert.NotEqual(ProvenanceLabel.Final, d.Label);
                Invalid(() => app.Findings.SubmitFinding(id, d.RowVersion));
            }
            var approved = w.Approved();
            using (var app = FindingWorld.As(w.T.Manager)) Invalid(() => app.Findings.WithdrawFinding(approved, "Too late", app.Findings.GetFinding(approved).RowVersion));
        }

        // ------------------------------------------------------------------ access

        [Fact]
        public void Read_only_members_view_outsiders_are_denied_and_clients_see_only_issued_findings_assigned_to_them()
        {
            var w = FindingWorld.Create();
            var id = w.Approved();
            using (var app = FindingWorld.As(w.ReadOnly))
            {
                var d = app.Findings.GetFinding(id);
                Assert.False(d.CanEdit || d.CanDecide || d.CanIssue || d.CanRespond);
                Denied(() => app.Findings.CreateFinding(w.Engagement, FindingWorld.Input()));
                Assert.False(app.Findings.GetOverview(w.Engagement).CanCreate);
            }
            using (var app = FindingWorld.As(w.T.OutsideAuditor))
            {
                Denied(() => app.Findings.GetFinding(id));
                Denied(() => app.Findings.GetOverview(w.Engagement));
            }
            using (var app = FindingWorld.As(w.T.Client))
            {
                Denied(() => app.Findings.GetFinding(id));                                                 // approved, not issued
                Denied(() => app.Findings.GetOverview(w.Engagement));
                Assert.DoesNotContain(app.Findings.ListMine(), m => m.Id == id);
            }
            using (var app = FindingWorld.As(w.T.Manager))
            {
                var d = app.Findings.GetFinding(id);
                app.Findings.IssueFinding(id, new IssueInput { ResponderUserId = w.T.Client, ResponseDueDate = DateTime.UtcNow.Date.AddDays(7) }, d.RowVersion);
            }
            using (var app = FindingWorld.As(w.T.Client))
            {
                var d = app.Findings.GetFinding(id);
                Assert.True(d.IsClientView);
                Assert.Empty(d.Links);
                Assert.Empty(d.Notes);
                Assert.Null(d.AiDraft);
                Assert.Null(d.ReturnNote);
                Assert.True(d.CanRespond);
                Assert.Contains(app.Findings.ListMine(), m => m.Id == id && !m.HasResponse);
                Denied(() => app.Findings.UpdateFinding(id, FindingWorld.Input(), d.RowVersion));
                Denied(() => app.Findings.CloseFinding(id, null, d.RowVersion));
                Denied(() => app.Findings.CreateReport(w.Engagement, ReportTemplate.InternalAudit));
                Assert.Empty(app.Findings.ListTrackerOrganisations());
                Denied(() => app.Findings.GetTracker(w.T.OrganisationId));
            }
        }

        // ------------------------------------------------------------------ escalation and issue

        [Fact]
        public void Serious_and_suspected_irregularity_findings_need_an_escalation_record_before_issue()
        {
            var w = FindingWorld.Create();
            var id = w.Approved(FindingWorld.Input(irregularity: true));
            var issue = new IssueInput { ResponderUserId = w.T.Client, ResponseDueDate = DateTime.UtcNow.Date.AddDays(10) };
            using (var app = FindingWorld.As(w.T.Manager))
            {
                var d = app.Findings.GetFinding(id);
                Assert.True(d.NeedsEscalation);
                Assert.Contains("escalation", Invalid(() => app.Findings.IssueFinding(id, issue, d.RowVersion)).Message);
                Invalid(() => app.Findings.RecordEscalation(id, new EscalationInput { EscalatedTo = "Synthetic ACB", EscalatedOn = DateTime.UtcNow.Date.AddDays(1) }, d.RowVersion));
                Invalid(() => app.Findings.RecordEscalation(id, new EscalationInput { EscalatedOn = DateTime.UtcNow.Date }, d.RowVersion));
            }
            using (var app = FindingWorld.As(w.T.Auditor))
                Denied(() => app.Findings.RecordEscalation(id, new EscalationInput { EscalatedTo = "Synthetic ACB", EscalatedOn = DateTime.UtcNow.Date }, app.Findings.GetFinding(id).RowVersion));
            using (var app = FindingWorld.As(w.T.Manager))
            {
                app.Findings.RecordEscalation(id, new EscalationInput { EscalatedTo = "Synthetic Audit Committee secretary", EscalatedOn = DateTime.UtcNow.Date, Reference = "SYN-ESC-9" }, app.Findings.GetFinding(id).RowVersion);
                var d = app.Findings.GetFinding(id);
                Assert.False(d.NeedsEscalation);
                Invalid(() => app.Findings.IssueFinding(id, new IssueInput { ResponderUserId = w.T.Auditor, ResponseDueDate = issue.ResponseDueDate }, d.RowVersion));   // not a client contributor
                Invalid(() => app.Findings.IssueFinding(id, new IssueInput { ResponderUserId = w.T.Client, ResponseDueDate = DateTime.UtcNow.Date.AddDays(-1) }, d.RowVersion));
                app.Findings.IssueFinding(id, issue, d.RowVersion);
                Assert.Equal(FindingStatus.Issued, app.Findings.GetFinding(id).Status);
            }
            // The database refuses an issued suspected-irregularity finding without its escalation record.
            Assert.Throws<SqlException>(() => WorkWorld.Sql("UPDATE fnd.Findings SET EscalatedOn = NULL WHERE Id = @id", new SqlParameter("@id", id)));

            var plain = w.Approved();
            using (var app = FindingWorld.As(w.T.Manager))
                Invalid(() => app.Findings.RecordEscalation(plain, new EscalationInput { EscalatedTo = "Synthetic ACB", EscalatedOn = DateTime.UtcNow.Date }, app.Findings.GetFinding(plain).RowVersion));
        }

        // ------------------------------------------------------------------ responses and remediation

        [Fact]
        public void Responses_record_their_source_and_team_entries_need_who_gave_them()
        {
            var w = FindingWorld.Create();
            var id = w.Issued();
            using (var app = FindingWorld.As(w.ReadOnly)) Denied(() => app.Findings.RecordResponse(id, Agreed("x"), app.Findings.GetFinding(id).RowVersion));
            using (var app = FindingWorld.As(w.T.Client))
            {
                Invalid(() => app.Findings.RecordResponse(id, new ResponseInput { Stance = ResponseStance.Agreed, Text = " " }, app.Findings.GetFinding(id).RowVersion));
                app.Findings.RecordResponse(id, Agreed("ignored for management"), app.Findings.GetFinding(id).RowVersion);
                var d = app.Findings.GetFinding(id);
                Assert.Equal(FindingStatus.Responded, d.Status);
                Assert.Equal(ResponseSource.Management, d.Responses.Single().Source);
                Assert.Null(d.Responses.Single().ReceivedFrom);
                Assert.Equal("Entered by management", d.Responses.Single().SourceText);
            }
            using (var app = FindingWorld.As(w.T.Auditor))
            {
                Assert.Contains("who in management", Invalid(() => app.Findings.RecordResponse(id, Agreed(), app.Findings.GetFinding(id).RowVersion)).Message);
                app.Findings.RecordResponse(id, new ResponseInput { Stance = ResponseStance.PartiallyAgreed, Text = "Synthetic revised response.", ReceivedFrom = "Synthetic branch manager, by e-mail" },
                    app.Findings.GetFinding(id).RowVersion);
                var r = app.Findings.GetFinding(id).Responses;
                Assert.Equal(2, r.Count);                                                                  // added, never overwritten
                Assert.Equal(ResponseSource.RecordedByTeam, r[1].Source);
                Assert.Contains("on management's behalf (Synthetic branch manager, by e-mail)", r[1].SourceText);
            }
            Assert.Throws<SqlException>(() => WorkWorld.Sql("UPDATE fnd.Responses SET ReceivedFrom = NULL WHERE FindingId = @id AND Source = 2", new SqlParameter("@id", id)));
        }

        [Fact]
        public void Remediation_actions_close_only_by_independent_verification_or_partner_risk_acceptance()
        {
            var w = FindingWorld.Create();
            var id = w.Issued();
            Guid byClient, byManager, accepted;
            using (var app = FindingWorld.As(w.T.Client))
            {
                Invalid(() => app.Findings.AddAction(id, new ActionInput { Description = "Close directly", Status = RemediationStatus.Closed }));
                byClient = app.Findings.AddAction(id, new ActionInput { Description = "Synthetic: start daily reconciliation.", Owner = "Synthetic branch manager", TargetDate = DateTime.UtcNow.Date.AddDays(30) });
                var x = app.Findings.GetFinding(id).Actions.Single(a => a.Id == byClient);
                Assert.Equal(1, x.Sequence);
                Assert.True(x.CanUpdate);
                Assert.False(x.CanVerify);
                Invalid(() => app.Findings.UpdateAction(byClient, new ActionInput { Description = x.Description, Status = RemediationStatus.Implemented }, " ", x.RowVersion));
                app.Findings.UpdateAction(byClient, new ActionInput { Description = x.Description, Owner = x.Owner, TargetDate = x.TargetDate, Status = RemediationStatus.Implemented },
                    "Synthetic: reconciliations from 1 Dec signed by the accountant.", x.RowVersion);
                x = app.Findings.GetFinding(id).Actions.Single(a => a.Id == byClient);
                Denied(() => app.Findings.VerifyAction(byClient, "Self verification", null, x.RowVersion));
            }
            using (var app = FindingWorld.As(w.T.Manager))
            {
                byManager = app.Findings.AddAction(id, new ActionInput { Description = "Synthetic: train the cash staff." });
                accepted = app.Findings.AddAction(id, new ActionInput { Description = "Synthetic: replace the vault register system." });
                var x = app.Findings.GetFinding(id).Actions.Single(a => a.Id == byManager);
                app.Findings.UpdateAction(byManager, new ActionInput { Description = x.Description, Status = RemediationStatus.Implemented }, "Synthetic: training held.", x.RowVersion);
                x = app.Findings.GetFinding(id).Actions.Single(a => a.Id == byManager);
                Assert.False(x.CanVerify);
                Denied(() => app.Findings.VerifyAction(byManager, "Verified by myself", null, x.RowVersion));   // four-eyes
                var y = app.Findings.GetFinding(id).Actions.Single(a => a.Id == byClient);
                Invalid(() => app.Findings.VerifyAction(byClient, " ", null, y.RowVersion));
                app.Findings.VerifyAction(byClient, "Synthetic: inspected five reconciliations.", w.File, y.RowVersion);
                Denied(() => app.Findings.AcceptRisk(accepted, "SYN-ACB-1", null, app.Findings.GetFinding(id).Actions.Single(a => a.Id == accepted).RowVersion));   // partner only
                Invalid(() => app.Findings.CloseFinding(id, null, app.Findings.GetFinding(id).RowVersion));        // no response, open actions
            }
            using (var app = FindingWorld.As(w.T.ReviewerManager))
                app.Findings.VerifyAction(byManager, "Synthetic: attendance sheet inspected.", null, app.Findings.GetFinding(id).Actions.Single(a => a.Id == byManager).RowVersion);
            using (var app = FindingWorld.As(w.T.Partner))
            {
                var z = app.Findings.GetFinding(id).Actions.Single(a => a.Id == accepted);
                Assert.True(z.CanAcceptRisk);
                Invalid(() => app.Findings.AcceptRisk(accepted, " ", null, z.RowVersion));
                app.Findings.AcceptRisk(accepted, "SYN-ACB-2026-7", "Synthetic: compensating weekly review.", z.RowVersion);
            }
            using (var app = FindingWorld.As(w.T.Client)) app.Findings.RecordResponse(id, Agreed(), app.Findings.GetFinding(id).RowVersion);
            using (var app = FindingWorld.As(w.T.Manager))
            {
                var d = app.Findings.GetFinding(id);
                Assert.Equal(new[] { RemediationStatus.Closed, RemediationStatus.Closed, RemediationStatus.RiskAccepted }, d.Actions.Select(a => a.Status));
                Assert.Null(d.ClosureProblem);
                app.Findings.CloseFinding(id, null, d.RowVersion);
                d = app.Findings.GetFinding(id);
                Assert.Equal(FindingStatus.Closed, d.Status);
                Invalid(() => app.Findings.AddAction(id, new ActionInput { Description = "Too late action" }));
                Invalid(() => app.Findings.RecordResponse(id, Agreed("x"), d.RowVersion));
            }
            // The database refuses a closed action without its verification note.
            Assert.Throws<SqlException>(() => WorkWorld.Sql("UPDATE fnd.RemediationActions SET VerificationNote = NULL WHERE Id = @id", new SqlParameter("@id", byClient)));
        }

        [Fact]
        public void A_finding_without_actions_is_closed_only_by_a_partner_with_a_note()
        {
            var w = FindingWorld.Create();
            var id = w.Issued();
            using (var app = FindingWorld.As(w.T.Client)) app.Findings.RecordResponse(id, Agreed(), app.Findings.GetFinding(id).RowVersion);
            using (var app = FindingWorld.As(w.T.Manager)) Invalid(() => app.Findings.CloseFinding(id, "Synthetic note", app.Findings.GetFinding(id).RowVersion));
            using (var app = FindingWorld.As(w.T.Partner))
            {
                Invalid(() => app.Findings.CloseFinding(id, null, app.Findings.GetFinding(id).RowVersion));
                app.Findings.CloseFinding(id, "Synthetic: management corrected the register; verified on site.", app.Findings.GetFinding(id).RowVersion);
                Assert.Equal(FindingStatus.Closed, app.Findings.GetFinding(id).Status);
            }
            using (var app = FindingWorld.As(w.T.Client))
            {
                var d = app.Findings.GetFinding(id);                                                      // the client still sees the closed finding
                Assert.False(d.CanRespond);
                Assert.Contains(app.Findings.ListMine(), m => m.Id == id && m.Status == FindingStatus.Closed);
            }
        }

        // ------------------------------------------------------------------ overdue, tracker and engagement status

        [Fact]
        public void Overdue_is_derived_and_shown_to_the_client_and_in_the_tracker()
        {
            var w = FindingWorld.Create();
            var id = w.Issued();
            Guid action;
            using (var app = FindingWorld.As(w.T.Client))
            {
                Assert.False(app.Findings.GetFinding(id).ResponseOverdue);
                action = app.Findings.AddAction(id, new ActionInput { Description = "Synthetic: back-dated action.", TargetDate = DateTime.UtcNow.Date.AddDays(-2) });
            }
            WorkWorld.Sql("UPDATE fnd.Findings SET ResponseDueDate = @d WHERE Id = @id", new SqlParameter("@d", DateTime.UtcNow.Date.AddDays(-1)), new SqlParameter("@id", id));
            using (var app = FindingWorld.As(w.T.Client))
            {
                var d = app.Findings.GetFinding(id);
                Assert.True(d.ResponseOverdue);
                Assert.True(d.Actions.Single().Overdue);
                var mine = app.Findings.ListMine().Single(m => m.Id == id);
                Assert.True(mine.ResponseOverdue);
                Assert.Equal(1, mine.OverdueActions);
            }
            using (var app = FindingWorld.As(w.T.Partner))
            {
                Assert.Contains(app.Findings.ListTrackerOrganisations(), o => o.Value == w.T.OrganisationId.ToString());
                var rows = app.Findings.GetTracker(w.T.OrganisationId).Rows.Where(r => r.FindingId == id).ToList();
                Assert.Equal(2, rows.Count);
                Assert.All(rows, r => Assert.True(r.Overdue));
                Assert.Contains(rows, r => r.Item == "Management response");
                var s = app.Findings.GetOverview(w.Engagement).Findings.Single(f => f.Id == id);
                Assert.True(s.ResponseOverdue);
                Assert.Equal(1, s.OverdueActions);
            }
            using (var app = FindingWorld.As(w.T.OutsideAuditor))
                Assert.DoesNotContain(app.Findings.GetTracker(w.T.OrganisationId).Rows, r => r.FindingId == id);   // not on the team
            using (var app = FindingWorld.As(w.T.Client)) app.Findings.RecordResponse(id, Agreed(), app.Findings.GetFinding(id).RowVersion);
            using (var app = FindingWorld.As(w.T.Auditor))
            {
                Assert.False(app.Findings.GetFinding(id).ResponseOverdue);
                Assert.Single(app.Findings.GetTracker(w.T.OrganisationId).Rows, r => r.FindingId == id);
            }
        }

        [Fact]
        public void A_closed_engagement_allows_follow_up_but_no_new_findings_and_a_cancelled_one_is_read_only()
        {
            var w = FindingWorld.Create();
            var issued = w.Issued();
            var inReview = w.Submitted();
            SetEngagementStatus(w.Engagement, EngagementStatus.Closed);
            using (var app = FindingWorld.As(w.T.Manager))
            {
                Denied(() => app.Findings.CreateFinding(w.Engagement, FindingWorld.Input()));
                Denied(() => app.Findings.ApproveFinding(inReview, app.Findings.GetFinding(inReview).RowVersion));
                app.Findings.RecordResponse(issued, Agreed("Synthetic branch manager, in the closing meeting"), app.Findings.GetFinding(issued).RowVersion);
                app.Findings.AddAction(issued, new ActionInput { Description = "Synthetic follow-up after closing." });
            }
            using (var app = FindingWorld.As(w.T.Client)) app.Findings.AddAction(issued, new ActionInput { Description = "Synthetic client action after closing." });

            SetEngagementStatus(w.Engagement, EngagementStatus.Cancelled);
            using (var app = FindingWorld.As(w.T.Manager))
            {
                var d = app.Findings.GetFinding(issued);                                                  // still visible to the team
                Assert.False(d.CanAddAction || d.CanClose || d.CanRespond);
                Denied(() => app.Findings.AddAction(issued, new ActionInput { Description = "Synthetic cancelled." }));
                Denied(() => app.Findings.CreateReport(w.Engagement, ReportTemplate.InternalAudit));
            }
            using (var app = FindingWorld.As(w.T.Client))
            {
                Assert.DoesNotContain(app.Findings.ListMine(), m => m.Id == issued);
                Denied(() => app.Findings.AddAction(issued, new ActionInput { Description = "Synthetic cancelled." }));
            }
        }

        [Fact]
        public void Every_finding_write_is_audited()
        {
            var w = FindingWorld.Create();
            var id = w.Issued();
            // Created, linked, cited, submitted, approved, issued.
            Assert.True(TestWorld.CountEventsFor("Finding", id) >= 6);
            var before = TestWorld.CountEventsFor("Finding", id);
            using (var app = FindingWorld.As(w.T.Client)) app.Findings.RecordResponse(id, Agreed(), app.Findings.GetFinding(id).RowVersion);
            Assert.Equal(before + 1, TestWorld.CountEventsFor("Finding", id));
        }
    }
}
