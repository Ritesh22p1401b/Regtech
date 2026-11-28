using System;
using Microsoft.AspNet.Identity;
using Microsoft.AspNet.Identity.EntityFramework;
using Regtech.Infrastructure.Persistence;

namespace Regtech.Infrastructure.Identity
{
    /// <summary>Identity 2 user manager with ReguAudit password, lockout and hashing policy.</summary>
    public class ReguAuditUserManager : UserManager<ApplicationUser>
    {
        public const int MinimumPasswordLength = 12;
        public const int MaxFailedAccessAttempts = 5;
        public static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);

        public ReguAuditUserManager(ReguAuditDbContext db, IPasswordHasher passwordHasher = null)
            : base(new UserStore<ApplicationUser>(db) { DisposeContext = false })
        {
            UserValidator = new UserValidator<ApplicationUser>(this)
            {
                AllowOnlyAlphanumericUserNames = false,
                RequireUniqueEmail = true
            };
            PasswordValidator = new PasswordValidator
            {
                RequiredLength = MinimumPasswordLength,
                RequireDigit = true,
                RequireLowercase = true,
                RequireUppercase = true,
                RequireNonLetterOrDigit = true
            };
            PasswordHasher = passwordHasher ?? new Pbkdf2Sha256PasswordHasher();
            UserLockoutEnabledByDefault = true;
            MaxFailedAccessAttemptsBeforeLockout = MaxFailedAccessAttempts;
            DefaultAccountLockoutTimeSpan = LockoutDuration;
        }
    }
}
