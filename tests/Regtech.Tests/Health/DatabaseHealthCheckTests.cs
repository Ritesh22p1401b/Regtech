using Regtech.Infrastructure.Health;
using Xunit;

namespace Regtech.Tests.Health
{
    public class DatabaseHealthCheckTests
    {
        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void Missing_connection_string_is_unhealthy(string connectionString)
        {
            var result = new DatabaseHealthCheck(connectionString).Check();

            Assert.Equal(HealthStatus.Unhealthy, result.Status);
            Assert.Equal("database", result.Name);
        }

        [Fact]
        public void Unreachable_server_is_unhealthy_and_does_not_leak_details()
        {
            const string secretLooking = "Password=SuperSecret123";
            var connectionString = "Server=127.0.0.1,1;Database=Nope;User ID=probe;" + secretLooking + ";Connect Timeout=1";

            var result = new DatabaseHealthCheck(connectionString).Check();

            Assert.Equal(HealthStatus.Unhealthy, result.Status);
            Assert.Equal("Database is unreachable.", result.Detail);
            Assert.DoesNotContain("SuperSecret123", result.Detail);
            Assert.DoesNotContain("127.0.0.1", result.Detail);
        }

        [Fact]
        public void Malformed_connection_string_is_unhealthy()
        {
            var result = new DatabaseHealthCheck("this is not a connection string").Check();

            Assert.Equal(HealthStatus.Unhealthy, result.Status);
        }
    }
}
