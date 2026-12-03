using System;
using System.Collections.Generic;
using System.Configuration;
using System.Linq;
using System.Threading.Tasks;
using System.Web;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Regtech.AI;
using Regtech.Infrastructure.Health;
using Regtech.Infrastructure.Persistence;

namespace Regtech
{
    /// <summary>
    /// GET /Health.ashx: liveness and readiness for local development and monitoring.
    /// Returns 200 when every check is Healthy, otherwise 503. The response never includes
    /// exception messages, connection strings or server names.
    /// </summary>
    public class Health : HttpTaskAsyncHandler
    {
        public override bool IsReusable => false;

        public override async Task ProcessRequestAsync(HttpContext context)
        {
            var connectionString = ConfigurationManager.ConnectionStrings[ReguAuditDbContext.ConnectionStringName]?.ConnectionString;

            var checks = new List<HealthCheckResult>
            {
                new DatabaseHealthCheck(connectionString).Check(),
                await CheckAiRuntimeAsync().ConfigureAwait(false)
            };

            var overall = checks.Any(c => c.Status == HealthStatus.Unhealthy) ? HealthStatus.Unhealthy
                : checks.Any(c => c.Status == HealthStatus.Degraded) ? HealthStatus.Degraded
                : HealthStatus.Healthy;

            // Phase 12 (H7): remote callers (load balancers, monitors elsewhere) get statuses only; details and timings go to
            // requests from the server itself and to /Admin/Security.
            object body = context.Request.IsLocal
                ? (object)new
                {
                    status = overall,
                    timestampUtc = DateTime.UtcNow,
                    checks = checks.Select(c => new { name = c.Name, status = c.Status, detail = c.Detail, durationMs = c.DurationMs })
                }
                : new
                {
                    status = overall,
                    timestampUtc = DateTime.UtcNow,
                    checks = checks.Select(c => new { name = c.Name, status = c.Status })
                };

            var response = context.Response;
            response.StatusCode = overall == HealthStatus.Healthy ? 200 : 503;
            response.ContentType = "application/json";
            response.Cache.SetCacheability(HttpCacheability.NoCache);
            response.Cache.SetNoStore();
            response.Write(JsonConvert.SerializeObject(body, new StringEnumConverter()));
        }

        /// <summary>
        /// Proves the AI runtime loads inside this net472 host (offline client only).
        /// Real provider health checks arrive with the Phase 5 AI gateway.
        /// </summary>
        private static async Task<HealthCheckResult> CheckAiRuntimeAsync()
        {
            const string name = "ai-runtime";
            var probe = await AiRuntimeProbe.RunAsync().ConfigureAwait(false);
            return probe.Succeeded
                ? HealthCheckResult.Healthy(name, probe.DurationMs, probe.Detail)
                : HealthCheckResult.Unhealthy(name, probe.DurationMs, probe.Detail);
        }
    }
}
