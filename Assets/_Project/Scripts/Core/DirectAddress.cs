using System;
using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace Chameleon.Core
{
    public static class DirectAddress
    {
        public const ushort DefaultPort = 7777;

        public static bool Parse(string input, out string host, out ushort port)
        {
            host = "";
            port = DefaultPort;
            var parts = (input ?? "").Trim().Split(':');
            if (parts.Length > 2 || parts[0].Length == 0 || parts[0].Length > 253) return false;
            if (parts.Length == 2 && (!ushort.TryParse(parts[1], out port) || port == 0)) return false;
            var labels = parts[0].Split('.');
            bool numeric = true;
            foreach (string part in labels)
            {
                if (part.Length == 0 || part.Length > 63 || part[0] == '-' || part[part.Length-1] == '-') return false;
                foreach (char c in part)
                {
                    if (c >= '0' && c <= '9') continue;
                    if (!(c >= 'A' && c <= 'Z' || c >= 'a' && c <= 'z' || c == '-')) return false;
                    numeric = false;
                }
            }
            if (numeric)
            {
                if (labels.Length != 4) return false;
                foreach (string part in labels)
                    if ((part.Length > 1 && part[0] == '0') || !byte.TryParse(part, out _)) return false;
                if (labels[0] == "0" || int.Parse(labels[0]) >= 224) return false;
            }
            host = parts[0];
            return true;
        }

        // A direct invitation is a routable address with an explicit port, not a room ID.
        public static bool TryInvitation(string input, ushort fallbackPort, out string endpoint)
        {
            endpoint = "";
            if (!Parse(input, out var host, out var port)) return false;
            if (input.IndexOf(':') < 0) port = fallbackPort;
            if (port == 0) return false;
            endpoint = host + ":" + port;
            return true;
        }

        // Enumerate only addresses assigned to this computer. Include virtual LAN adapters.
        public static List<(string Network, string Host)> Local()
        {
            var addresses = new List<(string Network, string Host)>();
            var seen = new HashSet<string>();
            try
            {
                foreach (var adapter in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (adapter.OperationalStatus != OperationalStatus.Up) continue;
                    foreach (var item in adapter.GetIPProperties().UnicastAddresses)
                    {
                        var ip = item.Address;
                        if (ip.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(ip)) continue;
                        string value = ip.ToString();
                        if (!value.StartsWith("169.254.", StringComparison.Ordinal) && seen.Add(value))
                            addresses.Add((adapter.Name, value));
                    }
                }
            }
            catch (NetworkInformationException) { }
            catch (NotSupportedException) { }
            addresses.Add(("Этот компьютер", "127.0.0.1"));
            return addresses;
        }
    }
}
