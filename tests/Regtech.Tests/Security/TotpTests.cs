using System;
using System.Text;
using Regtech.Domain.Security;
using Xunit;

namespace Regtech.Tests.Security
{
    /// <summary>Phase 12 (H1): the TOTP primitive against the published RFC 6238 and RFC 4648 test vectors.</summary>
    public class TotpTests
    {
        private static readonly byte[] RfcKey = Encoding.ASCII.GetBytes("12345678901234567890");
        private static readonly DateTime Epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        [Theory]
        [InlineData(59L, "94287082")]
        [InlineData(1111111109L, "07081804")]
        [InlineData(1111111111L, "14050471")]
        [InlineData(1234567890L, "89005924")]
        [InlineData(2000000000L, "69279037")]
        [InlineData(20000000000L, "65353130")]
        public void Matches_rfc6238_sha1_vectors(long unixSeconds, string expected)
        {
            var step = Totp.TimeStep(Epoch.AddSeconds(unixSeconds));
            Assert.Equal(expected, Totp.Code(RfcKey, step, 8));
            Assert.Equal(expected.Substring(2), Totp.Code(RfcKey, step)); // 6 digits = the low six of the same value
        }

        [Theory]
        [InlineData("", "")]
        [InlineData("f", "MY")]
        [InlineData("fo", "MZXQ")]
        [InlineData("foo", "MZXW6")]
        [InlineData("foob", "MZXW6YQ")]
        [InlineData("fooba", "MZXW6YTB")]
        [InlineData("foobar", "MZXW6YTBOI")]
        public void Base32_matches_rfc4648_vectors_and_round_trips(string text, string expected)
        {
            var bytes = Encoding.ASCII.GetBytes(text);
            Assert.Equal(expected, Base32.Encode(bytes));
            Assert.Equal(bytes, Base32.Decode(expected));
            Assert.Equal(bytes, Base32.Decode(expected.ToLowerInvariant()));
        }

        [Fact]
        public void Random_keys_round_trip_through_base32()
        {
            for (var i = 0; i < 50; i++)
            {
                var key = Totp.NewKey();
                Assert.Equal(Totp.KeyBytes, key.Length);
                Assert.Equal(key, Base32.Decode(Base32.Encode(key)));
            }
        }

        [Fact]
        public void Verify_accepts_one_step_of_drift_and_no_more()
        {
            var now = new DateTime(2026, 12, 3, 10, 0, 15, DateTimeKind.Utc);
            var step = Totp.TimeStep(now);
            Assert.Equal(step, Totp.Verify(RfcKey, Totp.Code(RfcKey, step), now, null));
            Assert.Equal(step - 1, Totp.Verify(RfcKey, Totp.Code(RfcKey, step - 1), now, null));
            Assert.Equal(step + 1, Totp.Verify(RfcKey, Totp.Code(RfcKey, step + 1), now, null));
            Assert.Null(Totp.Verify(RfcKey, Totp.Code(RfcKey, step - 2), now, null));
            Assert.Null(Totp.Verify(RfcKey, Totp.Code(RfcKey, step + 2), now, null));
        }

        [Fact]
        public void Verify_never_accepts_a_step_at_or_before_the_last_accepted_one()
        {
            var now = new DateTime(2026, 12, 3, 10, 0, 15, DateTimeKind.Utc);
            var step = Totp.TimeStep(now);
            var code = Totp.Code(RfcKey, step);
            Assert.Null(Totp.Verify(RfcKey, code, now, step));
            Assert.Null(Totp.Verify(RfcKey, Totp.Code(RfcKey, step - 1), now, step - 1));
            Assert.Equal(step + 1, Totp.Verify(RfcKey, Totp.Code(RfcKey, step + 1), now, step));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("12345")]
        [InlineData("1234567")]
        [InlineData("12a456")]
        [InlineData("１２３４５６")] // full-width digits are not digits here
        public void Verify_rejects_malformed_codes(string code)
        {
            Assert.Null(Totp.Verify(RfcKey, code, DateTime.UtcNow, null));
        }

        [Fact]
        public void Verify_accepts_spaces_and_dashes_in_a_code()
        {
            var now = DateTime.UtcNow;
            var code = Totp.Code(RfcKey, Totp.TimeStep(now));
            Assert.NotNull(Totp.Verify(RfcKey, code.Substring(0, 3) + " " + code.Substring(3), now, null));
            Assert.NotNull(Totp.Verify(RfcKey, code.Substring(0, 3) + "-" + code.Substring(3), now, null));
        }

        [Fact]
        public void Provisioning_uri_carries_issuer_account_and_parameters()
        {
            var uri = Totp.ProvisioningUri("ReguAudit AI", "a.user@example.test", RfcKey);
            Assert.StartsWith("otpauth://totp/ReguAudit%20AI:a.user%40example.test?secret=" + Base32.Encode(RfcKey), uri);
            Assert.Contains("&issuer=ReguAudit%20AI", uri);
            Assert.Contains("&digits=6&period=30", uri);
        }

        [Fact]
        public void Time_step_requires_utc()
        {
            Assert.Throws<ArgumentException>(() => Totp.TimeStep(new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Local)));
        }
    }
}
