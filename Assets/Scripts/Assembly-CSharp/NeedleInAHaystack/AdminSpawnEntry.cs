namespace NeedleInAHaystack
{
	public readonly struct AdminSpawnEntry
	{
		public readonly int Argument;

		public readonly AdminSpawnCategory Category;

		public readonly string Label;

		public AdminSpawnEntry(int argument, AdminSpawnCategory category, string label)
		{
			Argument = argument;
			Category = category;
			Label = label;
		}
	}
}
