namespace NeedleInAHaystack.Gameplay
{
	public readonly struct PlaneFlybyPackagePlan
	{
		public double DropAtSeconds { get; }

		public float LandingAngleRadians { get; }

		public float LandingRadius01 { get; }

		public float RouteAngleRadians { get; }

		public PlaneFlybyPayloadKind Payload { get; }

		public uint FindId { get; }

		public PlaneFlybyPackagePlan(double dropAtSeconds, float landingAngleRadians, float landingRadius01, float routeAngleRadians, PlaneFlybyPayloadKind payload, uint findId)
		{
			DropAtSeconds = dropAtSeconds;
			LandingAngleRadians = landingAngleRadians;
			LandingRadius01 = landingRadius01;
			RouteAngleRadians = routeAngleRadians;
			Payload = payload;
			FindId = findId;
		}
	}
}
