namespace NeedleInAHaystack
{
	public readonly struct CrewRosterEntry
	{
		public ulong ClientId { get; }

		public string Name { get; }

		public bool Kickable { get; }

		public CrewRosterEntry(ulong clientId, string name, bool kickable)
		{
			ClientId = clientId;
			Name = name ?? string.Empty;
			Kickable = kickable;
		}
	}
}
