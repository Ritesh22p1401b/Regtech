using System;
using System.IO;
using System.Linq;
using Regtech.Application.Account;
using Regtech.Application.Platform;
using Xunit;

namespace Regtech.Tests.Security
{
    /// <summary>Phase 12 (H2, H4): the production posture evaluation and the absolute session limit. Both pure.</summary>
    public class SecurityPostureTests
    {
        private static readonly string Root = Path.Combine(Path.GetTempPath(), "ReguAuditPosture");

        private static PostureInputs Production() => new PostureInputs
        {
            DebugCompilation = false,
            CustomErrorsOff = false,
            TraceEnabled = false,
            RequireSecureCookies = true,
            RequireMfa = true,
            FirstRunSetupEnabled = false,
            RequireMalwareScan = true,
            MalwareScanner = "Defender",
            MalwareScannerFound = true,
            SitePath = Path.Combine(Root, "site"),
            EvidenceStorePath = Path.Combine(Root, "data", "evidence"),
            SecretStorePath = Path.Combine(Root, "data", "secrets"),
            LibraryStorePath = Path.Combine(Root, "data", "library"),
            LogPath = Path.Combine(Root, "logs"),
            SessionIdleMinutes = 30,
            SessionMaxHours = 10
        };

        private static PostureItem Item(PostureInputs inputs, string name) => SecurityPosture.Evaluate(inputs).Single(i => i.Name == name);

        [Fact]
        public void A_production_configuration_has_no_findings()
        {
            var items = SecurityPosture.Evaluate(Production());
            Assert.All(items, i => Assert.Equal(PostureSeverity.Ok, i.Severity));
            Assert.False(SecurityPosture.HasCritical(items));
        }

        public static TheoryData<string, Action<PostureInputs>> CriticalChanges => new TheoryData<string, Action<PostureInputs>>
        {
            { "Debug compilation", i => i.DebugCompilation = true },
            { "Custom errors", i => i.CustomErrorsOff = true },
            { "Secure cookies", i => i.RequireSecureCookies = false },
            { "Multi-factor authentication", i => i.RequireMfa = false },
            { "First-run setup", i => i.FirstRunSetupEnabled = true },
            { "Malware scanning", i => i.RequireMalwareScan = false },
            { "Malware scanning", i => i.MalwareScannerFound = false },
            { "Evidence store", i => i.EvidenceStorePath = Path.Combine(i.SitePath, "App_Data", "evidence") },
            { "Secret store", i => i.SecretStorePath = i.SitePath },
            { "Evidence store", i => i.EvidenceStorePath = null }
        };

        [Theory]
        [MemberData(nameof(CriticalChanges))]
        public void Each_insecure_setting_is_critical(string name, Action<PostureInputs> change)
        {
            var inputs = Production();
            change(inputs);
            Assert.Equal(PostureSeverity.Critical, Item(inputs, name).Severity);
            Assert.True(SecurityPosture.HasCritical(SecurityPosture.Evaluate(inputs)));
        }

        public static TheoryData<string, Action<PostureInputs>> WarningChanges => new TheoryData<string, Action<PostureInputs>>
        {
            { "Tracing", i => i.TraceEnabled = true },
            { "Library store", i => i.LibraryStorePath = Path.Combine(i.SitePath, "App_Data", "library") },
            { "Log folder", i => i.LogPath = Path.Combine(i.SitePath, "App_Data", "logs") },
            { "Session idle timeout", i => i.SessionIdleMinutes = SecurityPosture.MaxIdleMinutes + 1 },
            { "Session maximum", i => i.SessionMaxHours = SecurityPosture.MaxSessionHours + 1 },
            { "Separate stores", i => i.LogPath = Path.Combine(i.EvidenceStorePath, "logs") }
        };

        [Theory]
        [MemberData(nameof(WarningChanges))]
        public void Weaker_settings_are_warnings_only(string name, Action<PostureInputs> change)
        {
            var inputs = Production();
            change(inputs);
            Assert.Equal(PostureSeverity.Warning, Item(inputs, name).Severity);
            Assert.False(SecurityPosture.HasCritical(SecurityPosture.Evaluate(inputs)));
        }

        [Fact]
        public void Site_path_prefix_is_not_mistaken_for_containment()
        {
            var inputs = Production();
            inputs.EvidenceStorePath = inputs.SitePath + "-evidence"; // C:\...\site-evidence is not inside C:\...\site
            Assert.Equal(PostureSeverity.Ok, Item(inputs, "Evidence store").Severity);
        }

        [Fact]
        public void Default_development_settings_are_critical()
        {
            var dev = Production();
            dev.DebugCompilation = true;
            dev.RequireSecureCookies = false;
            dev.RequireMfa = false;
            dev.FirstRunSetupEnabled = true;
            dev.RequireMalwareScan = false;
            var critical = SecurityPosture.Evaluate(dev).Where(i => i.Severity == PostureSeverity.Critical).Select(i => i.Name).ToList();
            Assert.Equal(new[] { "Debug compilation", "Secure cookies", "Multi-factor authentication", "First-run setup", "Malware scanning" }, critical);
        }

        [Fact]
        public void Session_limit_counts_from_sign_in()
        {
            var now = new DateTimeOffset(2026, 12, 3, 12, 0, 0, TimeSpan.Zero);
            var max = TimeSpan.FromHours(10);
            Assert.True(SessionPolicy.WithinLimit(now.AddHours(-9.9), now, max));
            Assert.True(SessionPolicy.WithinLimit(now.AddHours(-10), now, max));
            Assert.False(SessionPolicy.WithinLimit(now.AddHours(-10).AddSeconds(-1), now, max));
            Assert.False(SessionPolicy.WithinLimit(null, now, max));
            Assert.True(SessionPolicy.WithinLimit(now.AddMinutes(4), now, max));   // small clock skew
            Assert.False(SessionPolicy.WithinLimit(now.AddMinutes(6), now, max));  // a forged future time
            Assert.False(SessionPolicy.WithinLimit(now, now, TimeSpan.Zero));
        }
    }
}
