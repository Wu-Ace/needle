using System.Collections.Generic;
using System.Globalization;

namespace NeedleInAHaystack
{
	internal static class RoyaleOfficialServers
	{
		internal static readonly string[] Addresses = new string[1] { "62.83.10.25:27015" };

		internal static readonly (string Server, ushort QueryPort)[] QueryPorts = new (string, ushort)[1] { ("62.83.10.25:27015", 27016) };

		internal static List<(uint Address, ushort GamePort, ushort QueryPort)> QueryEndpoints()
		{
			List<(uint, ushort, ushort)> list = new List<(uint, ushort, ushort)>();
			(string, ushort)[] queryPorts = QueryPorts;
			for (int i = 0; i < queryPorts.Length; i++)
			{
				var (entry, num) = queryPorts[i];
				if (num != 0 && TryParse(entry, out var address, out var port) && port != 0 && IsOfficial(address, port))
				{
					list.Add((address, port, num));
				}
			}
			return list;
		}

		internal static bool IsOfficial(uint address, ushort gamePort)
		{
			return IsListed(Addresses, address, gamePort);
		}

		internal static bool IsListed(string[] entries, uint address, ushort gamePort)
		{
			if (address == 0 || entries == null)
			{
				return false;
			}
			for (int i = 0; i < entries.Length; i++)
			{
				if (TryParse(entries[i], out var address2, out var port) && address2 == address && (port == 0 || port == gamePort))
				{
					return true;
				}
			}
			return false;
		}

		internal static bool TryParse(string entry, out uint address, out ushort port)
		{
			address = 0u;
			port = 0;
			if (string.IsNullOrWhiteSpace(entry))
			{
				return false;
			}
			string text = entry.Trim();
			int num = text.IndexOf(':');
			if (num >= 0)
			{
				if (!ushort.TryParse(text.Substring(num + 1), NumberStyles.None, CultureInfo.InvariantCulture, out port) || port == 0)
				{
					return false;
				}
				text = text.Substring(0, num);
			}
			string[] array = text.Split('.');
			if (array.Length != 4)
			{
				return false;
			}
			string[] array2 = array;
			for (int i = 0; i < array2.Length; i++)
			{
				if (!byte.TryParse(array2[i], NumberStyles.None, CultureInfo.InvariantCulture, out var result))
				{
					return false;
				}
				address = (address << 8) | result;
			}
			return address != 0;
		}

		internal static string Format(uint address)
		{
			return ((address >> 24) & 0xFF).ToString(CultureInfo.InvariantCulture) + "." + ((address >> 16) & 0xFF).ToString(CultureInfo.InvariantCulture) + "." + ((address >> 8) & 0xFF).ToString(CultureInfo.InvariantCulture) + "." + (address & 0xFF).ToString(CultureInfo.InvariantCulture);
		}
	}
}
