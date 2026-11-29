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
            yield return Op("CreateEngagementInOtherOrg", (app, b, e) => app.Engagements.CreateEngagement(new CreateEngagementRequest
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
