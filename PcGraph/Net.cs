using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using LibreHardwareMonitor.Hardware;

namespace PcGraph
{
    internal sealed class Adapter
    {
        public string Id { get; set; }

        public bool IsUp { get; set; }

        public bool HasGateway { get; set; }

        public long Traffic { get; set; }
    }

    /// <summary>Finds the network adapter that connects this PC to the internet.</summary>
    internal static class Net
    {
        /// <summary>Returns the library's identifier of the active adapter, or null if there is none.</summary>
        public static string FindActive()
        {
            var adapters = new List<Adapter>();
            foreach (NetworkInterface item in NetworkInterface.GetAllNetworkInterfaces())
            {
                try
                {
                    IPInterfaceStatistics traffic = item.GetIPStatistics();
                    adapters.Add(new Adapter
                    {
                        Id = item.Id,
                        IsUp = item.OperationalStatus == OperationalStatus.Up,
                        HasGateway = item.GetIPProperties().GatewayAddresses.Any(x => !IsEmpty(x.Address)),
                        Traffic = traffic.BytesReceived + traffic.BytesSent
                    });
                }
                catch (NetworkInformationException)
                {
                    // The adapter was removed in the meantime.
                }
            }

            string id = Pick(adapters);

            // The library escapes the braces of the ID, so let it build the identifier.
            return id == null ? null : new Identifier("nic", id).ToString();
        }

        internal static string Pick(IEnumerable<Adapter> adapters) =>
            adapters.Where(x => x.IsUp && x.HasGateway).OrderByDescending(x => x.Traffic).FirstOrDefault()?.Id;

        private static bool IsEmpty(IPAddress address) =>
            address.Equals(IPAddress.Any) || address.Equals(IPAddress.IPv6Any);
    }
}
