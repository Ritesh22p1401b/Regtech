using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Linq;
using System.Threading.Tasks;
using Regtech.Application.Agents;
using Regtech.Application.Common;
using Regtech.Application.Risk;
using Regtech.Application.Workpapers;
using Regtech.Domain.Agents;
using Regtech.Domain.Engagements;
using Regtech.Domain.Entities;
using Regtech.Domain.Risk;
using Regtech.Domain.Workpapers;
using Regtech.Tests.Agents;
using Regtech.Tests.Persistence;
using Regtech.Tests.Risk;
using Regtech.Tests.Scenarios;
using Xunit;
using static Regtech.Tests.Agents.ScriptedModel;

namespace Regtech.Tests.Workpapers
{
    /// <summary>
    /// Phase 8 exit gate: configurable procedures, source-linked workpapers with deterministic results, exception disposition,
    /// human-only physical verification, four-eyes review and sign-off, the concurrent-auditor rotation register and the AI
    /// narrative guard. Synthetic data only.
    /// </summary>
    [Collection(DatabaseCollection.Name)]
    public class WorkpaperWorkflowTests
    {
        private static void Denied(Action action)
        {
            var ex = Assert.Throws<AccessDeniedException>(action);
            Assert.Equal(AccessDeniedException.GenericMessage, ex.Message);
        }

        private static ValidationFailedException Invalid(Action action) => Assert.Throws<ValidationFailedException>(action);

        private static WorkpaperDetail Get(string user, Guid wp)
        {
            using (var app = WorkWorld.As(user)) return app.Workpapers.GetWorkpaper(wp);
        }

        // ------------------------------------------------------------------ procedures

        [Fact]
        public void Procedure_needs_every_field_and_a_different_approver()
        {
            var w = WorkWorld.Create();
            Guid id;
            using (var app = WorkWorld.As(w.T.Auditor))
            {
                var incomplete = WorkWorld.Complete(TestWorld.Unique("PR"));
                incomplete.ExpectedResult = null;
                id = app.Workpapers.CreateProcedure(w.T.OrganisationId, incomplete);
                Denied(() => app.Workpapers.ApproveProcedure(id, app.Workpapers.GetProcedure(id).RowVersion)); // auditors cannot approve
            }
            using (var app = WorkWorld.As(w.T.Manager))
            {
                var d = app.Workpapers.GetProcedure(id);
                Assert.Contains(d.MissingForApproval, m => m.Contains("Expected"));
                Invalid(() => app.Workpapers.ApproveProcedure(id, d.RowVersion));
                var input = WorkWorld.Complete(d.Values.Code);
                app.Workpapers.UpdateProcedure(id, input, d.RowVersion);
                // Whoever last edited the draft is a preparer too and cannot approve it.
                Assert.False(app.Workpapers.GetProcedure(id).CanApprove);
                Denied(() => app.Workpapers.ApproveProcedure(id, app.Workpapers.GetProcedure(id).RowVersion));
            }
            using (var app = WorkWorld.As(w.T.Partner))
            {
                app.Workpapers.ApproveProcedure(id, app.Workpapers.GetProcedure(id).RowVersion);
                Assert.Equal(ProcedureStatus.Approved, app.Workpapers.GetProcedure(id).Status);
                Invalid(() => app.Workpapers.UpdateProcedure(id, WorkWorld.Complete(app.Workpapers.GetProcedure(id).Values.Code), app.Workpapers.GetProcedure(id).RowVersion));    // approved is immutable
            }
            using (var app = WorkWorld.As(w.T.Manager))
            {
                var v2 = app.Workpapers.NewProcedureVersion(id);
                Denied(() => app.Workpapers.ApproveProcedure(v2, app.Workpapers.GetProcedure(v2).RowVersion));   // the manager created v2
            }
            using (var app = WorkWorld.As(w.T.Client)) Denied(() => app.Workpapers.GetProcedures(w.T.OrganisationId));
        }

        [Fact]
        public void Para_11_starter_creates_fourteen_drafts_with_no_invented_procedure_content()
        {
            var w = WorkWorld.Create();
            using (var app = WorkWorld.As(w.T.Manager))
            {
                Assert.Equal(14, app.Workpapers.AddConcurrentAuditStarter(w.T.OrganisationId));
                Assert.Equal(0, app.Workpapers.AddConcurrentAuditStarter(w.T.OrganisationId));     // idempotent
                var library = app.Workpapers.GetProcedures(w.T.OrganisationId);
                var starters = library.Procedures.Where(p => p.Code.StartsWith("CA-11-")).ToList();
                Assert.Equal(14, starters.Count);
                Assert.All(starters, p => Assert.Equal(ProcedureStatus.Draft, p.Status));
                foreach (var s in starters)
                {
                    var d = app.Workpapers.GetProcedure(s.Id);
                    Assert.Null(d.Values.Objective);
                    Assert.Null(d.Values.Criterion);
                    Assert.Equal(ConcurrentAuditStarter.Procedures.Single(p => p.Code == s.Code).Steps, d.Values.TestSteps);   // para 11 sub-points only (W2)
                    Assert.Null(d.Values.Population);
                    Assert.Null(d.Values.ExceptionConditions);
                    Assert.Null(d.Values.Limitations);
                    Assert.Null(d.Values.ExpectedResult);
                    Assert.Contains("para 11(", d.Values.SourceNote);
                    Assert.NotEmpty(d.MissingForApproval);
                    Assert.Equal(new[] { AuditType.ConcurrentAudit }, d.Values.AuditTypes);
                    Assert.Equal(new[] { EntityCategory.CommercialBank }, d.Values.EntityCategories);
                }
            }
        }

        [Fact]
        public void Workpaper_uses_only_an_approved_procedure_that_applies_to_the_audit_type_and_entity_category()
        {
            var w = WorkWorld.Create();
            var sfbOnly = w.ApprovedProcedure(category: EntityCategory.SmallFinanceBank);
            var statutory = w.ApprovedProcedure(type: AuditType.StatutoryBranchAudit);
            Guid draft;
            using (var app = WorkWorld.As(w.T.Auditor)) draft = app.Workpapers.CreateProcedure(w.T.OrganisationId, WorkWorld.Complete(TestWorld.Unique("PR")));
            using (var app = WorkWorld.As(w.T.Auditor))
            {
                foreach (var p in new[] { sfbOnly, statutory, draft })
                    Invalid(() => app.Workpapers.CreateWorkpaper(w.Engagement, new WorkpaperCreateInput { ProcedureId = p }));
                Invalid(() => app.Workpapers.CreateWorkpaper(w.Engagement, new WorkpaperCreateInput { ProcedureId = w.ApprovedProcedure(), ProgrammeStepId = Guid.NewGuid() }));
                Assert.DoesNotContain(app.Workpapers.GetWorkpapers(w.Engagement).Procedures, o => o.Id == sfbOnly || o.Id == statutory || o.Id == draft);
            }
        }

        // ------------------------------------------------------------------ the full lifecycle

        [Fact]
        public void Seeded_sample_results_submission_and_independent_sign_off()
        {
            var w = WorkWorld.Create();
            var proc = w.ApprovedProcedure();
            var wp = w.Workpaper(proc);
            using (var app = WorkWorld.As(w.T.Auditor))
            {
                Invalid(() => app.Workpapers.DrawSample(wp, 5, 7, app.Workpapers.GetWorkpaper(wp).RowVersion));      // population size first
                WorkWorld.Population(app, wp, 300);
                app.Workpapers.DrawSample(wp, 6, 31337, app.Workpapers.GetWorkpaper(wp).RowVersion);
                var d = app.Workpapers.GetWorkpaper(wp);
                Assert.Equal(SamplingEngine.Select(300, 6, 31337), d.Items.Select(i => i.PopulationIndex.Value));
                Assert.Equal(31337, d.SampleSeed);
                Assert.Equal(SamplingEngine.Version, d.SamplingEngineVersion);
                Assert.False(d.CanSubmit);
                Assert.Contains(d.SubmissionProblems, p => p.Contains("no result"));
                Invalid(() => app.Workpapers.SubmitWorkpaper(wp, d.RowVersion));
                foreach (var item in d.Items)
                    app.Workpapers.RecordResult(wp, item.Id, new SampleResultInput { ItemReference = "SYN-" + item.PopulationIndex, Result = SampleResult.Pass });
                Invalid(() => app.Workpapers.DrawSample(wp, 6, 1, app.Workpapers.GetWorkpaper(wp).RowVersion));        // results exist: no redraw
                app.Workpapers.SaveNarrative(wp, "Synthetic narrative.", app.Workpapers.GetWorkpaper(wp).RowVersion);
                d = app.Workpapers.GetWorkpaper(wp);
                Assert.True(d.CanSubmit);
                app.Workpapers.SubmitWorkpaper(wp, d.RowVersion);
                d = app.Workpapers.GetWorkpaper(wp);
                Assert.Equal(WorkpaperStatus.Submitted, d.Status);
                Assert.Equal(d.Conclusion.InputsSha256, d.StoredResultSha256);
                Assert.Equal(WorkpaperOutcome.NoExceptions, d.Conclusion.Outcome);
                Assert.False(d.CanSignOff);
                Denied(() => app.Workpapers.SignOffWorkpaper(wp, d.RowVersion));                                          // preparer and tester
                Invalid(() => app.Workpapers.SaveNarrative(wp, "Changed after submission.", d.RowVersion));             // submitted is locked
            }
            using (var app = WorkWorld.As(w.ReadOnly)) Denied(() => app.Workpapers.SignOffWorkpaper(wp, Get(w.T.Manager, wp).RowVersion));
            using (var app = WorkWorld.As(w.T.ReviewerManager))
            {
                var d = app.Workpapers.GetWorkpaper(wp);
                Assert.True(d.CanSignOff);
                app.Workpapers.SignOffWorkpaper(wp, d.RowVersion);
                d = app.Workpapers.GetWorkpaper(wp);
                Assert.Equal(WorkpaperStatus.Reviewed, d.Status);
                Assert.False(d.CanEdit);
                Invalid(() => app.Workpapers.ReturnWorkpaper(wp, "Too late.", d.RowVersion));
            }
            using (var app = WorkWorld.As(w.T.Auditor)) Invalid(() => app.Workpapers.SaveNarrative(wp, "Changed after review.", Get(w.T.Auditor, wp).RowVersion));
        }

        [Fact]
        public void A_reviewer_who_tested_an_item_cannot_sign_off()
        {
            var w = WorkWorld.Create();
            var wp = w.Workpaper(w.ApprovedProcedure());
            using (var app = WorkWorld.As(w.T.Auditor))
            {
                WorkWorld.Population(app, wp, 50);
                app.Workpapers.DrawSample(wp, 2, 5, app.Workpapers.GetWorkpaper(wp).RowVersion);
            }
            var items = Get(w.T.Auditor, wp).Items;
            using (var app = WorkWorld.As(w.T.ReviewerManager))
                app.Workpapers.RecordResult(wp, items[0].Id, new SampleResultInput { ItemReference = "SYN-1", Result = SampleResult.Pass });
            using (var app = WorkWorld.As(w.T.Auditor))
            {
                app.Workpapers.RecordResult(wp, items[1].Id, new SampleResultInput { ItemReference = "SYN-2", Result = SampleResult.Pass });
                app.Workpapers.SaveNarrative(wp, "Synthetic narrative.", app.Workpapers.GetWorkpaper(wp).RowVersion);
                app.Workpapers.SubmitWorkpaper(wp, app.Workpapers.GetWorkpaper(wp).RowVersion);
            }
            using (var app = WorkWorld.As(w.T.ReviewerManager))
            {
                Assert.False(app.Workpapers.GetWorkpaper(wp).CanSignOff);
                Denied(() => app.Workpapers.SignOffWorkpaper(wp, app.Workpapers.GetWorkpaper(wp).RowVersion));
            }
            using (var app = WorkWorld.As(w.T.Manager)) app.Workpapers.SignOffWorkpaper(wp, app.Workpapers.GetWorkpaper(wp).RowVersion);   // the lead did not test
        }

        [Fact]
        public void Value_comparison_decides_the_result_and_exceptions_need_a_valid_disposition()
        {
            var w = WorkWorld.Create();
            var wp = w.Workpaper(w.ApprovedProcedure(tolerance: 1m));
            using (var app = WorkWorld.As(w.T.Auditor))
            {
                WorkWorld.Population(app, wp, 40);
                app.Workpapers.DrawSample(wp, 3, 11, app.Workpapers.GetWorkpaper(wp).RowVersion);
                var items = app.Workpapers.GetWorkpaper(wp).Items;
                // The auditor's chosen result is ignored when both amounts are given: the comparison decides.
                Assert.Equal(SampleResult.Pass, app.Workpapers.RecordResult(wp, items[0].Id, new SampleResultInput { ItemReference = "SYN-A", ExpectedAmount = 1000m, ObservedAmount = 1000.75m, Result = SampleResult.Exception }));
                Assert.Equal(SampleResult.Exception, app.Workpapers.RecordResult(wp, items[1].Id, new SampleResultInput { ItemReference = "SYN-B", ExpectedAmount = 1000m, ObservedAmount = 1250m, Result = SampleResult.Pass }));
                Invalid(() => app.Workpapers.RecordResult(wp, items[2].Id, new SampleResultInput { ItemReference = "SYN-C", ExpectedAmount = 5m }));
                Invalid(() => app.Workpapers.RecordResult(wp, items[2].Id, new SampleResultInput { ItemReference = "SYN-C", Result = SampleResult.NotApplicable }));  // needs a reason
                app.Workpapers.RecordResult(wp, items[2].Id, new SampleResultInput { ItemReference = "SYN-C", Result = SampleResult.Pass });
                app.Workpapers.SaveNarrative(wp, "Synthetic narrative.", app.Workpapers.GetWorkpaper(wp).RowVersion);

                var d = app.Workpapers.GetWorkpaper(wp);
                Assert.Contains(d.SubmissionProblems, p => p.StartsWith("Item " + items[1].Sequence + " is an exception"));
                var x = app.Workpapers.AddException(wp, new ExceptionInput { SampleItemId = items[1].Id, Description = "Synthetic difference of 250.00", Severity = ExceptionSeverity.Major });
                Invalid(() => app.Workpapers.AddException(wp, new ExceptionInput { SampleItemId = items[0].Id, Description = "Not an exception item" }));
                Assert.Contains(app.Workpapers.GetWorkpaper(wp).SubmissionProblems, p => p.Contains("disposition") || p.Contains("Disposition") || p.Contains("open"));
                Invalid(() => app.Workpapers.DisposeException(wp, x, new DispositionInput { Disposition = ExceptionDisposition.RectifiedOnSpot, Note = "Fixed." }));             // para 22: major
                Invalid(() => app.Workpapers.DisposeException(wp, x, new DispositionInput { Disposition = ExceptionDisposition.ReportedToControllingOffice, Note = "Sent." })); // reference and date
                Invalid(() => app.Workpapers.DisposeException(wp, x, new DispositionInput { Disposition = ExceptionDisposition.ReportedToControllingOffice, Reference = "SYN-CO-7", Date = DateTime.UtcNow.Date.AddDays(3) }));
                app.Workpapers.DisposeException(wp, x, new DispositionInput { Disposition = ExceptionDisposition.ReportedToControllingOffice, Reference = "SYN-CO-7", Date = DateTime.UtcNow.Date });
                app.Workpapers.SubmitWorkpaper(wp, app.Workpapers.GetWorkpaper(wp).RowVersion);
                d = app.Workpapers.GetWorkpaper(wp);
                Assert.Equal(WorkpaperOutcome.ExceptionsNoted, d.Conclusion.Outcome);
                Assert.Equal(1, d.Conclusion.ExceptionCount);
                Assert.Equal(3, d.Conclusion.TestedCount);
            }
        }

        [Fact]
        public void Suspected_irregularity_must_be_referred_and_cannot_be_rectified_on_the_spot()
        {
            var w = WorkWorld.Create();
            var wp = w.Workpaper(w.ApprovedProcedure());
            using (var app = WorkWorld.As(w.T.Auditor))
            {
                var x = app.Workpapers.AddException(wp, new ExceptionInput { Description = "Synthetic unexplained entry", Severity = ExceptionSeverity.Minor, SuspectedIrregularity = true });
                Invalid(() => app.Workpapers.DisposeException(wp, x, new DispositionInput { Disposition = ExceptionDisposition.RectifiedOnSpot, Note = "Fixed." }));
                Invalid(() => app.Workpapers.DisposeException(wp, x, new DispositionInput { Disposition = ExceptionDisposition.ReferredForInvestigation }));   // date needed
                app.Workpapers.DisposeException(wp, x, new DispositionInput { Disposition = ExceptionDisposition.ReferredForInvestigation, Date = DateTime.UtcNow.Date, Note = "Referred to IAD (HO) per para 24 (synthetic)." });
                Assert.Empty(app.Workpapers.GetWorkpaper(wp).Exceptions.Single().Problems);
            }
        }

        [Fact]
        public void Physical_verification_is_recorded_only_by_the_auditor_and_documents_alone_never_satisfy_it()
        {
            var w = WorkWorld.Create();
            var wp = w.ReadyWorkpaper(w.ApprovedProcedure(physical: true));
            using (var app = WorkWorld.As(w.T.Auditor))
            {
                var d = app.Workpapers.GetWorkpaper(wp);
                Assert.True(d.PhysicalVerificationRequired);
                Assert.Contains(d.SubmissionProblems, p => p.Contains("physical verification"));
                Invalid(() => app.Workpapers.SubmitWorkpaper(wp, d.RowVersion));
                Invalid(() => app.Workpapers.RecordPhysicalVerification(wp, new PhysicalVerificationInput { PerformedOn = DateTime.UtcNow.Date.AddDays(2), Place = "Synthetic branch vault" }));
            }
            using (var app = WorkWorld.As(w.ReadOnly))
                Denied(() => app.Workpapers.RecordPhysicalVerification(wp, new PhysicalVerificationInput { PerformedOn = DateTime.UtcNow.Date, Place = "Synthetic branch vault" }));
            using (var app = WorkWorld.As(w.T.Auditor))
            {
                app.Workpapers.RecordPhysicalVerification(wp, new PhysicalVerificationInput { PerformedOn = DateTime.UtcNow.Date, Place = "Synthetic branch vault", Note = "Synthetic count." });
                var d = app.Workpapers.GetWorkpaper(wp);
                Assert.NotNull(d.PhysicalVerifiedBy);
                app.Workpapers.SubmitWorkpaper(wp, d.RowVersion);
            }
        }

        [Fact]
        public void Review_notes_block_sign_off_until_cleared_by_someone_other_than_the_responder()
        {
            var w = WorkWorld.Create();
            var wp = w.ReadyWorkpaper(w.ApprovedProcedure());
            using (var app = WorkWorld.As(w.T.Auditor)) app.Workpapers.SubmitWorkpaper(wp, app.Workpapers.GetWorkpaper(wp).RowVersion);
            Guid note;
            using (var app = WorkWorld.As(w.T.Auditor)) Denied(() => app.Workpapers.RaiseReviewNote(wp, "Self review"));
            using (var app = WorkWorld.As(w.T.ReviewerManager))
            {
                note = app.Workpapers.RaiseReviewNote(wp, "Synthetic: explain the completeness check.");
                Invalid(() => app.Workpapers.SignOffWorkpaper(wp, app.Workpapers.GetWorkpaper(wp).RowVersion));
                app.Workpapers.ReturnWorkpaper(wp, "Please respond to the note.", app.Workpapers.GetWorkpaper(wp).RowVersion);
            }
            using (var app = WorkWorld.As(w.T.Auditor))
            {
                var d = app.Workpapers.GetWorkpaper(wp);
                Assert.Equal(WorkpaperStatus.Draft, d.Status);
                Assert.Null(d.StoredResultSha256);
                Assert.Equal("Please respond to the note.", d.ReturnNote);
                app.Workpapers.RespondReviewNote(wp, note, "Synthetic: agreed to the extract control total.");
                Denied(() => app.Workpapers.ClearReviewNote(wp, note));
                app.Workpapers.SubmitWorkpaper(wp, app.Workpapers.GetWorkpaper(wp).RowVersion);
            }
            using (var app = WorkWorld.As(w.T.ReviewerManager))
            {
                Assert.False(app.Workpapers.GetWorkpaper(wp).CanSignOff);
                app.Workpapers.ClearReviewNote(wp, note);
                app.Workpapers.SignOffWorkpaper(wp, app.Workpapers.GetWorkpaper(wp).RowVersion);
                Assert.Equal(WorkpaperStatus.Reviewed, app.Workpapers.GetWorkpaper(wp).Status);
            }
        }

        [Fact]
        public void Sign_off_refuses_results_changed_behind_the_service_after_submission()
        {
            var w = WorkWorld.Create();
            var wp = w.ReadyWorkpaper(w.ApprovedProcedure());
            using (var app = WorkWorld.As(w.T.Auditor)) app.Workpapers.SubmitWorkpaper(wp, app.Workpapers.GetWorkpaper(wp).RowVersion);
            WorkWorld.Sql("UPDATE TOP (1) wp.SampleItems SET Result = 2 WHERE WorkpaperId = @id", new SqlParameter("@id", wp));
            using (var app = WorkWorld.As(w.T.ReviewerManager))
            {
                var ex = Invalid(() => app.Workpapers.SignOffWorkpaper(wp, app.Workpapers.GetWorkpaper(wp).RowVersion));
                Assert.Contains(ex.Errors, e => e.Contains("no longer reproduce"));
            }
        }

        [Fact]
        public void Database_refuses_a_self_reviewed_workpaper_and_a_major_exception_rectified_on_the_spot()
        {
            var w = WorkWorld.Create();
            var wp = w.ReadyWorkpaper(w.ApprovedProcedure());
            using (var app = WorkWorld.As(w.T.Auditor)) app.Workpapers.SubmitWorkpaper(wp, app.Workpapers.GetWorkpaper(wp).RowVersion);
            Assert.Throws<SqlException>(() => WorkWorld.Sql(
                "UPDATE wp.Workpapers SET Status = 3, ReviewedUtc = SYSUTCDATETIME(), ReviewedByUserId = CreatedByUserId WHERE Id = @id", new SqlParameter("@id", wp)));
            Guid x;
            var wp2 = w.Workpaper(w.ApprovedProcedure());
            using (var app = WorkWorld.As(w.T.Auditor)) x = app.Workpapers.AddException(wp2, new ExceptionInput { Description = "Synthetic", Severity = ExceptionSeverity.Major });
            Assert.Throws<SqlException>(() => WorkWorld.Sql("UPDATE wp.Exceptions SET Disposition = 1, DispositionNote = 'x' WHERE Id = @id", new SqlParameter("@id", x)));
        }

        [Fact]
        public void A_risk_assessment_requiring_full_testing_forces_the_full_method()
        {
            var w = WorkWorld.Create();
            var rw = RiskWorld.Create(w.T);
            rw.ApprovedMethodology();
            var item = rw.Item(TestWorld.Unique("PRC"));
            rw.ApprovedAssessment(item, 4, 2, null, RiskTrend.Increasing);       // cell C: 100 % testing (see RiskWorkflowTests)
            Guid step;
            using (var app = WorkWorld.As(w.T.Auditor))
            {
                var programme = app.Risk.CreateProgramme(w.Engagement, "Synthetic programme", null);
                step = app.Risk.AddProgrammeStep(programme, new ProgrammeStepInput { Area = "Cash", Procedure = "Synthetic step.", UniverseItemId = item });
            }
            using (var app = WorkWorld.As(w.T.Manager))
            {
                var p = app.Risk.GetProgrammes(w.Engagement).Programmes.Single();
                app.Risk.ApproveProgramme(p.Id, p.RowVersion);
            }
            var wp = w.Workpaper(w.ApprovedProcedure(), step);
            using (var app = WorkWorld.As(w.T.Auditor))
            {
                WorkWorld.Population(app, wp, 4);
                app.Workpapers.DrawSample(wp, 2, 1, app.Workpapers.GetWorkpaper(wp).RowVersion);
                var d = app.Workpapers.GetWorkpaper(wp);
                Assert.True(d.FullTestingRequired);
                Assert.Contains(d.SubmissionProblems, s => s.Contains("100 %"));
                foreach (var i in d.Items) app.Workpapers.RecordResult(wp, i.Id, new SampleResultInput { ItemReference = "SYN", Result = SampleResult.Pass });
                app.Workpapers.SaveNarrative(wp, "Synthetic.", app.Workpapers.GetWorkpaper(wp).RowVersion);
                Invalid(() => app.Workpapers.SubmitWorkpaper(wp, app.Workpapers.GetWorkpaper(wp).RowVersion));
            }
        }

        [Fact]
        public void Outsiders_clients_and_read_only_members_cannot_change_workpapers()
        {
            var w = WorkWorld.Create();
            var wp = w.Workpaper(w.ApprovedProcedure());
            foreach (var user in new[] { w.T.OutsideAuditor, w.T.Client })
                using (var app = WorkWorld.As(user))
                {
                    Denied(() => app.Workpapers.GetWorkpaper(wp));
                    Denied(() => app.Workpapers.GetWorkpapers(w.Engagement));
                }
            using (var app = WorkWorld.As(w.ReadOnly))
            {
                var d = app.Workpapers.GetWorkpaper(wp);
                Assert.False(d.CanEdit);
                Denied(() => app.Workpapers.SaveNarrative(wp, "x", d.RowVersion));
                Denied(() => app.Workpapers.AddException(wp, new ExceptionInput { Description = "x" }));
                Denied(() => app.Workpapers.CreateWorkpaper(w.Engagement, new WorkpaperCreateInput { ProcedureId = w.ApprovedProcedure() }));
            }
        }

        // ------------------------------------------------------------------ concurrent-auditor register

        [Fact]
        public void Register_detects_rotation_violations_and_only_partners_record_the_policy()
        {
            var w = WorkWorld.Create();
            Guid firm, retired;
            using (var app = WorkWorld.As(w.T.Manager))
            {
                Denied(() => app.Workpapers.RecordConcurrentAuditPolicy(w.T.EntityId, new PolicyInput { PolicyReference = "SYN-POL", ApprovedOn = new DateTime(2026, 4, 1), TenureBreakMonths = 12 }, null));
                firm = app.Workpapers.AddAuditor(w.T.EntityId, new AuditorInput { Name = "Synthetic CA Firm", Kind = AuditorKind.ExternalFirm });
                app.Workpapers.AddAssignment(firm, new AssignmentInput { BusinessUnitId = w.T.BranchA, StartDate = new DateTime(2021, 4, 1), EndDate = new DateTime(2023, 3, 31) });
                app.Workpapers.AddAssignment(firm, new AssignmentInput { BusinessUnitId = w.T.BranchB, StartDate = new DateTime(2023, 4, 1), EndDate = new DateTime(2026, 6, 30) });
                retired = app.Workpapers.AddAuditor(w.T.EntityId, new AuditorInput { Name = "Synthetic retired officer", Kind = AuditorKind.RetiredBankStaff, DateOfBirth = new DateTime(1955, 1, 1) });
                app.Workpapers.AddAssignment(retired, new AssignmentInput { BusinessUnitId = w.T.BranchA, StartDate = new DateTime(2025, 1, 1), EndDate = new DateTime(2025, 12, 31) });
                Invalid(() => app.Workpapers.AddAuditor(w.T.EntityId, new AuditorInput { Name = "x", Kind = AuditorKind.ExternalFirm, DateOfBirth = new DateTime(1980, 1, 1) }));   // minimisation
            }
            using (var app = WorkWorld.As(w.T.Partner))
            {
                var r = app.Workpapers.GetAuditorRegister(w.T.EntityId, new DateTime(2026, 11, 29));
                Assert.True(r.RulesApply);
                var f = r.Auditors.Single(a => a.Id == firm);
                Assert.Contains(f.Results, x => x.Code == "CA-18-1" && x.Severity == RuleSeverity.Violation);    // 2021-04-01 .. 2026-06-30 > 5 years
                Assert.Contains(f.Results, x => x.Code == "CA-18-2" && x.Severity == RuleSeverity.Violation);    // Branch B 2023-04-01 .. 2026-06-30 > 3 years
                Assert.Contains(f.Results, x => x.Code == "CA-POLICY" && x.Severity == RuleSeverity.Warning);
                var o = r.Auditors.Single(a => a.Id == retired);
                Assert.Contains(o.Results, x => x.Code == "CA-18-3" && x.Severity == RuleSeverity.Violation);    // 70 on 2025-01-01
                app.Workpapers.RecordConcurrentAuditPolicy(w.T.EntityId, new PolicyInput { PolicyReference = "SYNTHETIC-ACB-CA-POLICY", ApprovedOn = new DateTime(2026, 4, 1), TenureBreakMonths = 12 }, null);
                Assert.DoesNotContain(app.Workpapers.GetAuditorRegister(w.T.EntityId).Auditors.Single(a => a.Id == firm).Results, x => x.Code == "CA-POLICY");
            }
            using (var app = WorkWorld.As(w.T.Auditor))
            {
                var r = app.Workpapers.GetAuditorRegister(w.T.EntityId);
                Assert.Null(r.Auditors.Single(a => a.Id == retired).DateOfBirth);                  // only editors see it
                Assert.False(r.CanEdit);
                Denied(() => app.Workpapers.AddAssignment(firm, new AssignmentInput { BusinessUnitId = w.T.BranchA, StartDate = new DateTime(2026, 7, 1) }));
            }
            using (var app = WorkWorld.As(w.T.Client)) Denied(() => app.Workpapers.GetAuditorRegister(w.T.EntityId));
        }

        // ------------------------------------------------------------------ AI narrative

        [Fact]
        public async Task Agent_narrative_is_stored_only_as_a_draft_and_physical_verification_claims_are_refused()
        {
            var aw = AgentWorld.Create();
            var w = new WorkWorld { T = aw.T, Engagement = aw.Engagement, ReadOnly = aw.ReadOnlyMember };
            var wp = w.Workpaper(w.ApprovedProcedure(physical: true));
            var m = new ScriptedModel()
                .Then(Tool("list_workpapers"))
                .Then(body => Tool("draft_workpaper_narrative", new { workpaperId = IdAfter(body, "workpaperId"), narrative = "The cash in the vault was physically verified and agreed to the register." }))
                .Then(body => Tool("draft_workpaper_narrative", new { workpaperId = wp.ToString(), narrative = "The uploaded cash register extract agrees to the balance recorded for the period." }))
                .Then(Final("Synthetic narrative proposed."));
            Guid runId;
            using (var app = aw.As(aw.T.Manager, m)) runId = await app.Agents.StartRunAsync(aw.Run(AgentKind.ControlTesting, aw.Profile(m)));
            AgentRunDetail run;
            using (var app = aw.As(aw.T.Manager, m)) run = app.Agents.GetRun(runId);
            Assert.Contains("physical verification required, NOT recorded", m.ChatBodies[1]);
            Assert.Equal(AgentStepOutcome.Refused, run.Steps[1].Outcome);
            Assert.Equal(AgentStepOutcome.ProposalCreated, run.Steps[2].Outcome);
            var approval = run.Approvals.Single();
            Assert.Equal(AgentApprovalKind.WorkpaperNarrative, approval.Kind);
            Assert.Null(Get(aw.T.Manager, wp).AiDraftNarrative);                                   // nothing before approval

            using (var app = aw.As(aw.T.Auditor, m)) Denied(() => app.Agents.DecideApproval(approval.Id, true, null, approval.RowVersion));
            using (var app = aw.As(aw.T.Manager, m)) app.Agents.DecideApproval(approval.Id, true, null, approval.RowVersion);
            var d = Get(aw.T.Auditor, wp);
            Assert.StartsWith("The uploaded cash register", d.AiDraftNarrative);
            Assert.Null(d.Narrative);                                                              // a draft, not the narrative
            using (var app = WorkWorld.As(aw.T.Auditor))
            {
                app.Workpapers.AdoptAiDraft(wp, d.RowVersion);
                d = app.Workpapers.GetWorkpaper(wp);
                Assert.True(d.NarrativeAdoptedFromAi);
                Assert.Equal(d.AiDraftNarrative, d.Narrative);
                Assert.Contains(d.SubmissionProblems, p => p.Contains("physical verification"));     // the AI draft does not satisfy it
                app.Workpapers.SaveNarrative(wp, d.Narrative + " Edited by the auditor.", d.RowVersion);
                Assert.False(app.Workpapers.GetWorkpaper(wp).NarrativeAdoptedFromAi);
            }
            // An AI draft that claims physical verification is refused at adoption even if it got into the store.
            WorkWorld.Sql("UPDATE wp.Workpapers SET AiDraftNarrative = 'We counted the cash in the vault.' WHERE Id = @id", new SqlParameter("@id", wp));
            using (var app = WorkWorld.As(aw.T.Auditor)) Invalid(() => app.Workpapers.AdoptAiDraft(wp, app.Workpapers.GetWorkpaper(wp).RowVersion));
        }
    }
}
