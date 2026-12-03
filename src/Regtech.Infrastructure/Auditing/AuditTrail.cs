using System;
using System.Data.Entity;
using System.Linq;
using Regtech.Domain.Auditing;
using Regtech.Infrastructure.Persistence;

namespace Regtech.Infrastructure.Auditing
{
    /// <summary>
    /// Appends hash-chained audit events. Must be called inside an open transaction on the same context
    /// as the change being recorded, so the change and its audit event commit or roll back together.
    /// </summary>
    public static class AuditTrail
    {
        private const string ChainLockName = "ReguAudit.AuditChain";

        public static AuditEvent Append(
            ReguAuditDbContext db,
            string action,
            Guid? organisationId,
            string actorUserId,
            string entityType,
            string entityId,
            string details)
        {
            if (db == null) throw new ArgumentNullException(nameof(db));
            if (string.IsNullOrWhiteSpace(action)) throw new ArgumentException("Action is required.", nameof(action));
            if (db.Database.CurrentTransaction == null)
            {
                throw new InvalidOperationException("Audit events must be appended inside a database transaction.");
            }

            // Serialise writers so the chain cannot fork (lock released when the transaction ends).
            var lockResult = db.Database.SqlQuery<int>(
                "DECLARE @r int; EXEC @r = sp_getapplock @Resource = {0}, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 15000; SELECT @r;",
                ChainLockName).Single();
            if (lockResult < 0)
            {
                throw new InvalidOperationException("Could not acquire the audit chain lock (result " + lockResult + ").");
            }

            var previousHash = db.AuditEvents.AsNoTracking()
                .OrderByDescending(e => e.Id)
                .Select(e => e.Hash)
                .FirstOrDefault();

            var auditEvent = new AuditEvent
            {
                OccurredUtc = DateTime.UtcNow,
                OrganisationId = organisationId,
                ActorUserId = actorUserId,
                Action = action,
                EntityType = entityType,
                EntityId = entityId,
                Details = Truncate(details, AuditEvent.DetailsMaxLength),
                PreviousHash = previousHash
            };
            auditEvent.Hash = AuditEventHasher.Compute(auditEvent, previousHash);

            db.AuditEvents.Add(auditEvent);
            db.SaveChanges();
            return auditEvent;
        }

        /// <summary>Appends an event in its own short transaction (used for sign-in and access-denied events).</summary>
        public static void AppendStandalone(
            string connectionString, string action, Guid? organisationId, string actorUserId,
            string entityType, string entityId, string details)
        {
            using (var db = new ReguAuditDbContext(connectionString))
            using (var tx = db.Database.BeginTransaction())
            {
                Append(db, action, organisationId, actorUserId, entityType, entityId, details);
                tx.Commit();
            }
        }

        private static string Truncate(string value, int max) =>
            value == null || value.Length <= max ? value : value.Substring(0, max);
    }
}
