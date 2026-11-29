namespace NeedleInAHaystack
{
	internal enum StreamerWebhookOutcome
	{
		Queued = 0,
		Listening = 1,
		Preflight = 2,
		BadRequest = 3,
		Forbidden = 4,
		NotFound = 5,
		BadMethod = 6,
		TooLarge = 7,
		RateLimited = 8
	}
}
