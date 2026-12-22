using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace PcGraph.Tests
{
    [TestClass]
    public sealed class NetTests
    {
        [TestMethod]
        public void PicksTheActiveAdapterWithAGateway()
        {
            Assert.AreEqual("lan", Net.Pick(new[]
            {
                new Adapter { Id = "virtual", IsUp = true, HasGateway = false, Traffic = 900 },
                new Adapter { Id = "unplugged", IsUp = false, HasGateway = true, Traffic = 800 },
                new Adapter { Id = "lan", IsUp = true, HasGateway = true, Traffic = 10 }
            }));
        }

        [TestMethod]
        public void PicksTheOneWithTheMostTraffic()
        {
            Assert.AreEqual("wifi", Net.Pick(new[]
            {
                new Adapter { Id = "lan", IsUp = true, HasGateway = true, Traffic = 10 },
                new Adapter { Id = "wifi", IsUp = true, HasGateway = true, Traffic = 20 }
            }));
        }

        [TestMethod]
        public void NoAdapterGivesNull() => Assert.IsNull(Net.Pick(new Adapter[0]));
    }
}
