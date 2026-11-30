namespace NeedleInAHaystack
{
	public static class SnakeExposureRules
	{
		public const int RequiredClearChecks = 2;

		public const int RequiredOverlapFallbackClearChecks = 5;

		public static bool ShouldActivate(int supportedProbeCount, int totalProbeCount, bool overlapsCertifiedHay, int consecutiveClearChecks)
		{
			if (totalProbeCount <= 0 || supportedProbeCount > 0)
			{
				return false;
			}
			int num = (overlapsCertifiedHay ? 5 : 2);
			return consecutiveClearChecks >= num;
		}
	}
}
