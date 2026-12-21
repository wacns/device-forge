using Xunit;

namespace DeviceForge.Core.Tests
{
    public class SmokeTests
    {
        [Fact]
        public void CoreCompiles() => Assert.Equal("DeviceForge.Core", CoreInfo.Name);
    }
}
