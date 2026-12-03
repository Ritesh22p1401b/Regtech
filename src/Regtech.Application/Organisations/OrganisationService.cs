using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using Regtech.Application.Common;
using Regtech.Application.Platform;
using Regtech.Domain.Auditing;
using Regtech.Domain.Entities;
using Regtech.Domain.Organisations;
using Regtech.Infrastructure.Identity;
using Regtech.Infrastructure.Persistence;

namespace Regtech.Application.Organisations
{
    /// <summary>Organisation profile, members, regulated entities and business units.</summary>
    public sealed class OrganisationService : ServiceBase
    {
        private const OrganisationRole Admin = OrganisationRole.OrganisationAdministrator;
        private readonly ReguAuditUserManager _users;

        internal OrganisationService(ReguAuditDbContext db, AccessControl access, ReguAuditUserManager users)
            : base(db, access)
        {
            _users = users;
        }

        // ---------------------------------------------------------------- organisations and members

        public IReadOnlyList<MyOrganisation> GetMyOrganisations()
        {
            var userId = Access.CurrentUserId;
            return (from m in Db.OrganisationMembers.AsNoTracking()
                    join o in Db.Organisations.AsNoTracking() on m.OrganisationId equals o.Id
                    where m.UserId == userId && m.IsActive && o.IsActive
                    orderby o.Name
                    select new MyOrganisation { OrganisationId = o.Id, Name = o.Name, Roles = m.Roles })
                .ToList();
        }

        public OrganisationSummary GetOrganisation(Guid organisationId)
        {
            Access.RequireRole(organisationId, OrganisationRole.None, "Organisation", organisationId, "GetOrganisation");
            return Db.Organisations.AsNoTracking().Where(o => o.Id == organisationId)
                .Select(o => new OrganisationSummary
                {
                    Id = o.Id,
                    Name = o.Name,
                    Kind = o.Kind,
                    JurisdictionCode = o.JurisdictionCode,
                    IsActive = o.IsActive,
                    ActiveMemberCount = Db.OrganisationMembers.Count(m => m.OrganisationId == o.Id && m.IsActive)
                })
                .Single();
        }

        public IReadOnlyList<MemberView> ListMembers(Guid organisationId)
        {
            Access.RequireRole(organisationId, OrganisationRole.None, "Organisation", organisationId, "ListMembers");
            return (from m in Db.OrganisationMembers.AsNoTracking()
                    join u in Db.Users.AsNoTracking() on m.UserId equals u.Id
                    where m.OrganisationId == organisationId
                    orderby u.DisplayName
                    select new MemberView
                    {
                        MemberId = m.Id,
                        UserId = u.Id,
                        DisplayName = u.DisplayName,
                        Email = u.Email,
                        Roles = m.Roles,
                        IsActive = m.IsActive
                    })
                .ToList();
        }

        /// <summary>Adds a person to the organisation, creating the user if the email is new.</summary>
        public Guid AddMember(Guid organisationId, string email, string displayName, string initialPassword, OrganisationRole roles)
        {
            Access.RequireRole(organisationId, Admin, "Organisation", organisationId, "AddMember");
            email = Validation.Clean(email);
            displayName = Validation.Clean(displayName);
            new Validation()
                .EmailAddress(email)
                .Check(OrganisationRoles.IsValid(roles), "At least one valid role is required.")
                .ThrowIfInvalid();

            return InTransaction(() =>
            {
                var user = UserProvisioning.FindOrCreate(_users, Db, email, displayName, initialPassword, this, organisationId);
                return UserProvisioning.AddMembership(Db, this, organisationId, user.Id, roles, Access.CurrentUserId).Id;
            });
        }

        public void UpdateMember(Guid memberId, OrganisationRole roles, bool isActive)
        {
            var member = Db.OrganisationMembers.SingleOrDefault(m => m.Id == memberId);
            if (member == null) throw Access.Deny(null, "OrganisationMember", memberId, "UpdateMember: not found");
            Access.RequireRole(member.OrganisationId, Admin, "OrganisationMember", memberId, "UpdateMember");

            new Validation().Check(OrganisationRoles.IsValid(roles), "At least one valid role is required.").ThrowIfInvalid();

            var losesAdmin = member.IsActive && member.Roles.HasAny(Admin) && (!isActive || !roles.HasAny(Admin));
            if (losesAdmin)
            {
                var otherAdmins = Db.OrganisationMembers.Count(m =>
                    m.OrganisationId == member.OrganisationId && m.Id != member.Id && m.IsActive &&
                    ((int)m.Roles & (int)Admin) != 0);
                if (otherAdmins == 0) throw new ValidationFailedException("An organisation must keep at least one active Organisation Administrator.");
            }

            InTransaction(() =>
            {
                var before = member.Roles;
                var wasActive = member.IsActive;
                member.Roles = roles;
                member.IsActive = isActive;
                Db.SaveChanges();

                if (before != roles)
                {
                    Audit(AuditActions.MemberRolesChanged, member.OrganisationId, "OrganisationMember", member.Id, "From=" + before + "; To=" + roles);
                }
                if (wasActive && !isActive)
                {
                    Audit(AuditActions.MemberDeactivated, member.OrganisationId, "OrganisationMember", member.Id, null);
                }
            });
        }

        // ---------------------------------------------------------------- regulated entities

        public IReadOnlyList<RegulatedEntityView> ListEntities(Guid organisationId)
        {
            Access.RequireRole(organisationId, OrganisationRole.None, "Organisation", organisationId, "ListEntities");
            return Db.RegulatedEntities.AsNoTracking()
                .Where(e => e.OrganisationId == organisationId)
                .OrderBy(e => e.LegalName)
                .ToList()
                .Select(ToView)
                .ToList();
        }

        public RegulatedEntityView GetEntity(Guid entityId)
        {
            var entity = Db.RegulatedEntities.AsNoTracking().SingleOrDefault(e => e.Id == entityId);
            if (entity == null) throw Access.Deny(null, "RegulatedEntity", entityId, "GetEntity: not found");
            Access.RequireRole(entity.OrganisationId, OrganisationRole.None, "RegulatedEntity", entityId, "GetEntity");
            return ToView(entity);
        }

        public Guid CreateEntity(Guid organisationId, string legalName, string shortName, EntityCategory category,
            string jurisdictionCode, string registrationReference)
        {
            Access.RequireRole(organisationId, Admin, "Organisation", organisationId, "CreateEntity");
            var entity = new RegulatedEntity
            {
                Id = Guid.NewGuid(),
                OrganisationId = organisationId,
                IsActive = true,
                CreatedUtc = DateTime.UtcNow,
                CreatedByUserId = Access.CurrentUserId
            };
            ApplyEntityFields(entity, legalName, shortName, category, jurisdictionCode, registrationReference);

            return InTransaction(() =>
            {
                Db.RegulatedEntities.Add(entity);
                Db.SaveChanges();
                Audit(AuditActions.RegulatedEntityCreated, organisationId, "RegulatedEntity", entity.Id,
                    "Category=" + entity.Category + "; Jurisdiction=" + entity.JurisdictionCode);
                return entity.Id;
            }, "An entity with this legal name already exists in the organisation.");
        }

        public void UpdateEntity(Guid entityId, byte[] rowVersion, string legalName, string shortName, EntityCategory category,
            string jurisdictionCode, string registrationReference, bool isActive)
        {
            var entity = Db.RegulatedEntities.SingleOrDefault(e => e.Id == entityId);
            if (entity == null) throw Access.Deny(null, "RegulatedEntity", entityId, "UpdateEntity: not found");
            Access.RequireRole(entity.OrganisationId, Admin, "RegulatedEntity", entityId, "UpdateEntity");

            Db.Entry(entity).Property(e => e.RowVersion).OriginalValue = rowVersion;
            var previousCategory = entity.Category;
            ApplyEntityFields(entity, legalName, shortName, category, jurisdictionCode, registrationReference);
            entity.IsActive = isActive;
            entity.UpdatedUtc = DateTime.UtcNow;
            entity.UpdatedByUserId = Access.CurrentUserId;

            InTransaction(() =>
            {
                var changed = ChangedProperties(Db.Entry(entity));
                Db.SaveChanges();
                var details = "Fields=" + string.Join(",", changed);
                if (previousCategory != entity.Category) details += "; Category " + previousCategory + "->" + entity.Category;
                Audit(AuditActions.RegulatedEntityUpdated, entity.OrganisationId, "RegulatedEntity", entity.Id, details);
            }, "An entity with this legal name already exists in the organisation.");
        }

        private static void ApplyEntityFields(RegulatedEntity entity, string legalName, string shortName, EntityCategory category,
            string jurisdictionCode, string registrationReference)
        {
            legalName = Validation.Clean(legalName);
            shortName = Validation.Clean(shortName);
            jurisdictionCode = Validation.Clean(jurisdictionCode)?.ToUpperInvariant();
            registrationReference = Validation.Clean(registrationReference);

            new Validation()
                .Required(legalName, "Legal name", RegulatedEntity.LegalNameMaxLength)
                .Optional(shortName, "Short name", RegulatedEntity.ShortNameMaxLength)
                .Defined(category, "Entity category")
                .JurisdictionCode(jurisdictionCode)
                .Optional(registrationReference, "Registration reference", RegulatedEntity.RegistrationReferenceMaxLength)
                .ThrowIfInvalid();

            entity.LegalName = legalName;
            entity.ShortName = shortName;
            entity.Category = category;
            entity.JurisdictionCode = jurisdictionCode;
            entity.RegistrationReference = registrationReference;
        }

        private static RegulatedEntityView ToView(RegulatedEntity e) => new RegulatedEntityView
        {
            Id = e.Id,
            OrganisationId = e.OrganisationId,
            LegalName = e.LegalName,
            ShortName = e.ShortName,
            Category = e.Category,
            JurisdictionCode = e.JurisdictionCode,
            RegistrationReference = e.RegistrationReference,
            IsActive = e.IsActive,
            RowVersion = e.RowVersion
        };

        // ---------------------------------------------------------------- business units

        public IReadOnlyList<BusinessUnitView> ListUnits(Guid entityId)
        {
            var entity = Db.RegulatedEntities.AsNoTracking().SingleOrDefault(e => e.Id == entityId);
            if (entity == null) throw Access.Deny(null, "RegulatedEntity", entityId, "ListUnits: not found");
            Access.RequireRole(entity.OrganisationId, OrganisationRole.None, "RegulatedEntity", entityId, "ListUnits");
            return UnitViews(Db, Db.BusinessUnits.Where(u => u.RegulatedEntityId == entityId));
        }

        public Guid CreateUnit(Guid entityId, string code, string name, BusinessUnitType unitType, Guid? parentUnitId, string location)
        {
            var entity = Db.RegulatedEntities.AsNoTracking().SingleOrDefault(e => e.Id == entityId);
            if (entity == null) throw Access.Deny(null, "RegulatedEntity", entityId, "CreateUnit: not found");
            Access.RequireRole(entity.OrganisationId, Admin, "RegulatedEntity", entityId, "CreateUnit");

            code = Validation.Clean(code);
            name = Validation.Clean(name);
            location = Validation.Clean(location);
            new Validation()
                .Required(code, "Unit code", BusinessUnit.CodeMaxLength)
                .Required(name, "Unit name", BusinessUnit.NameMaxLength)
                .Defined(unitType, "Unit type")
                .Optional(location, "Location", BusinessUnit.LocationMaxLength)
                .Check(entity.IsActive, "Units cannot be added to an inactive entity.")
                .Check(parentUnitId == null || Db.BusinessUnits.Any(u => u.Id == parentUnitId && u.RegulatedEntityId == entityId),
                    "The parent unit must belong to the same entity.")
                .ThrowIfInvalid();

            var unit = new BusinessUnit
            {
                Id = Guid.NewGuid(),
                OrganisationId = entity.OrganisationId,
                RegulatedEntityId = entityId,
                ParentBusinessUnitId = parentUnitId,
                Code = code,
                Name = name,
                UnitType = unitType,
                Location = location,
                IsActive = true,
                CreatedUtc = DateTime.UtcNow,
                CreatedByUserId = Access.CurrentUserId
            };

            return InTransaction(() =>
            {
                Db.BusinessUnits.Add(unit);
                Db.SaveChanges();
                Audit(AuditActions.BusinessUnitCreated, entity.OrganisationId, "BusinessUnit", unit.Id,
                    "EntityId=" + entityId + "; Code=" + code + "; Type=" + unitType);
                return unit.Id;
            }, "A unit with this code already exists for the entity.");
        }

        internal static IReadOnlyList<BusinessUnitView> UnitViews(ReguAuditDbContext db, IQueryable<BusinessUnit> units) =>
            (from u in units.AsNoTracking()
             join p in db.BusinessUnits.AsNoTracking() on u.ParentBusinessUnitId equals p.Id into parents
             from p in parents.DefaultIfEmpty()
             orderby u.Code
             select new BusinessUnitView
             {
                 Id = u.Id,
                 RegulatedEntityId = u.RegulatedEntityId,
                 ParentBusinessUnitId = u.ParentBusinessUnitId,
                 ParentName = p.Name,
                 Code = u.Code,
                 Name = u.Name,
                 UnitType = u.UnitType,
                 Location = u.Location,
                 IsActive = u.IsActive
             }).ToList();

        internal static IEnumerable<string> ChangedProperties<T>(System.Data.Entity.Infrastructure.DbEntityEntry<T> entry) where T : class =>
            entry.CurrentValues.PropertyNames
                .Where(p => p != "RowVersion" && p != "UpdatedUtc" && p != "UpdatedByUserId" &&
                            !Equals(entry.OriginalValues[p], entry.CurrentValues[p]))
                .ToList();
    }
}
