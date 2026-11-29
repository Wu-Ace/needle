namespace NeedleInAHaystack.Gameplay
{
	public readonly struct HayToolDefinition
	{
		public int Cost { get; }

		public int UnitsPerAction { get; }

		public int CellRadius { get; }

		public float CooldownSeconds { get; }

		public bool Constructable { get; }

		public HayToolDefinition(int cost, int unitsPerAction, int cellRadius, float cooldownSeconds, bool constructable = false)
		{
			Cost = cost;
			UnitsPerAction = unitsPerAction;
			CellRadius = cellRadius;
			CooldownSeconds = cooldownSeconds;
			Constructable = constructable;
		}

		public bool IsConstructedWorldObject(bool active)
		{
			return Constructable & active;
		}
	}
}
