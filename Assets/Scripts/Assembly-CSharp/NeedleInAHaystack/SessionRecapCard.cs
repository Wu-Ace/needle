namespace NeedleInAHaystack
{
	public readonly struct SessionRecapCard
	{
		public EpilogueScene Scene { get; }

		public SessionRecapMomentKind Moment { get; }

		public string Text { get; }

		public ulong ActorClientId { get; }

		public SessionRecapCard(SessionRecapMomentKind moment, string text)
			: this(moment, text, ulong.MaxValue)
		{
		}

		public SessionRecapCard(SessionRecapMomentKind moment, string text, ulong actorClientId)
			: this(moment, text, actorClientId, EpilogueScene.None)
		{
		}

		public SessionRecapCard(SessionRecapMomentKind moment, string text, ulong actorClientId, EpilogueScene scene)
		{
			Moment = moment;
			ActorClientId = actorClientId;
			Scene = scene;
			Text = (string.IsNullOrWhiteSpace(text) ? string.Empty : text.Trim());
		}
	}
}
