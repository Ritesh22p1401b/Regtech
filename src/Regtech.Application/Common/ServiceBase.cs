using System;
using System.Data.Entity.Infrastructure;
using System.Data.SqlClient;
using Regtech.Infrastructure.Auditing;
using Regtech.Infrastructure.Persistence;

namespace Regtech.Application.Common
{
    public abstract class ServiceBase
    {
        internal ServiceBase(ReguAuditDbContext db, AccessControl access)
        {
            Db = db;
            Access = access;
        }

        internal ReguAuditDbContext Db { get; }
        internal AccessControl Access { get; }

        /// <summary>
        /// Runs <paramref name="work"/> in one transaction, so the change and its audit events commit together.
        /// Maps optimistic-concurrency and unique-key failures to user-facing exceptions.
        /// </summary>
        internal T InTransaction<T>(Func<T> work, string duplicateMessage = "A record with the same identifying value already exists.")
        {
            // Re-entrant: a service called inside another service's transaction (an approved agent action creating an
            // evidence request) joins it, so the action, the approval and their audit events commit or roll back together.
            if (Db.Database.CurrentTransaction != null) return work();

            using (var tx = Db.Database.BeginTransaction())
            {
                try
                {
                    var result = work();
                    tx.Commit();
                    return result;
                }
                catch (DbUpdateConcurrencyException)
                {
                    throw new ConcurrencyConflictException();
                }
                catch (DbUpdateException ex) when (IsUniqueViolation(ex))
                {
                    throw new ValidationFailedException(duplicateMessage);
                }
            }
        }

        internal void InTransaction(Action work, string duplicateMessage = "A record with the same identifying value already exists.") =>
            InTransaction(() => { work(); return 0; }, duplicateMessage);

        internal void Audit(string action, Guid? organisationId, string entityType, object entityId, string details) =>
            AuditTrail.Append(Db, action, organisationId, Access.CurrentUserId, entityType, entityId?.ToString(), details);

        private static bool IsUniqueViolation(Exception ex)
        {
            for (var e = ex; e != null; e = e.InnerException)
            {
                if (e is SqlException sql && (sql.Number == 2601 || sql.Number == 2627)) return true;
            }
            return false;
        }
    }
}
