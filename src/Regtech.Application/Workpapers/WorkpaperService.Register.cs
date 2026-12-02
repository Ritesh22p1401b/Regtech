using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Globalization;
using System.Linq;
using Regtech.Application.Common;
using Regtech.Domain.Auditing;
using Regtech.Domain.Entities;
using Regtech.Domain.Organisations;
using Regtech.Domain.Workpapers;

namespace Regtech.Application.Workpapers
{
    /// <summary>The concurrent-auditor register of a regulated entity and the para 14, 15 and 18 rules.</summary>
    public sealed partial class WorkpaperService
    {
        private (RegulatedEntity Entity, OrganisationMember Member) EntityScope(Guid entityId, string operation, OrganisationRole requires = OrganisationRole.None,
            string entityType = "RegulatedEntity", object key = null)
        {
            var entity = Db.RegulatedEntities.AsNoTracking().SingleOrDefault(e => e.Id == entityId);
            if (entity == null) throw Access.Deny(null, entityType, key ?? entityId, operation + ": not found");
            var member = Member(entity.OrganisationId, entityType, key ?? entityId, operation, requires);
            return (entity, member);
        }

        /// <summary>Entities whose register the user may open.</summary>
        public IReadOnlyList<WorkOption> ListEntities()
        {
            var orgIds = ListOrganisations().Select(o => o.Id).ToList();
            return Db.RegulatedEntities.AsNoTracking().Where(e => orgIds.Contains(e.OrganisationId) && e.IsActive).OrderBy(e => e.LegalName)
                .Select(e => new WorkOption { Id = e.Id, Text = e.LegalName }).ToList();
        }

        public AuditorRegister GetAuditorRegister(Guid entityId, DateTime? asOf = null)
        {
            var (entity, member) = EntityScope(entityId, "GetAuditorRegister");
            var date = (asOf ?? Today).Date;
            var policy = Db.ConcurrentAuditPolicies.AsNoTracking().SingleOrDefault(p => p.RegulatedEntityId == entityId);
            var auditors = Db.ConcurrentAuditors.AsNoTracking().Where(a => a.RegulatedEntityId == entityId).OrderBy(a => a.Name).ToList();
            var ids = auditors.Select(a => a.Id).ToList();
            var assignments = Db.AuditorAssignments.AsNoTracking().Where(x => ids.Contains(x.AuditorId)).ToList();
            var units = Db.BusinessUnits.AsNoTracking().Where(u => u.RegulatedEntityId == entityId).ToDictionary(u => u.Id, u => u.Code + " " + u.Name);
            var names = Names(new[] { policy?.UpdatedByUserId });
            var views = auditors.Select(a =>
            {
                var mine = assignments.Where(x => x.AuditorId == a.Id).OrderBy(x => x.StartDate).ToList();
                var results = ConcurrentAuditRules.Evaluate(entity.Category, a, mine, policy, date);
                return new AuditorView
                {
                    // Data minimisation: only register editors see the date of birth; others see the rule results.
                    Id = a.Id, Name = a.Name, Kind = a.Kind, DateOfBirth = member.Roles.HasAny(RegisterEditors) ? a.DateOfBirth : null, PartnerIsBankDirector = a.PartnerIsBankDirector, Note = a.Note, IsActive = a.IsActive,
                    HomeUnit = a.HomeBusinessUnitId != null && units.TryGetValue(a.HomeBusinessUnitId.Value, out var hu) ? hu : null,
                    Assignments = mine.Select(x => new AssignmentView
                    {
                        Id = x.Id, Unit = units.TryGetValue(x.BusinessUnitId, out var u) ? u : null, StartDate = x.StartDate, EndDate = x.EndDate, Note = x.Note
                    }).ToList(),
                    Results = results.ToList(),
                    Violations = results.Count(r => r.Severity == RuleSeverity.Violation),
                    RowVersion = a.RowVersion
                };
            }).ToList();
            return new AuditorRegister
            {
                EntityId = entity.Id, EntityName = entity.LegalName, Category = entity.Category, RulesApply = ConcurrentAuditRules.Applies(entity.Category),
                RulesSource = ConcurrentAuditRules.Source, AsOf = date,
                Policy = policy == null ? null : new PolicyInput { PolicyReference = policy.PolicyReference, ApprovedOn = policy.ApprovedOn, TenureBreakMonths = policy.TenureBreakMonths, Note = policy.Note },
                PolicyUpdatedBy = policy == null ? null : Name(names, policy.UpdatedByUserId), PolicyRowVersion = policy?.RowVersion,
                CanEdit = member.Roles.HasAny(RegisterEditors), CanRecordPolicy = member.Roles.HasAny(PolicyRecorders),
                Auditors = views, Units = units.OrderBy(u => u.Value).Select(u => new WorkOption { Id = u.Key, Text = u.Value }).ToList(),
                Violations = views.Sum(v => v.Violations)
            };
        }

        public void RecordConcurrentAuditPolicy(Guid entityId, PolicyInput input, byte[] rowVersion)
        {
            var (entity, _) = EntityScope(entityId, "RecordConcurrentAuditPolicy", PolicyRecorders);
            var reference = Validation.Clean(input.PolicyReference);
            new Validation()
                .Required(reference, "Board / ACB policy reference", ConcurrentAuditPolicy.ReferenceMaxLength)
                .Optional(Validation.Clean(input.Note), "Note", ConcurrentAuditPolicy.NoteMaxLength)
                .Check(input.ApprovedOn.Date <= Today, "The approval date cannot be in the future.")
                .Check(input.TenureBreakMonths >= 1 && input.TenureBreakMonths <= 120, "The break that ends continuous tenure must be 1–120 months (from the bank's policy).")
                .ThrowIfInvalid();
            var policy = Db.ConcurrentAuditPolicies.SingleOrDefault(p => p.RegulatedEntityId == entityId);
            var isNew = policy == null;
            if (isNew)
            {
                policy = new ConcurrentAuditPolicy { Id = Guid.NewGuid(), OrganisationId = entity.OrganisationId, RegulatedEntityId = entityId };
                Db.ConcurrentAuditPolicies.Add(policy);
            }
            else SetRowVersion(Db, policy, rowVersion);
            policy.PolicyReference = reference;
            policy.ApprovedOn = input.ApprovedOn.Date;
            policy.TenureBreakMonths = input.TenureBreakMonths;
            policy.Note = Validation.Clean(input.Note);
            policy.UpdatedUtc = DateTime.UtcNow;
            policy.UpdatedByUserId = Access.CurrentUserId;
            InTransaction(() =>
            {
                Db.SaveChanges();
                Audit(AuditActions.ConcurrentAuditPolicyRecorded, entity.OrganisationId, "ConcurrentAuditPolicy", policy.Id,
                    "Entity=" + entityId + "; Reference=" + reference + "; BreakMonths=" + input.TenureBreakMonths + (isNew ? "; New" : ""));
            }, "The policy was changed by someone else. Reload and try again.");
        }

        private void ValidateAuditor(Guid entityId, AuditorInput input)
        {
            var home = input.HomeBusinessUnitId;
            new Validation()
                .Required(Validation.Clean(input.Name), "Name", ConcurrentAuditor.NameMaxLength)
                .Optional(Validation.Clean(input.Note), "Note", ConcurrentAuditor.NoteMaxLength)
                .Defined(input.Kind, "Kind")
                .Check(input.Kind == AuditorKind.ExternalFirm || !input.PartnerIsBankDirector, "The director declaration applies to external firms only.")
                .Check(input.Kind == AuditorKind.BankStaff || home == null, "A home unit applies to bank staff only.")
                .Check(input.Kind == AuditorKind.RetiredBankStaff || input.DateOfBirth == null, "Date of birth is recorded for retired staff only (data minimisation).")
                .Check(input.DateOfBirth == null || (input.DateOfBirth.Value.Date < Today && input.DateOfBirth.Value.Year > 1900), "The date of birth is not valid.")
                .Check(home == null || Db.BusinessUnits.Any(u => u.Id == home && u.RegulatedEntityId == entityId), "The home unit must belong to this entity.")
                .ThrowIfInvalid();
        }

        public Guid AddAuditor(Guid entityId, AuditorInput input)
        {
            var (entity, _) = EntityScope(entityId, "AddAuditor", RegisterEditors);
            ValidateAuditor(entityId, input);
            var a = new ConcurrentAuditor
            {
                Id = Guid.NewGuid(), OrganisationId = entity.OrganisationId, RegulatedEntityId = entityId, Name = Validation.Clean(input.Name), Kind = input.Kind,
                DateOfBirth = input.DateOfBirth?.Date, HomeBusinessUnitId = input.HomeBusinessUnitId, PartnerIsBankDirector = input.PartnerIsBankDirector,
                Note = Validation.Clean(input.Note), IsActive = input.IsActive, CreatedUtc = DateTime.UtcNow, CreatedByUserId = Access.CurrentUserId
            };
            return InTransaction(() =>
            {
                Db.ConcurrentAuditors.Add(a);
                Db.SaveChanges();
                Audit(AuditActions.ConcurrentAuditorSaved, entity.OrganisationId, "ConcurrentAuditor", a.Id, "Entity=" + entityId + "; Kind=" + a.Kind + "; New");
                return a.Id;
            });
        }

        private ConcurrentAuditor LoadAuditor(Guid auditorId, string operation, out RegulatedEntity entity)
        {
            var a = Db.ConcurrentAuditors.SingleOrDefault(x => x.Id == auditorId);
            if (a == null) throw Access.Deny(null, "ConcurrentAuditor", auditorId, operation + ": not found");
            entity = EntityScope(a.RegulatedEntityId, operation, RegisterEditors, "ConcurrentAuditor", auditorId).Entity;
            return a;
        }

        public void UpdateAuditor(Guid auditorId, AuditorInput input, byte[] rowVersion)
        {
            var a = LoadAuditor(auditorId, "UpdateAuditor", out var entity);
            ValidateAuditor(a.RegulatedEntityId, input);
            SetRowVersion(Db, a, rowVersion);
            a.Name = Validation.Clean(input.Name); a.Kind = input.Kind; a.DateOfBirth = input.DateOfBirth?.Date; a.HomeBusinessUnitId = input.HomeBusinessUnitId;
            a.PartnerIsBankDirector = input.PartnerIsBankDirector; a.Note = Validation.Clean(input.Note); a.IsActive = input.IsActive;
            a.UpdatedUtc = DateTime.UtcNow; a.UpdatedByUserId = Access.CurrentUserId;
            InTransaction(() =>
            {
                Db.SaveChanges();
                Audit(AuditActions.ConcurrentAuditorSaved, entity.OrganisationId, "ConcurrentAuditor", a.Id, "Kind=" + a.Kind + "; Active=" + a.IsActive);
            }, "This auditor was changed by someone else. Reload and try again.");
        }

        /// <summary>Records an assignment. Rule breaches are reported on the register, not blocked, so historic data can be entered.</summary>
        public Guid AddAssignment(Guid auditorId, AssignmentInput input)
        {
            var a = LoadAuditor(auditorId, "AddAssignment", out var entity);
            var unitId = input.BusinessUnitId;
            new Validation()
                .Check(Db.BusinessUnits.Any(u => u.Id == unitId && u.RegulatedEntityId == a.RegulatedEntityId), "The branch or unit must belong to this entity.")
                .Check(input.EndDate == null || input.EndDate.Value.Date >= input.StartDate.Date, "The end date cannot be before the start date.")
                .Check(input.StartDate.Year > 1950, "The start date is not valid.")
                .Optional(Validation.Clean(input.Note), "Note", AuditorAssignment.NoteMaxLength)
                .ThrowIfInvalid();
            var x = new AuditorAssignment
            {
                Id = Guid.NewGuid(), AuditorId = a.Id, BusinessUnitId = unitId, StartDate = input.StartDate.Date, EndDate = input.EndDate?.Date,
                Note = Validation.Clean(input.Note), CreatedUtc = DateTime.UtcNow, CreatedByUserId = Access.CurrentUserId
            };
            return InTransaction(() =>
            {
                Db.AuditorAssignments.Add(x);
                Db.SaveChanges();
                Audit(AuditActions.AuditorAssignmentAdded, entity.OrganisationId, "ConcurrentAuditor", a.Id,
                    "Assignment=" + x.Id + "; Unit=" + unitId + "; From=" + x.StartDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) +
                    "; To=" + (x.EndDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "open"));
                return x.Id;
            });
        }

        public void RemoveAssignment(Guid auditorId, Guid assignmentId)
        {
            var a = LoadAuditor(auditorId, "RemoveAssignment", out var entity);
            var x = Db.AuditorAssignments.SingleOrDefault(s => s.Id == assignmentId && s.AuditorId == a.Id);
            if (x == null) throw Access.Deny(entity.OrganisationId, "AuditorAssignment", assignmentId, "RemoveAssignment: not for this auditor");
            InTransaction(() =>
            {
                Db.AuditorAssignments.Remove(x);
                Db.SaveChanges();
                Audit(AuditActions.AuditorAssignmentRemoved, entity.OrganisationId, "ConcurrentAuditor", a.Id, "Assignment=" + assignmentId);
            });
        }
    }
}
