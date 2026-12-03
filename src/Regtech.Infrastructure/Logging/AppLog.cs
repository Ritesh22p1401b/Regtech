using System;
using Serilog;
using Serilog.Events;

namespace Regtech.Infrastructure.Logging
{
    /// <summary>
    /// Application diagnostics log (Serilog, rolling file). It exposes only BCL types, so Web Forms code
    /// can call it without referencing Serilog. This is not the audit trail: business and security events go
    /// to <c>sec.AuditEvents</c>. Never log passwords, connection strings, prompts or document content.
    /// </summary>
    public static class AppLog
    {
        private static readonly object Sync = new object();
        private static ILogger _logger = Serilog.Core.Logger.None;

        public static void Initialize(string logDirectory, int retainedDays = 30)
        {
            if (string.IsNullOrWhiteSpace(logDirectory)) throw new ArgumentException("A log directory is required.", nameof(logDirectory));

            lock (Sync)
            {
                var logger = new LoggerConfiguration()
                    .MinimumLevel.Information()
                    .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
                    .Enrich.WithProperty("Application", "ReguAudit")
                    .WriteTo.File(
                        System.IO.Path.Combine(logDirectory, "reguaudit-.log"),
                        rollingInterval: RollingInterval.Day,
                        retainedFileCountLimit: retainedDays < 1 ? 1 : retainedDays,
                        outputTemplate: "{Timestamp:yyyy-MM-ddTHH:mm:ss.fffZ} [{Level:u3}] {Message:lj}{NewLine}{Exception}")
                    .CreateLogger();

                var previous = _logger as IDisposable;
                _logger = logger;
                previous?.Dispose();
            }
        }

        public static void Information(string messageTemplate, params object[] values) => _logger.Information(messageTemplate, values);

        public static void Warning(string messageTemplate, params object[] values) => _logger.Warning(messageTemplate, values);

        public static void Error(Exception exception, string messageTemplate, params object[] values) =>
            _logger.Error(exception, messageTemplate, values);

        public static void Shutdown()
        {
            lock (Sync)
            {
                (_logger as IDisposable)?.Dispose();
                _logger = Serilog.Core.Logger.None;
            }
        }
    }
}
