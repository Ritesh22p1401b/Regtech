using System;
using System.Linq;
using Regtech.Application;
using Regtech.Application.Common;
using Regtech.Domain.Auditing;
using Regtech.Domain.Engagements;
using Regtech.Domain.Organisations;
using Regtech.Tests.Persistence;
using Xunit;

namespace Regtech.Tests.Scenarios
{
    [Collection(DatabaseCollection.Name)]
    public class EngagementWorkflowTests
    {
        private static byte[] RowVersion(string userId, Guid engagementId)
        {
            using (var app = TestWorld.As(userId)) return app.Engagements.GetEngagement(engagementId).RowVersion;
        }

        private static void Move(string userId, Guid engagementId, EngagementStatus target, string reason = null)
        {
            var rv = RowVersion(userId, engagementId);
            using (var app = TestWorld.As(userId)) app.Engagements.ChangeStatus(engagementId, target, rv, reason);
        }

        private static Guid PlannableEngagement(Tenant t)
        {
            var id = TestWorld.CreateEngagement(t);
            using (var app = TestWorld.As(t.Manager))
            {
                app.Engagements.SetScope(id, new[] { t.BranchA, t.BranchB });
                app.Engagements.AddTeamMember(id, t.ReviewerManager, EngagementRole.Reviewer);
                app.Engagements.AddTeamMember(id, t.Auditor, EngagementRole.Auditor);
            }
            return id;
        }

        [Fact]
        public void Workflow_rules_are_pure_and_terminal_states_are_final()
        {
            Assert.True(EngagementWorkflow.IsAllowed(EngagementStatus.Draft, EngagementStatus.Planned));
            Assert.False(EngagementWorkflow.IsAllowed(EngagementStatus.Draft, EngagementStatus.Closed));
            Assert.False(EngagementWorkflow.IsAllowed(EngagementStatus.InProgress, EngagementStatus.Closed));
            Assert.Empty(EngagementWorkflow.NextStatuses(EngagementStatus.Closed));
            Assert.Empty(EngagementWorkflow.NextStatuses(EngagementStatus.Cancelled));
        }

        [Fact]
        public void Full_lifecycle_with_segregation_of_duties()
        {
            var t = TestWorld.CreateTenant();
            var id = PlannableEngagement(t);

            Move(t.Manager, id, EngagementStatus.Planned);
            Move(t.Manager, id, EngagementStatus.InProgress);
            Move(t.Manager, id, EngagementStatus.InReview);

            // The Lead cannot close their own engagement.
            Assert.Throws<AccessDeniedException>(() => Move(t.Manager, id, EngagementStatus.Closed));
            // An auditor on the team cannot close it either.
            Assert.Throws<AccessDeniedException>(() => Move(t.Auditor, id, EngagementStatus.Closed));

            Move(t.ReviewerManager, id, EngagementStatus.Closed);

            using (var app = TestWorld.As(t.Manager))
            {
                var detail = app.Engagements.GetEngagement(id);
                Assert.Equal(EngagementStatus.Closed, detail.Status);
                Assert.False(detail.CanEdit);
                Assert.Empty(detail.AllowedTransitions);
                // Closed engagements are read-only.
                Assert.Throws<ValidationFailedException>(() => app.Engagements.SetScope(id, new[] { t.BranchA }));

                var statusEvents = app.Engagements.GetHistory(id).Count(h => h.Action == AuditActions.EngagementStatusChanged);
                Assert.Equal(4, statusEvents);
            }
        }

        [Fact]
        public void Planning_requires_objectives_scope_units_lead_and_reviewer()
        {
            var t = TestWorld.CreateTenant();
            var id = TestWorld.CreateEngagement(t);

            var ex = Assert.Throws<ValidationFailedException>(() => Move(t.Manager, id, EngagementStatus.Planned));
            Assert.Contains(ex.Errors, e => e.Contains("business unit"));
            Assert.Contains(ex.Errors, e => e.Contains("Reviewer"));
        }

        [Fact]
        public void Lead_and_reviewer_must_be_different_people()
        {
            var t = TestWorld.CreateTenant();
            var id = TestWorld.CreateEngagement(t);
            using (var app = TestWorld.As(t.Manager))
            {
                Assert.Throws<ValidationFailedException>(() => app.Engagements.AddTeamMember(id, t.Manager, EngagementRole.Reviewer));
            }
        }

        [Fact]
        public void Role_eligibility_is_enforced()
        {
            var t = TestWorld.CreateTenant();
            var id = TestWorld.CreateEngagement(t);
            using (var app = TestWorld.As(t.Manager))
            {
                Assert.Throws<ValidationFailedException>(() => app.Engagements.AddTeamMember(id, t.Auditor, EngagementRole.Reviewer));
                Assert.Throws<ValidationFailedException>(() => app.Engagements.AddTeamMember(id, t.Client, EngagementRole.ReadOnly));
            }
        }

        [Fact]
        public void Only_creators_may_create_and_non_team_members_cannot_see()
        {
            var t = TestWorld.CreateTenant();
            using (var app = TestWorld.As(t.Auditor))
            {
                Assert.Throws<AccessDeniedException>(() => app.Engagements.CreateEngagement(new CreateEngagementRequest
                {
                    OrganisationId = t.OrganisationId, RegulatedEntityId = t.EntityId, Reference = "X", Title = "X",
                    AuditType = AuditType.RiskBasedInternalAudit, PeriodStart = new DateTime(2026, 4, 1), PeriodEnd = new DateTime(2027, 3, 31)
                }));
            }

            var id = TestWorld.CreateEngagement(t);
            using (var app = TestWorld.As(t.OutsideAuditor))
            {
                Assert.Throws<AccessDeniedException>(() => app.Engagements.GetEngagement(id));
                Assert.DoesNotContain(app.Engagements.ListEngagements(t.OrganisationId), e => e.Id == id);
            }
            using (var app = TestWorld.As(t.Client))
            {
                Assert.Throws<AccessDeniedException>(() => app.Engagements.ListEngagements(t.OrganisationId));
            }
            using (var app = TestWorld.As(t.Partner))
            {
                Assert.Contains(app.Engagements.ListEngagements(t.OrganisationId), e => e.Id == id);
            }
        }

        [Fact]
        public void Team_auditor_can_view_but_not_edit()
        {
            var t = TestWorld.CreateTenant();
            var id = PlannableEngagement(t);
            using (var app = TestWorld.As(t.Auditor))
            {
                var detail = app.Engagements.GetEngagement(id);
                Assert.False(detail.CanEdit);
                Assert.Throws<AccessDeniedException>(() => app.Engagements.SetScope(id, new[] { t.BranchA }));
            }
        }

        [Fact]
        public void Stale_row_version_is_a_concurrency_conflict()
        {
            var t = TestWorld.CreateTenant();
            var id = TestWorld.CreateEngagement(t);
            var stale = RowVersion(t.Manager, id);

            using (var app = TestWorld.As(t.Manager))
            {
                app.Engagements.UpdateEngagement(Update(id, stale, "First edit"));
            }
            using (var app = TestWorld.As(t.Manager))
            {
                Assert.Throws<ConcurrencyConflictException>(() => app.Engagements.UpdateEngagement(Update(id, stale, "Second edit")));
                Assert.Equal("First edit", app.Engagements.GetEngagement(id).Title);
            }
        }

        [Fact]
        public void Validation_rejects_bad_period_and_duplicate_reference()
        {
            var t = TestWorld.CreateTenant();
            var reference = TestWorld.Unique("DUP");
            TestWorld.CreateEngagement(t, reference);
            Assert.Throws<ValidationFailedException>(() => TestWorld.CreateEngagement(t, reference));

            var id = TestWorld.CreateEngagement(t);
            var request = Update(id, RowVersion(t.Manager, id), "Backwards");
            request.PeriodStart = new DateTime(2026, 9, 30);
            request.PeriodEnd = new DateTime(2026, 7, 1);
            using (var app = TestWorld.As(t.Manager))
            {
                Assert.Throws<ValidationFailedException>(() => app.Engagements.UpdateEngagement(request));
            }
        }

        [Fact]
        public void Cancel_requires_partner_and_reason()
        {
            var t = TestWorld.CreateTenant();
            var id = TestWorld.CreateEngagement(t);
            Assert.Throws<AccessDeniedException>(() => Move(t.Manager, id, EngagementStatus.Cancelled, "No longer required"));
            Assert.Throws<ValidationFailedException>(() => Move(t.Partner, id, EngagementStatus.Cancelled));
            Move(t.Partner, id, EngagementStatus.Cancelled, "Client withdrew the mandate");
        }

        [Fact]
        public void Every_successful_write_produces_an_audit_event()
        {
            var t = TestWorld.CreateTenant();
            var id = TestWorld.CreateEngagement(t);
            var before = TestWorld.CountEventsFor("Engagement", id);
            Assert.Equal(2, before); // created + creator added as Lead

            using (var app = TestWorld.As(t.Manager))
            {
                app.Engagements.UpdateEngagement(Update(id, app.Engagements.GetEngagement(id).RowVersion, "Renamed"));
            }
            using (var app = TestWorld.As(t.Manager)) app.Engagements.SetScope(id, new[] { t.BranchA });
            Guid teamId;
            using (var app = TestWorld.As(t.Manager)) teamId = app.Engagements.AddTeamMember(id, t.Auditor, EngagementRole.Auditor);
            using (var app = TestWorld.As(t.Manager)) app.Engagements.RemoveTeamMember(id, teamId);

            Assert.Equal(before + 4, TestWorld.CountEventsFor("Engagement", id));

            // Organisation-level writes recorded too.
            Assert.True(TestWorld.CountEventsFor("RegulatedEntity", t.EntityId) >= 1);
            Assert.True(TestWorld.CountEventsFor("BusinessUnit", t.BranchA) >= 1);
            Assert.True(TestWorld.CountEventsFor("Organisation", t.OrganisationId) >= 1);
        }

        [Fact]
        public void Organisation_must_keep_an_administrator()
        {
            var t = TestWorld.CreateTenant();
            using (var app = TestWorld.As(t.OrgAdmin))
            {
                var self = app.Organisations.ListMembers(t.OrganisationId).Single(m => m.UserId == t.OrgAdmin);
                Assert.Throws<ValidationFailedException>(() => app.Organisations.UpdateMember(self.MemberId, OrganisationRole.Auditor, true));
            }
        }

        private static UpdateEngagementRequest Update(Guid id, byte[] rowVersion, string title) => new UpdateEngagementRequest
        {
            EngagementId = id,
            RowVersion = rowVersion,
            Title = title,
            AuditType = AuditType.ConcurrentAudit,
            PeriodStart = new DateTime(2026, 7, 1),
            PeriodEnd = new DateTime(2026, 9, 30),
            Objectives = "Examine transactions soon after they occur.",
            Scope = "Cash, advances and KYC at the listed branches."
        };
    }
}
