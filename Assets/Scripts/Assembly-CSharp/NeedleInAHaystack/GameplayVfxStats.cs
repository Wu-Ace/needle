namespace NeedleInAHaystack
{
	public readonly struct GameplayVfxStats
	{
		public int Active { get; }

		public int Capacity { get; }

		public int Played { get; }

		public int DroppedByDistance { get; }

		public int DroppedByGlobalCap { get; }

		public int DroppedByEffectCap { get; }

		public int DroppedByQuality { get; }

		public int DroppedByRateLimit { get; }

		internal GameplayVfxStats(int active, int capacity, int played, int droppedByDistance, int droppedByGlobalCap, int droppedByEffectCap, int droppedByQuality, int droppedByRateLimit)
		{
			Active = active;
			Capacity = capacity;
			Played = played;
			DroppedByDistance = droppedByDistance;
			DroppedByGlobalCap = droppedByGlobalCap;
			DroppedByEffectCap = droppedByEffectCap;
			DroppedByQuality = droppedByQuality;
			DroppedByRateLimit = droppedByRateLimit;
		}
	}
}
