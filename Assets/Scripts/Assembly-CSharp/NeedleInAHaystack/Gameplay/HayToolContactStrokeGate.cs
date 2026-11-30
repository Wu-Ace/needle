using System.Collections.Generic;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class HayToolContactStrokeGate
	{
		private readonly HashSet<ulong> enteredClients = new HashSet<ulong>();

		public void Begin(ulong clientId)
		{
			enteredClients.Remove(clientId);
		}

		public bool TryEnter(ulong clientId)
		{
			return enteredClients.Add(clientId);
		}

		public void End(ulong clientId)
		{
			enteredClients.Remove(clientId);
		}

		public void Clear()
		{
			enteredClients.Clear();
		}
	}
}
