namespace NeedleInAHaystack.Gameplay
{
	public readonly struct HayCapacityPresentation
	{
		public int Percent { get; }

		public bool Warm { get; }

		public bool JustReachedFull { get; }

		public float PulseScale { get; }

		internal HayCapacityPresentation(int percent, bool warm, bool justReachedFull, float pulseScale)
		{
			Percent = percent;
			Warm = warm;
			JustReachedFull = justReachedFull;
			PulseScale = pulseScale;
		}
	}
}
