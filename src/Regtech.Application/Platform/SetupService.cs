using System;
using System.Linq;
using Microsoft.AspNet.Identity;
using Microsoft.AspNet.Identity.EntityFramework;
using Regtech.Application.Common;
using Regtech.Domain.Auditing;
using Regtech.Infrastructure.Auditing;
using Regtech.Infrastructure.Identity;
using Regtech.Infrastructure.Persistence;

namespace Regtech.Application.Platform
{
    /// <summary>
    /// First-run creation of the initial platform administrator. Works only while the database has
    /// no users at all. The web tier adds further gates (a config flag and local requests only).
    /// </summary>
    public sealed class SetupService
    {
        private readonly ReguAuditDbContext _db;
        private readonly ReguAuditUserManager _users;

        internal SetupService(ReguAuditDbContext db, ReguAuditUserManager users)
        {
            _db = db;
            _users = users;
        }

        public bool IsFirstRunSetupAvailable() => !_db.Users.Any();

        public void CreateFirstPlatformAdministrator(string email, string displayName, string password)
        {
            email = Validation.Clean(email);
            displayName = Validation.Clean(displayName);
            new Validation()
                .EmailAddress(email)
                .Required(displayName, "Display name", ApplicationUser.DisplayNameMaxLength)
                .Check(!string.IsNullOrEmpty(password), "A password is required.")
                .ThrowIfInvalid();

            using (var tx = _db.Database.BeginTransaction(System.Data.IsolationLevel.Serializable))
            {
                if (_db.Users.Any()) throw new AccessDeniedException(); // setup already completed

                var role = _db.Roles.SingleOrDefault(r => r.Name == PlatformRoles.PlatformAdministrator);
                if (role == null)
                {
                    role = new IdentityRole(PlatformRoles.PlatformAdministrator);
                    _db.Roles.Add(role);
                    _db.SaveChanges();
                }

                var user = new ApplicationUser { UserName = email, Email = email, DisplayName = displayName, CreatedUtc = DateTime.UtcNow };
                var created = _users.Create(user, password);
                if (!created.Succeeded) throw new ValidationFailedException(created.Errors);

                var added = _users.AddToRole(user.Id, PlatformRoles.PlatformAdministrator);
                if (!added.Succeeded) throw new ValidationFailedException(added.Errors);

                AuditTrail.Append(_db, AuditActions.PlatformAdministratorCreated, null, user.Id, "User", user.Id, "First-run setup");
                tx.Commit();
            }
        }
    }
}
