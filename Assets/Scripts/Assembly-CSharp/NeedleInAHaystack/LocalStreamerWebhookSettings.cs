using System;

namespace NeedleInAHaystack
{
	[Serializable]
	public sealed class LocalStreamerWebhookSettings
	{
		public const int DefaultPort = 21480;

		public const int MinimumPort = 1024;

		public const int MaximumPort = 65535;

		public bool enabled;

		public int port = 21480;

		public string token = string.Empty;

		public bool showViewerNames = true;

		public LocalStreamerWebhookSettings Clone()
		{
			return (LocalStreamerWebhookSettings)MemberwiseClone();
		}

		public void Normalize()
		{
			if (port < 1024 || port > 65535)
			{
				port = 21480;
			}
			if (!StreamerWebhook.IsValidToken(token))
			{
				token = StreamerWebhook.NewToken();
			}
		}

		public bool SameConnection(LocalStreamerWebhookSettings other)
		{
			if (other != null && enabled == other.enabled && port == other.port)
			{
				return string.Equals(token, other.token, StringComparison.Ordinal);
			}
			return false;
		}
	}
}
