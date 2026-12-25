using System.Collections.Generic;
using System.Linq;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using TrackTycoon.Gameplay.Texts;

namespace TrackTycoon.Player.Screens
{
    /// <summary>The addresses of this computer in its own network. Asks only this computer; nothing is sent.</summary>
    static class MyAddress
    {
        /// <summary>What the others have to type in; more than one when the computer is in several networks.</summary>
        public static string Write(ushort port, ushort usualPort)
        {
            List<string> all = Find();
            return all.Count > 0
                ? string.Join(", ", all.Select(address => port == usualPort ? address : $"{address}:{port}"))
                : GameText.Of("room.no-network");
        }

        static List<string> Find()
        {
            try
            {
                return NetworkInterface.GetAllNetworkInterfaces()
                    .Where(network => network.OperationalStatus == OperationalStatus.Up && network.NetworkInterfaceType != NetworkInterfaceType.Loopback)
                    .Select(network => network.GetIPProperties())
                    // Without a way out it belongs to a virtual machine or to nothing at all.
                    .Where(properties => properties.GatewayAddresses.Count > 0)
                    .SelectMany(properties => properties.UnicastAddresses)
                    .Where(address => address.Address.AddressFamily == AddressFamily.InterNetwork)
                    .Select(address => address.Address.ToString())
                    .Distinct()
                    .ToList();
            }
            catch (NetworkInformationException)
            {
                return new List<string>();
            }
        }
    }
}
