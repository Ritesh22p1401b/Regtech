using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.AspNet.Identity;
using Regtech.Application.Common;
using Regtech.Domain.Auditing;
using Regtech.Domain.Organisations;
using Regtech.Infrastructure.Identity;
using Regtech.Infrastructure.Persistence;

namespace Regtech.Application.Platform
{
    /// <summary>
    /// Tenant provisioning. Platform administrators can create organisations and their first
    /// administrator, but have no access to tenant engagement data.
    /// </summary>
    public sealed partial class PlatformService : ServiceBase
    {
        private readonly ReguAuditUserManager _users;

        internal PlatformService(ReguAuditDbContext db, AccessControl access, ReguAuditUserManager users)
            : base(db, access)
        {
            _users = users;
        }

        public bool IsPlatformAdministrator() => Access.IsPlatformAdministrator();

        public IReadOnlyList<OrganisationSummary> ListOrganisations()
        {
            Access.RequirePlatformAdministrator("ListOrganisations");
            return Db.Organisations.AsNoTracking()
                .OrderBy(o => o.Name)
                .Select(o => new OrganisationSummary
                {
                    Id = o.Id,
                    Name = o.Name,
                    Kind = o.Kind,
                    JurisdictionCode = o.JurisdictionCode,
                    IsActive = o.IsActive,
                    ActiveMemberCount = Db.OrganisationMembers.Count(m => m.OrganisationId == o.Id && m.IsActive)
                })
                .ToList();
        }

        /// <summary>
        /// Creates an organisation and makes the given person its Organisation Administrator.
        /// If the email already belongs to a user, that user is added and <paramref name="initialPassword"/> is ignored.
        /// </summary>
        public Guid CreateOrganisation(
            string name, OrganisationKind kind, string jurisdictionCode,
            string adminEmail, string adminDisplayName, string initialPassword)
        {
            Access.RequirePlatformAdministrator("CreateOrganisation");

            name = Validation.Clean(name);
            jurisdictionCode = Validation.Clean(jurisdictionCode)?.ToUpperInvariant();
            adminEmail = Validation.Clean(adminEmail);
            adminDisplayName = Validation.Clean(adminDisplayName);

            new Validation()
                .Required(name, "Organisation name", Organisation.NameMaxLength)
                .Defined(kind, "Organisation type")
                .JurisdictionCode(jurisdictionCode)
                .EmailAddress(adminEmail)
                .ThrowIfInvalid();

            return InTransaction(() =>
            {
                var actor = Access.CurrentUserId;
                var organisation = new Organisation
                {
                    Id = Guid.NewGuid(),
                    Name = name,
                    Kind = kind,
                    JurisdictionCode = jurisdictionCode,
                    IsActive = true,
                    CreatedUtc = DateTime.UtcNow,
                    CreatedByUserId = actor
                };
                Db.Organisations.Add(organisation);
                Db.SaveChanges();
                Audit(AuditActions.OrganisationCreated, organisation.Id, "Organisation", organisation.Id, "Kind=" + kind + "; Jurisdiction=" + jurisdictionCode);

                var user = UserProvisioning.FindOrCreate(_users, Db, adminEmail, adminDisplayName, initialPassword, this, organisation.Id);
                UserProvisioning.AddMembership(Db, this, organisation.Id, user.Id, OrganisationRole.OrganisationAdministrator, actor);
                return organisation.Id;
            }, "An organisation with this name already exists.");
        }
    }

    /// <summary>Shared user creation and membership logic (used by platform and organisation administration).</summary>
    internal static class UserProvisioning
    {
        public static ApplicationUser FindOrCreate(
            ReguAuditUserManager users, ReguAuditDbContext db, string email, string displayName, string initialPassword,
            ServiceBase auditor, Guid organisationId)
        {
            var existing = users.FindByEmail(email);
            if (existing != null) return existing;

            new Validation()
                .Required(displayName, "Display name", ApplicationUser.DisplayNameMaxLength)
                .Check(!string.IsNullOrEmpty(initialPassword), "An initial password is required for a new user.")
                .ThrowIfInvalid();

            var user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                DisplayName = displayName,
                CreatedUtc = DateTime.UtcNow
            };
            var result = users.Create(user, initialPassword);
            if (!result.Succeeded) throw new ValidationFailedException(result.Errors);

            auditor.Audit(AuditActions.UserCreated, organisationId, "User", user.Id, null);
            return user;
        }

        public static OrganisationMember AddMembership(
            ReguAuditDbContext db, ServiceBase auditor, Guid organisationId, string userId, OrganisationRole roles, string actorUserId)
        {
            if (!OrganisationRoles.IsValid(roles)) throw new ValidationFailedException("At least one valid role is required.");
            if (db.OrganisationMembers.Any(m => m.OrganisationId == organisationId && m.UserId == userId))
            {
                throw new ValidationFailedException("This person is already a member of the organisation.");
            }

            var member = new OrganisationMember
            {
                Id = Guid.NewGuid(),
                OrganisationId = organisationId,
                UserId = userId,
                Roles = roles,
                IsActive = true,
                AddedUtc = DateTime.UtcNow,
                AddedByUserId = actorUserId
            };
            db.OrganisationMembers.Add(member);
            db.SaveChanges();
            auditor.Audit(AuditActions.MemberAdded, organisationId, "OrganisationMember", member.Id, "UserId=" + userId + "; Roles=" + roles);
            return member;
        }
    }
}
