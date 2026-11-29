using System;

namespace NeedleInAHaystack
{
	public static class RoyaleSession
	{
		public const int MaximumPlayers = 50;

		public const int AdminReserve = 3;

		public const int CoopMaximumPlayers = 6;

		public static bool IsDedicatedServer { get; private set; }

		public static bool IsActive { get; private set; }

		public static bool IsServerSession { get; private set; }

		public static DedicatedServerMode ServerMode { get; private set; }

		public static bool IsEndlessServer
		{
			get
			{
				if (IsDedicatedServer)
				{
					return ServerMode == DedicatedServerMode.Endless;
				}
				return false;
			}
		}

		public static int PlayerLimit
		{
			get
			{
				if (!IsServerSession && !IsActive)
				{
					return 6;
				}
				return Math.Clamp(ServerPlayerLimit, 2, 50);
			}
		}

		internal static int ServerPlayerLimit { get; set; } = 50;

		public static event Action<bool> ActiveChanged;

		internal static void MarkDedicatedServer(DedicatedServerMode mode)
		{
			IsDedicatedServer = true;
			ServerMode = mode;
			IsServerSession = true;
		}

		internal static void SetServerSession(bool joined)
		{
			IsServerSession = joined || IsDedicatedServer;
		}

		internal static void SetActive(bool active)
		{
			if (IsActive != active)
			{
				IsActive = active;
				ActiveChanged?.Invoke(active);
			}
		}
	}
}
