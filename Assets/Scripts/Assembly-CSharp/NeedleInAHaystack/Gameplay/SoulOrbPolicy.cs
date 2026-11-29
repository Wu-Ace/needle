using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class SoulOrbPolicy
	{
		public const uint OneInHaystacks = 4u;

		public const float MovementMultiplier = 0.6f;

		public const float JumpVelocityMultiplier = 0.7746f;

		public const float EyeScale = 1.6f;

		public const float VoicePitch = 0.74f;

		public const float ThrowImpulseMultiplier = 0.45f;

		public const float Mass = 9f;

		public const float Diameter = 0.34f;

		internal const uint RollSalt = 1397708108u;

		internal const uint IdSalt = 1397708105u;

		private static readonly List<PhysicsPlayerController> players = new List<PhysicsPlayerController>(8);

		public static bool Enabled => false;

		public static bool AppliesToNewHeaps
		{
			get
			{
				if (Enabled && FullGameFeatures.Enabled)
				{
					return !RoyaleSession.IsActive;
				}
				return false;
			}
		}

		public static bool HeapHoldsOrb(int heapSeed)
		{
			return Mix((uint)(heapSeed ^ 0x534F554C)) % 4 == 0;
		}

		public static int EndlessHeapSeed(int layoutSeed, int generation, int batch)
		{
			return (int)Mix((uint)((layoutSeed * -1640531535) ^ (generation * -2048144777) ^ (batch * -1028477379) ^ 0x534F5549));
		}

		public static uint EndlessFindId(int layoutSeed, int generation, int batch)
		{
			return Mix((uint)(EndlessHeapSeed(layoutSeed, generation, batch) ^ 0x4F524249)) | 1;
		}

		public static bool IsHeldInHand(HaystackDirector director, PhysicsPlayerController player)
		{
			if (player != null)
			{
				return IsHeldInHand(director, player.OwnerClientId, player.IsCollapsed || player.IsDeveloperSpectator);
			}
			return false;
		}

		public static bool IsHeldInHand(HaystackDirector director, ulong clientId, bool knockedOut)
		{
			if (!knockedOut && Applies(director))
			{
				return director.GetEquippedTool(clientId) == HayTool.SoulOrb;
			}
			return false;
		}

		public static bool Applies(HaystackDirector director)
		{
			if (Enabled && director != null && director.IsSpawned && FullGameFeatures.Enabled && !director.IsRoyaleMatch)
			{
				return !RoyaleSession.IsActive;
			}
			return false;
		}

		public static float Movement(HaystackDirector director, PhysicsPlayerController player)
		{
			if (!IsHeldInHand(director, player))
			{
				return 1f;
			}
			return 0.6f;
		}

		public static float Jump(HaystackDirector director, PhysicsPlayerController player)
		{
			if (!IsHeldInHand(director, player))
			{
				return 1f;
			}
			return 0.7746f;
		}

		public static float RiderMovement(HaystackDirector director, ulong riderClientId)
		{
			if (!Applies(director))
			{
				return 1f;
			}
			PhysicsPlayerController physicsPlayerController = FindPlayer(riderClientId);
			if (!(physicsPlayerController != null) || !IsHeldInHand(director, physicsPlayerController))
			{
				return 1f;
			}
			return 0.6f;
		}

		internal static PhysicsPlayerController FindPlayer(ulong clientId)
		{
			PhysicsPlayerController.CopySpawnedPlayers(players);
			for (int i = 0; i < players.Count; i++)
			{
				if (players[i] != null && players[i].OwnerClientId == clientId)
				{
					return players[i];
				}
			}
			return null;
		}

		public static float Ease(float current, float target, float deltaTime)
		{
			return Mathf.MoveTowards(current, target, Mathf.Max(0f, deltaTime) * 5f);
		}

		internal static uint Mix(uint value)
		{
			value ^= value >> 16;
			value *= 2146121005;
			value ^= value >> 15;
			value *= 2221713035u;
			value ^= value >> 16;
			return value;
		}
	}
}
