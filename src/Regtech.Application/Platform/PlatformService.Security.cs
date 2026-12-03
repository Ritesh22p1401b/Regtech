using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using Microsoft.AspNet.Identity;
using Regtech.Application.Account;
using Regtech.Application.Common;
using Regtech.Domain.Auditing;
using Regtech.Infrastructure.Auditing;
using Regtech.Infrastructure.Identity;

namespace Regtech.Application.Platform
{
    /// <summary>Phase 12: user security administration, audit-chain verification and the security posture (platform administrators).</summary>
    public sealed partial class PlatformService
    {
        public IReadOnlyList<UserSecuritySummary> ListUsers()
        {
            Access.RequirePlatformAdministrator("ListUsers");
            var adminRole = PlatformRoles.PlatformAdministrator;
            var now = DateTime.UtcNow;
            return Db.Users.AsNoTracking()
                .OrderBy(u => u.Email)
                .Select(u => new UserSecuritySummary
                {
                    UserId = u.Id,
                    Email = u.Email,
                    DisplayName = u.DisplayName,
                    MfaEnabled = Db.UserAuthenticators.Any(a => a.UserId == u.Id && a.ConfirmedUtc != null),
                    LockedOutUntilUtc = u.LockoutEndDateUtc > now ? u.LockoutEndDateUtc : null,
                    PlatformAdministrator = Db.Roles.Any(r => r.Name == adminRole && r.Users.Any(x => x.UserId == u.Id))
                })
                .ToList();
        }

        /// <summary>
        /// Removes another user's authenticator and recovery codes (a lost phone, or a restore onto a new server). The security
        /// stamp changes, so the user's sessions end and they enrol again at the next sign-in. Never your own: ask another
        /// platform administrator.
        /// </summary>
        public void ResetMfa(string userId)
        {
            Access.RequirePlatformAdministrator("ResetMfa");
            if (string.IsNullOrEmpty(userId) || Db.Users.All(u => u.Id != userId)) throw new AccessDeniedException();
            if (userId == Access.CurrentUserId)
            {
                throw new ValidationFailedException("You cannot reset your own multi-factor authentication. Ask another platform administrator.");
            }
            if (!Db.UserAuthenticators.Any(a => a.UserId == userId))
            {
                throw new ValidationFailedException("This user has no authenticator to reset.");
            }

            InTransaction(() =>
            {
                AccountService.RemoveAuthenticatorRows(Db, userId);
                var result = _users.SetTwoFactorEnabled(userId, false);
                if (!result.Succeeded) throw new ValidationFailedException(result.Errors);
                Audit(AuditActions.MfaReset, null, "User", userId, "Authenticator and recovery codes removed by a platform administrator");
            });
        }

        /// <summary>Recomputes the whole audit hash chain and records the result as an audit event.</summary>
        public AuditChainStatus VerifyAuditChain()
        {
            Access.RequirePlatformAdministrator("VerifyAuditChain");
            var result = AuditChainVerifier.Verify(Db);
            var status = new AuditChainStatus
            {
                Intact = result.IsIntact,
                EventsChecked = result.EventsChecked,
                FirstBrokenEventId = result.FirstBrokenEventId,
                Reason = result.Reason
            };
            InTransaction(() => Audit(AuditActions.AuditChainVerified, null, "AuditChain", null,
                result.IsIntact ? "Intact; " + result.EventsChecked + " events checked"
                    : "BROKEN at event " + result.FirstBrokenEventId + ": " + result.Reason));
            return status;
        }

        public IReadOnlyList<PostureItem> GetSecurityPosture(PostureInputs inputs)
        {
            Access.RequirePlatformAdministrator("GetSecurityPosture");
            return SecurityPosture.Evaluate(inputs);
        }
    }

    public sealed class UserSecuritySummary
    {
        public string UserId { get; set; }
        public string Email { get; set; }
        public string DisplayName { get; set; }
        public bool MfaEnabled { get; set; }
        public DateTime? LockedOutUntilUtc { get; set; }
        public bool PlatformAdministrator { get; set; }
    }

    public sealed class AuditChainStatus
    {
        public bool Intact { get; set; }
        public long EventsChecked { get; set; }
        public long? FirstBrokenEventId { get; set; }
        public string Reason { get; set; }
    }
}
