using System;
using System.Collections.Generic;
using Regtech.Application;
using Regtech.Application.Common;
using Regtech.Domain.Auditing;
using Regtech.Domain.Engagements;
using Regtech.Domain.Entities;
using Regtech.Domain.Organisations;
using Regtech.Tests.Persistence;
using Regtech.Tests.Scenarios;
using Xunit;

namespace Regtech.Tests.Security
{
    /// <summary>
    /// Phase 2 exit gate: a user of tenant A can neither read nor change anything in tenant B, the
    /// failure is indistinguishable from "not found", and every attempt is recorded as an AccessDenied event.
    /// </summary>
    [Collection(DatabaseCollection.Name)]
    public class TenantIsolationTests
    {
        private static readonly Lazy<(Tenant A, Tenant B, Guid EngagementB)> World = new Lazy<(Tenant, Tenant, Guid)>(() =>
        {
            var a = TestWorld.CreateTenant();
            var b = TestWorld.CreateTenant();
            return (a, b, TestWorld.CreateEngagement(b));
        });

        public static IEnumerable<object[]> CrossTenantOperations()
        {
            // Each operation is run by tenant A's most privileged people against tenant B's identifiers.
            yield return Op("GetOrganisation", (app, b, e) => app.Organisations.GetOrganisation(b.OrganisationId));
            yield return Op("ListMembers", (app, b, e) => app.Organisations.ListMembers(b.OrganisationId));
            yield return Op("AddMember", (app, b, e) => app.Organisations.AddMember(b.OrganisationId, "x@example.test", "X", TestWorld.Password, OrganisationRole.Auditor));
            yield return Op("ListEntities", (app, b, e) => app.Organisations.ListEntities(b.OrganisationId));
            yield return Op("GetEntity", (app, b, e) => app.Organisations.GetEntity(b.EntityId));
            yield return Op("CreateEntity", (app, b, e) => app.Organisations.CreateEntity(b.OrganisationId, "Intruder Bank", null, EntityCategory.CommercialBank, "IN", null));
            yield return Op("UpdateEntity", (app, b, e) => app.Organisations.UpdateEntity(b.EntityId, null, "Renamed", null, EntityCategory.Company, "IN", null, true));
            yield return Op("ListUnits", (app, b, e) => app.Organisations.ListUnits(b.EntityId));
            yield return Op("CreateUnit", (app, b, e) => app.Organisations.CreateUnit(b.EntityId, "X1", "Intruder", BusinessUnitType.Branch, null, null));
            yield return Op("ListEngagements", (app, b, e) => app.Engagements.ListEngagements(b.OrganisationId));
            yield return Op("GetEngagement", (app, b, e) => app.Engagements.GetEngagement(e));
            yield return Op("GetHistory", (app, b, e) => app.Engagements.GetHistory(e));
            yield return Op("ListTeamCandidates", (app, b, e) => app.Engagements.ListTeamCandidates(e));
            yield return Op("UpdateEngagement", (app, b, e) => app.Engagements.UpdateEngagement(new UpdateEngagementRequest
            {
                EngagementId = e, Title = "Hijacked", AuditType = AuditType.Other,
                PeriodStart = new DateTime(2026, 1, 1), PeriodEnd = new DateTime(2026, 1, 2)
            }));
            yield return Op("SetScope", (app, b, e) => app.Engagements.SetScope(e, new[] { b.BranchA }));
            yield return Op("AddTeamMember", (app, b, e) => app.Engagements.AddTeamMember(e, b.Auditor, EngagementRole.Auditor));
            yield return Op("ChangeStatus", (app, b, e) => app.Engagements.ChangeStatus(e, EngagementStatus.Cancelled, null, "hostile"));
            yield return Op("GetEngagementApplicability", (app, b, e) => app.Library.GetEngagementApplicability(e));
            yield return Op("GetEvidenceWorkspace", (app, b, e) => app.Evidence.GetWorkspace(e));
            yield return Op("CreateEvidenceRequest", (app, b, e) => app.Evidence.CreateRequest(e, new Regtech.Application.Evidence.EvidenceRequestInput { Category = "X", Title = "X" }));
            yield return Op("SendAllUnsentEvidence", (app, b, e) => app.Evidence.SendAllUnsent(e));
            yield return Op("ApplyChecklistTemplate", (app, b, e) => app.Evidence.ApplyTemplate(e, Guid.NewGuid(), null));
            yield return Op("ListChecklistTemplates", (app, b, e) => app.Evidence.ListTemplates(b.OrganisationId));
            yield return Op("CreateChecklistTemplate", (app, b, e) => app.Evidence.CreateTemplate(b.OrganisationId, "Intruder", null));
            yield return Op("CreateStarterChecklist", (app, b, e) => app.Evidence.CreateConcurrentAuditStarterTemplate(b.OrganisationId));
            yield return Op("GetAgentWorkspace", (app, b, e) => app.Agents.GetWorkspace(e));
            yield return Op("StartAgentRun", (app, b, e) => app.Agents.StartRunAsync(new Regtech.Application.Agents.StartAgentRunInput
            {
                EngagementId = e, Agent = Regtech.Domain.Agents.AgentKind.EvidenceReview, Task = "Hostile synthetic task"
            }).GetAwaiter().GetResult());
            yield return Op("ListEvidenceFilesForAgent", (app, b, e) => app.Evidence.ListFilesForAgent(e));
            yield return Op("SearchClausesForAgent", (app, b, e) => app.Library.SearchClausesForAgent(e, "register", 3));
            // Phase 7: risk and planning (entity-scoped) and programmes (engagement-scoped).
            yield return Op("GetRiskDashboard", (app, b, e) => app.Risk.GetDashboard(b.EntityId));
            yield return Op("GetUniverse", (app, b, e) => app.Risk.GetUniverse(b.EntityId));
            yield return Op("CreateUniverseItem", (app, b, e) => app.Risk.CreateUniverseItem(b.EntityId, new Regtech.Application.Risk.UniverseItemInput
            {
                Kind = Regtech.Domain.Risk.UniverseItemKind.Process, Code = "HOSTILE", Name = "Hostile"
            }));
            yield return Op("AddUnitsToUniverse", (app, b, e) => app.Risk.AddUnitsToUniverse(b.EntityId));
            yield return Op("GetControls", (app, b, e) => app.Risk.GetControls(b.EntityId));
            yield return Op("CreateControl", (app, b, e) => app.Risk.CreateControl(b.EntityId, new Regtech.Application.Risk.ControlInput
            {
                Code = "HOSTILE", Title = "Hostile", ControlType = Regtech.Domain.Risk.ControlType.Preventive, Nature = Regtech.Domain.Risk.ControlNature.Manual
            }));
            yield return Op("CreateMethodology", (app, b, e) => app.Risk.CreateMethodology(b.EntityId, Regtech.Domain.Risk.MethodologyBasis.RbiIafDirections2026, "Hostile"));
            yield return Op("CreatePlan", (app, b, e) => app.Risk.CreatePlan(b.EntityId, new Regtech.Application.Risk.PlanInput
            {
                Title = "Hostile", PeriodStart = new DateTime(2027, 4, 1), PeriodEnd = new DateTime(2028, 3, 31)
            }));
            yield return Op("GetProgrammes", (app, b, e) => app.Risk.GetProgrammes(e));
            yield return Op("CreateProgramme", (app, b, e) => app.Risk.CreateProgramme(e, "Hostile", null));
            // Phase 8: procedures (organisation), workpapers (engagement) and the concurrent-auditor register (entity).
            yield return Op("GetProcedures", (app, b, e) => app.Workpapers.GetProcedures(b.OrganisationId));
            yield return Op("CreateProcedure", (app, b, e) => app.Workpapers.CreateProcedure(b.OrganisationId, Regtech.Tests.Workpapers.WorkWorld.Complete("HOSTILE")));
            yield return Op("AddConcurrentAuditStarter", (app, b, e) => app.Workpapers.AddConcurrentAuditStarter(b.OrganisationId));
            yield return Op("GetWorkpapers", (app, b, e) => app.Workpapers.GetWorkpapers(e));
            yield return Op("CreateWorkpaper", (app, b, e) => app.Workpapers.CreateWorkpaper(e, new Regtech.Application.Workpapers.WorkpaperCreateInput { ProcedureId = Guid.NewGuid() }));
            yield return Op("GetAuditorRegister", (app, b, e) => app.Workpapers.GetAuditorRegister(b.EntityId));
            yield return Op("AddAuditor", (app, b, e) => app.Workpapers.AddAuditor(b.EntityId, new Regtech.Application.Workpapers.AuditorInput { Name = "Hostile", Kind = Regtech.Domain.Workpapers.AuditorKind.ExternalFirm }));
            yield return Op("RecordConcurrentAuditPolicy", (app, b, e) => app.Workpapers.RecordConcurrentAuditPolicy(b.EntityId, new Regtech.Application.Workpapers.PolicyInput
            {
                PolicyReference = "HOSTILE", ApprovedOn = new DateTime(2026, 1, 1), TenureBreakMonths = 12
            }, null));
            yield return Op("GetAnalytics", (app, b, e) => app.Analytics.GetOverview(e));
            yield return Op("CreateAnalyticsImport", (app, b, e) => app.Analytics.CreateImport(e, new Regtech.Application.Analytics.ImportCreateInput { EvidenceFileId = Guid.NewGuid(), Dataset = Regtech.Domain.Analytics.DatasetType.BankStatement, Currency = "INR" }));
            yield return Op("SaveAnalyticsParameters", (app, b, e) => app.Analytics.SaveParameters(e, "JE-BALANCE", new Dictionary<string, string> { ["tolerance"] = "0" }, "HOSTILE"));
            yield return Op("RunAnalyticsRule", (app, b, e) => app.Analytics.RunRule(e, "JE-BALANCE"));
            yield return Op("GetFindings", (app, b, e) => app.Findings.GetOverview(e));
            yield return Op("CreateFinding", (app, b, e) => app.Findings.CreateFinding(e, new Regtech.Application.Findings.FindingInput { Title = "Hostile", Condition = "Hostile" }));
            yield return Op("CreateReport", (app, b, e) => app.Findings.CreateReport(e, Regtech.Domain.Findings.ReportTemplate.InternalAudit));
            yield return Op("ListRetainedFindings", (app, b, e) => app.Findings.ListRetainedApprovals(e));
            yield return Op("GetRemediationTracker", (app, b, e) => app.Findings.GetTracker(b.OrganisationId));
            yield return Op("CreateEngagementInOtherOrg",(app, b, e) => app.Engagements.CreateEngagement(new CreateEngagementRequest
            {
                OrganisationId = b.OrganisationId, RegulatedEntityId = b.EntityId, Reference = "X", Title = "X",
                AuditType = AuditType.Other, PeriodStart = new DateTime(2026, 1, 1), PeriodEnd = new DateTime(2026, 1, 2)
            }));
        }

        private static object[] Op(string name, Action<ReguAuditApplication, Tenant, Guid> action) => new object[] { name, action };

        [Theory]
        [MemberData(nameof(CrossTenantOperations))]
        public void Cross_tenant_operation_is_denied_and_recorded(string name, Action<ReguAuditApplication, Tenant, Guid> operation)
        {
            var (a, b, engagementB) = World.Value;

            foreach (var actor in new[] { a.OrgAdmin, a.Partner, a.Manager })
            {
                var deniedBefore = TestWorld.CountEvents(AuditActions.AccessDenied, actor);
                using (var app = TestWorld.As(actor))
                {
                    var ex = Assert.Throws<AccessDeniedException>(() => operation(app, b, engagementB));
                    Assert.Equal(AccessDeniedException.GenericMessage, ex.Message);
                }
                Assert.True(TestWorld.CountEvents(AuditActions.AccessDenied, actor) > deniedBefore,
                    name + ": denial by " + actor + " was not recorded");
            }
        }

        [Fact]
        public void Cross_tenant_risk_object_ids_are_denied_and_recorded()
        {
            var (a, b, engagementB) = World.Value;
            var rb = Regtech.Tests.Risk.RiskWorld.Create(b);
            var methodology = rb.ApprovedMethodology();
            var item = rb.Item(TestWorld.Unique("ISO"));
            var assessment = rb.SubmittedAssessment(item, 3, 3, 3);
            Guid control, risk, plan, programme;
            using (var app = TestWorld.As(b.Manager))
            {
                control = app.Risk.CreateControl(b.EntityId, new Regtech.Application.Risk.ControlInput
                {
                    Code = TestWorld.Unique("CTL"), Title = "Synthetic B control", ControlType = Regtech.Domain.Risk.ControlType.Preventive, Nature = Regtech.Domain.Risk.ControlNature.Manual
                });
                risk = app.Risk.AddRisk(item, new Regtech.Application.Risk.RiskEntryInput { Title = "Synthetic B risk" });
                plan = app.Risk.CreatePlan(b.EntityId, new Regtech.Application.Risk.PlanInput { Title = "Synthetic B plan", PeriodStart = new DateTime(2027, 4, 1), PeriodEnd = new DateTime(2028, 3, 31) });
                programme = app.Risk.CreateProgramme(engagementB, "Synthetic B programme", null);
            }

            var operations = new Action<ReguAuditApplication>[]
            {
                app => app.Risk.GetMethodology(methodology),
                app => app.Risk.CreateMethodology(a.EntityId, Regtech.Domain.Risk.MethodologyBasis.RbiIafDirections2026, "Hostile copy", copyFrom: methodology),
                app => app.Risk.DecideMethodology(methodology, false, null, null, "hostile", null),
                app => app.Risk.GetUniverseItem(item),
                app => app.Risk.StartAssessment(item),
                app => app.Risk.RecordCoverage(item, new Regtech.Application.Risk.CoverageInput { PeriodFrom = new DateTime(2025, 1, 1), PeriodTo = new DateTime(2025, 2, 1), CompletedOn = new DateTime(2025, 3, 1) }),
                app => app.Risk.GetAssessment(assessment),
                app => app.Risk.DecideAssessment(assessment, true, null, null),
                app => app.Risk.ProposeOverride(assessment, Regtech.Domain.Risk.OverallRating.Low, "hostile", null),
                app => app.Risk.ApproveControl(control, null),
                app => app.Risk.SetRiskManagementRating(risk, Regtech.Domain.Risk.RiskLevel.Low, "hostile", null),
                app => app.Risk.GetPlan(plan),
                app => app.Risk.GeneratePlan(plan, null),
                app => app.Risk.ApproveProgramme(programme, null),
                app => app.Risk.AddProgrammeStep(programme, new Regtech.Application.Risk.ProgrammeStepInput { Area = "X", Procedure = "X" })
            };
            foreach (var actor in new[] { a.OrgAdmin, a.Partner, a.Manager, a.Client })
            {
                foreach (var operation in operations)
                {
                    var before = TestWorld.CountEvents(AuditActions.AccessDenied, actor);
                    using (var app = TestWorld.As(actor))
                    {
                        var ex = Assert.Throws<AccessDeniedException>(() => operation(app));
                        Assert.Equal(AccessDeniedException.GenericMessage, ex.Message);
                    }
                    Assert.True(TestWorld.CountEvents(AuditActions.AccessDenied, actor) > before);
                }
            }
        }

        [Fact]
        public void Cross_tenant_workpaper_procedure_and_auditor_ids_are_denied_and_recorded()
        {
            var (a, b, _) = World.Value;
            var wb = Regtech.Tests.Workpapers.WorkWorld.Create(b);
            var procedure = wb.ApprovedProcedure();
            var workpaper = wb.Workpaper(procedure);
            var engagementA = TestWorld.CreateEngagement(a);
            Guid exception, auditor;
            using (var app = TestWorld.As(b.Auditor))
                exception = app.Workpapers.AddException(workpaper, new Regtech.Application.Workpapers.ExceptionInput { Description = "Synthetic B exception" });
            using (var app = TestWorld.As(b.Manager))
                auditor = app.Workpapers.AddAuditor(b.EntityId, new Regtech.Application.Workpapers.AuditorInput { Name = "Synthetic B firm", Kind = Regtech.Domain.Workpapers.AuditorKind.ExternalFirm });

            var operations = new Action<ReguAuditApplication>[]
            {
                app => app.Workpapers.GetProcedure(procedure),
                app => app.Workpapers.ApproveProcedure(procedure, null),
                app => app.Workpapers.RetireProcedure(procedure, null),
                app => app.Workpapers.NewProcedureVersion(procedure),
                app => app.Workpapers.CreateWorkpaper(engagementA, new Regtech.Application.Workpapers.WorkpaperCreateInput { ProcedureId = procedure }),
                app => app.Workpapers.GetWorkpaper(workpaper),
                app => app.Workpapers.SaveNarrative(workpaper, "hostile", null),
                app => app.Workpapers.DrawSample(workpaper, 1, 1, null),
                app => app.Workpapers.AddSampleItem(workpaper, "hostile"),
                app => app.Workpapers.AddException(workpaper, new Regtech.Application.Workpapers.ExceptionInput { Description = "hostile" }),
                app => app.Workpapers.DisposeException(workpaper, exception, new Regtech.Application.Workpapers.DispositionInput { Disposition = Regtech.Domain.Workpapers.ExceptionDisposition.NotAnException, Note = "hostile" }),
                app => app.Workpapers.RecordPhysicalVerification(workpaper, new Regtech.Application.Workpapers.PhysicalVerificationInput { PerformedOn = DateTime.UtcNow.Date, Place = "hostile" }),
                app => app.Workpapers.SubmitWorkpaper(workpaper, null),
                app => app.Workpapers.RaiseReviewNote(workpaper, "hostile"),
                app => app.Workpapers.SignOffWorkpaper(workpaper, null),
                app => app.Workpapers.UpdateAuditor(auditor, new Regtech.Application.Workpapers.AuditorInput { Name = "hostile", Kind = Regtech.Domain.Workpapers.AuditorKind.ExternalFirm }, null),
                app => app.Workpapers.AddAssignment(auditor, new Regtech.Application.Workpapers.AssignmentInput { BusinessUnitId = b.BranchA, StartDate = new DateTime(2026, 1, 1) })
            };
            foreach (var actor in new[] { a.OrgAdmin, a.Partner, a.Manager, a.Client })
            {
                foreach (var operation in operations)
                {
                    var before = TestWorld.CountEvents(AuditActions.AccessDenied, actor);
                    using (var app = TestWorld.As(actor))
                    {
                        var ex = Assert.Throws<AccessDeniedException>(() => operation(app));
                        Assert.Equal(AccessDeniedException.GenericMessage, ex.Message);
                    }
                    Assert.True(TestWorld.CountEvents(AuditActions.AccessDenied, actor) > before);
                }
            }
        }

        [Fact]
        public void Cross_tenant_analytics_import_run_exception_and_sample_ids_are_denied_and_recorded()
        {
            var (a, b, _) = World.Value;
            var wb = Regtech.Tests.Analytics.AnalyticsWorld.Create(b);
            var fileB = wb.UploadFixture("purchase_invoices_planted.csv");
            var importB = wb.Import(fileB, Regtech.Domain.Analytics.DatasetType.PurchaseInvoices);
            var runB = wb.Run("INV-DUPLICATE");
            var exceptionB = wb.GetRun(runB).Exceptions[0];
            Guid sampleB;
            using (var app = TestWorld.As(b.Auditor))
                sampleB = app.Analytics.DrawSample(importB, new Regtech.Application.Analytics.SampleInput { Method = Regtech.Domain.Analytics.PopulationSamplingMethod.Random, RandomSize = 1, Seed = 1, Rationale = "Synthetic B" });
            var engagementA = TestWorld.CreateEngagement(a);

            var operations = new Action<ReguAuditApplication>[]
            {
                app => app.Analytics.GetImport(importB),
                app => app.Analytics.ConfigureImport(importB, new Regtech.Application.Analytics.ImportConfigInput { Currency = "INR" }, null),
                app => app.Analytics.ValidateImport(importB, null),
                app => app.Analytics.SetControlTotals(importB, new Regtech.Application.Analytics.ControlTotalsInput { CompletenessNote = "hostile" }, null),
                app => app.Analytics.AcceptImport(importB, null),
                app => app.Analytics.WithdrawImport(importB, "hostile", null),
                app => app.Analytics.GetRun(runB),
                app => app.Analytics.DisposeException(exceptionB.Id, Regtech.Domain.Analytics.AnalyticsDisposition.FalsePositive, "hostile", null, null),
                app => app.Analytics.DrawSample(importB, new Regtech.Application.Analytics.SampleInput { Method = Regtech.Domain.Analytics.PopulationSamplingMethod.Random, RandomSize = 1, Seed = 1, Rationale = "hostile" }),
                app => app.Analytics.GetSample(sampleB),
                app => app.Analytics.ComputeTriage(importB),
                // Tenant B's evidence file cannot be imported into tenant A's engagement.
                app => app.Analytics.CreateImport(engagementA, new Regtech.Application.Analytics.ImportCreateInput { EvidenceFileId = fileB, Dataset = Regtech.Domain.Analytics.DatasetType.PurchaseInvoices, Currency = "INR" })
            };
            foreach (var actor in new[] { a.OrgAdmin, a.Partner, a.Manager, a.Client })
            {
                foreach (var operation in operations)
                {
                    var before = TestWorld.CountEvents(AuditActions.AccessDenied, actor);
                    using (var app = TestWorld.As(actor))
                    {
                        var ex = Assert.Throws<AccessDeniedException>(() => operation(app));
                        Assert.Equal(AccessDeniedException.GenericMessage, ex.Message);
                    }
                    Assert.True(TestWorld.CountEvents(AuditActions.AccessDenied, actor) > before);
                }
            }
        }

        [Fact]
        public void Cross_tenant_finding_report_action_and_approval_ids_are_denied_and_recorded()
        {
            var (a, b, _) = World.Value;
            var wb = Regtech.Tests.Findings.FindingWorld.Create(b);
            var draftB = wb.Draft();
            var issuedB = wb.Issued();
            Guid actionB, reportB, noteFindingB = wb.Submitted(), noteB;
            using (var app = TestWorld.As(b.Client))
                actionB = app.Findings.AddAction(issuedB, new Regtech.Application.Findings.ActionInput { Description = "Synthetic action B" });
            using (var app = TestWorld.As(b.Manager)) reportB = app.Findings.CreateReport(wb.Engagement, Regtech.Domain.Findings.ReportTemplate.InternalAudit);
            using (var app = TestWorld.As(b.ReviewerManager)) noteB = app.Findings.RaiseReviewNote(noteFindingB, "Synthetic note B");
            var engagementA = TestWorld.CreateEngagement(a);
            Guid findingA;
            using (var app = TestWorld.As(a.Manager)) findingA = app.Findings.CreateFinding(engagementA, Regtech.Tests.Findings.FindingWorld.Input());

            var operations = new Action<ReguAuditApplication>[]
            {
                app => app.Findings.GetFinding(draftB),
                app => app.Findings.GetFinding(issuedB),
                app => app.Findings.UpdateFinding(draftB, Regtech.Tests.Findings.FindingWorld.Input(), null),
                app => app.Findings.AddLink(draftB, Regtech.Domain.Findings.FindingLinkKind.EvidenceFile, wb.File),
                app => app.Findings.AddClause(draftB, wb.Clause),
                app => app.Findings.SubmitFinding(draftB, null),
                app => app.Findings.WithdrawFinding(draftB, "hostile", null),
                app => app.Findings.RaiseReviewNote(noteFindingB, "hostile"),
                app => app.Findings.ClearReviewNote(noteFindingB, noteB),
                app => app.Findings.ApproveFinding(noteFindingB, null),
                app => app.Findings.RecordResponse(issuedB, new Regtech.Application.Findings.ResponseInput { Stance = Regtech.Domain.Findings.ResponseStance.Agreed, Text = "hostile", ReceivedFrom = "hostile" }, null),
                app => app.Findings.AddAction(issuedB, new Regtech.Application.Findings.ActionInput { Description = "hostile" }),
                app => app.Findings.UpdateAction(actionB, new Regtech.Application.Findings.ActionInput { Description = "hostile" }, null, null),
                app => app.Findings.VerifyAction(actionB, "hostile", null, null),
                app => app.Findings.AcceptRisk(actionB, "hostile", null, null),
                app => app.Findings.CloseFinding(issuedB, "hostile", null),
                app => app.Findings.GetReport(reportB),
                app => app.Findings.GenerateReport(reportB, null),
                app => app.Findings.SignReport(reportB, "hostile", true, null),
                // Tenant B's evidence file cannot be linked to tenant A's finding.
                app => app.Findings.AddLink(findingA, Regtech.Domain.Findings.FindingLinkKind.EvidenceFile, wb.File)
            };
            foreach (var actor in new[] { a.OrgAdmin, a.Partner, a.Manager, a.Client })
            {
                foreach (var operation in operations)
                {
                    if (actor != a.Manager && operation == operations[operations.Length - 1]) continue;      // only tenant A's writer can reach findingA
                    var before = TestWorld.CountEvents(AuditActions.AccessDenied, actor);
                    using (var app = TestWorld.As(actor))
                    {
                        var ex = Assert.Throws<AccessDeniedException>(() => operation(app));
                        Assert.Equal(AccessDeniedException.GenericMessage, ex.Message);
                    }
                    Assert.True(TestWorld.CountEvents(AuditActions.AccessDenied, actor) > before);
                }
            }
            // Tenant A's client sees none of tenant B's issued findings.
            using (var app = TestWorld.As(a.Client)) Assert.DoesNotContain(app.Findings.ListMine(), m => m.Id == issuedB);
            using (var app = TestWorld.As(a.Partner)) Assert.DoesNotContain(app.Findings.ListTrackerOrganisations(), o => o.Value == b.OrganisationId.ToString());
        }

        [Fact]
        public void Cross_tenant_evidence_request_and_file_ids_are_denied_and_recorded()
        {
            var (a, b, engagementB) = World.Value;
            Guid requestB, fileB;
            using (var app = TestWorld.As(b.Manager))
            {
                requestB = app.Evidence.CreateRequest(engagementB, new Regtech.Application.Evidence.EvidenceRequestInput
                {
                    Category = "Cash", Title = "Synthetic tenant B request", AssignedClientUserId = b.Client
                });
                app.Evidence.SendRequest(requestB);
            }
            using (var app = TestWorld.As(b.Client, new Regtech.Tests.Evidence.FakeScanner()))
            {
                fileB = app.Evidence.Upload(new Regtech.Application.Evidence.EvidenceUpload
                {
                    RequestId = requestB, FileName = "b.csv", Content = new System.IO.MemoryStream(Regtech.Tests.Evidence.SampleFiles.Csv())
                }).FileId;
            }

            var operations = new Action<ReguAuditApplication>[]
            {
                app => app.Evidence.GetRequest(requestB),
                app => app.Evidence.OpenDownload(fileB),
                app => app.Evidence.Upload(new Regtech.Application.Evidence.EvidenceUpload
                {
                    RequestId = requestB, FileName = "x.csv", Content = new System.IO.MemoryStream(Regtech.Tests.Evidence.SampleFiles.Csv())
                }),
                app => app.Evidence.UpdateRequest(requestB, new Regtech.Application.Evidence.EvidenceRequestInput { Category = "X", Title = "X" }, null),
                app => app.Evidence.SendRequest(requestB),
                app => app.Evidence.MarkNotApplicable(requestB, "hostile"),
                app => app.Evidence.ReopenRequest(requestB, "hostile"),
                app => app.Evidence.DecideRequest(requestB, Regtech.Application.Evidence.EvidenceRequestDecision.Reject, "hostile", null),
                app => app.Evidence.ReviewFile(fileB, false, "hostile"),
                app => app.Evidence.Reprocess(fileB)
            };
            foreach (var actor in new[] { a.OrgAdmin, a.Partner, a.Manager, a.Client })
            {
                foreach (var operation in operations)
                {
                    var before = TestWorld.CountEvents(AuditActions.AccessDenied, actor);
                    using (var app = TestWorld.As(actor))
                    {
                        var ex = Assert.Throws<AccessDeniedException>(() => operation(app));
                        Assert.Equal(AccessDeniedException.GenericMessage, ex.Message);
                    }
                    Assert.True(TestWorld.CountEvents(AuditActions.AccessDenied, actor) > before);
                }
                using (var app = TestWorld.As(actor))
                {
                    Assert.DoesNotContain(app.Evidence.GetMyRequests(), r => r.Id == requestB);
                }
            }
        }

        [Fact]
        public void Nonexistent_and_foreign_engagement_give_identical_errors()
        {
            var (a, _, engagementB) = World.Value;
            using (var app = TestWorld.As(a.Partner))
            {
                var foreign = Assert.Throws<AccessDeniedException>(() => app.Engagements.GetEngagement(engagementB));
                var missing = Assert.Throws<AccessDeniedException>(() => app.Engagements.GetEngagement(Guid.NewGuid()));
                Assert.Equal(missing.Message, foreign.Message);
            }
        }

        [Fact]
        public void Engagement_in_own_tenant_cannot_use_other_tenants_entity_or_units()
        {
            var (a, b, _) = World.Value;
            using (var app = TestWorld.As(a.Manager))
            {
                Assert.Throws<AccessDeniedException>(() => app.Engagements.CreateEngagement(new CreateEngagementRequest
                {
                    OrganisationId = a.OrganisationId, RegulatedEntityId = b.EntityId, Reference = TestWorld.Unique("X"),
                    Title = "X", AuditType = AuditType.Other, PeriodStart = new DateTime(2026, 1, 1), PeriodEnd = new DateTime(2026, 1, 2)
                }));
            }

            var engagementA = TestWorld.CreateEngagement(a);
            using (var app = TestWorld.As(a.Manager))
            {
                Assert.Throws<ValidationFailedException>(() => app.Engagements.SetScope(engagementA, new[] { b.BranchA }));
            }
        }

        [Fact]
        public void Lists_never_include_other_tenants_rows()
        {
            var (a, b, engagementB) = World.Value;
            using (var app = TestWorld.As(a.Partner))
            {
                Assert.DoesNotContain(app.Engagements.ListEngagements(a.OrganisationId), e => e.Id == engagementB);
                Assert.DoesNotContain(app.Organisations.ListEntities(a.OrganisationId), e => e.Id == b.EntityId);
                Assert.DoesNotContain(app.Organisations.GetMyOrganisations(), o => o.OrganisationId == b.OrganisationId);
            }
        }

        [Fact]
        public void Platform_administrator_cannot_read_tenant_engagement_data()
        {
            var (_, b, engagementB) = World.Value;
            using (var app = TestWorld.As(b.PlatformAdmin))
            {
                Assert.Throws<AccessDeniedException>(() => app.Engagements.GetEngagement(engagementB));
                Assert.Throws<AccessDeniedException>(() => app.Engagements.ListEngagements(b.OrganisationId));
                Assert.Throws<AccessDeniedException>(() => app.Organisations.ListEntities(b.OrganisationId));
            }
        }

        [Fact]
        public void Anonymous_caller_is_denied()
        {
            var (_, b, engagementB) = World.Value;
            using (var app = TestWorld.As(null))
            {
                Assert.Throws<AccessDeniedException>(() => app.Engagements.GetEngagement(engagementB));
                Assert.Throws<AccessDeniedException>(() => app.Organisations.GetMyOrganisations());
                Assert.Throws<AccessDeniedException>(() => app.Platform.ListOrganisations());
            }
        }

        [Fact]
        public void Deactivated_member_loses_access_immediately()
        {
            var t = TestWorld.CreateTenant();
            var engagement = TestWorld.CreateEngagement(t);

            Guid managerMemberId;
            using (var admin = TestWorld.As(t.OrgAdmin))
            {
                managerMemberId = admin.Organisations.ListMembers(t.OrganisationId).Find(m => m.UserId == t.Manager).MemberId;
                admin.Organisations.UpdateMember(managerMemberId, OrganisationRole.AuditManager, isActive: false);
            }

            using (var app = TestWorld.As(t.Manager))
            {
                Assert.Throws<AccessDeniedException>(() => app.Engagements.GetEngagement(engagement));
            }
        }
    }

    internal static class ListExtensions
    {
        public static T Find<T>(this IReadOnlyList<T> list, Predicate<T> match)
        {
            foreach (var item in list) if (match(item)) return item;
            return default(T);
        }
    }
}
