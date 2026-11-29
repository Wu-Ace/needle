namespace NeedleInAHaystack
{
	internal readonly struct StreamerWebhookCall
	{
		public readonly int Key;

		public readonly int Count;

		public readonly string Viewer;

		public readonly string Gift;

		public StreamerWebhookCall(int key, int count, string viewer, string gift)
		{
			Key = key;
			Count = count;
			Viewer = viewer;
			Gift = gift;
		}
	}
}
