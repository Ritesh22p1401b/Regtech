namespace Regtech.Infrastructure.Health
{
    public enum HealthStatus
    {
        Healthy,
        Degraded,
        Unhealthy
    }

    /// <summary>
    /// Outcome of one health check. <see cref="Detail"/> is safe to show publicly: it never
    /// contains exception messages, connection strings, server names or other configuration.
    /// </summary>
    public sealed class HealthCheckResult
    {
        private HealthCheckResult(string name, HealthStatus status, string detail, long durationMs)
        {
            Name = name;
            Status = status;
            Detail = detail;
            DurationMs = durationMs;
        }

        public string Name { get; }
        public HealthStatus Status { get; }
        public string Detail { get; }
        public long DurationMs { get; }

        public static HealthCheckResult Healthy(string name, long durationMs, string detail = null) =>
            new HealthCheckResult(name, HealthStatus.Healthy, detail, durationMs);

        public static HealthCheckResult Degraded(string name, long durationMs, string detail) =>
            new HealthCheckResult(name, HealthStatus.Degraded, detail, durationMs);

        public static HealthCheckResult Unhealthy(string name, long durationMs, string detail) =>
            new HealthCheckResult(name, HealthStatus.Unhealthy, detail, durationMs);
    }
}
