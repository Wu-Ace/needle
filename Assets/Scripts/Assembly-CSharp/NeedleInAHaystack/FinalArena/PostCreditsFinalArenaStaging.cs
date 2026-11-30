namespace NeedleInAHaystack.FinalArena
{
	public readonly struct PostCreditsFinalArenaStaging
	{
		public ulong FinderClientId { get; }

		public string FinderDisplayName { get; }

		public string CreditsPayload { get; }

		public float CreditsDurationSeconds { get; }

		internal PostCreditsFinalArenaStaging(ulong finderClientId, string finderDisplayName, string creditsPayload, float creditsDurationSeconds)
		{
			FinderClientId = finderClientId;
			FinderDisplayName = finderDisplayName;
			CreditsPayload = creditsPayload;
			CreditsDurationSeconds = creditsDurationSeconds;
		}
	}
}
