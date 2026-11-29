using System;
using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class CranePolicy
	{
		public readonly struct CraneSpot
		{
			public readonly uint Id;

			public readonly Vector3 Foot;

			public readonly bool HasPickup;

			public readonly bool HasDrop;

			public CraneSpot(uint id, Vector3 foot, bool hasPickup, bool hasDrop)
			{
				Id = id;
				Foot = foot;
				HasPickup = hasPickup;
				HasDrop = hasDrop;
			}

			public bool Has(HayTool kind)
			{
				if (kind != HayTool.CranePickupMarker)
				{
					return HasDrop;
				}
				return HasPickup;
			}
		}

		public const int MaxHaul = 7;

		public const int MaxSpeed = 7;

		public const int MaxReach = 5;

		public const int MaxHeight = 5;

		public const int MaxAutomation = 1;

		public const float ModelScale = 0.7f;

		public const float MinTrolley = 4f;

		public const float TrolleyAboveMastTop = 3.2f;

		public const float JibAboveMastTop = 4f;

		public const float NaturalJibLength = 26f;

		public static readonly Vector3 SeatLocal = new Vector3(2.05f, 0.32f, 1.25f);

		public static readonly Vector3 ExitLocal = new Vector3(3.1f, 0f, -1.2f);

		public static readonly Vector3 PlacementSize = new Vector3(3.8f, 5f, 3.8f);

		public static readonly Vector3 MarkerPlacementSize = new Vector3(0.6f, 1.2f, 0.6f);

		public const float TypicalHayDensity = 330f;

		public const float SlewDegreesPerSecond = 16f;

		public const float TrolleyMetresPerSecond = 3.5f;

		public const float HoistMetresPerSecond = 4.5f;

		public const float GrabCloseSeconds = 1.1f;

		public const float GrabOpenSeconds = 0.7f;

		public const float DrivenSendSeconds = 0.05f;

		public const byte PhaseRest = 20;

		public const byte PhaseManual = 21;

		public const byte PhaseRaise = 22;

		public const byte PhaseToPickup = 23;

		public const byte PhaseLower = 24;

		public const byte PhaseGrab = 25;

		public const byte PhaseLift = 26;

		public const byte PhaseToDrop = 27;

		public const byte PhaseLowerToDrop = 28;

		public const byte PhaseRelease = 29;

		public const byte PhasePaused = 30;

		public const uint PauseNone = 0u;

		public const uint PauseNoPower = 1u;

		public const uint PauseNoPickupMarker = 2u;

		public const uint PauseNoDropMarker = 3u;

		public const uint PausePickupOutOfReach = 4u;

		public const uint PauseDropOutOfReach = 5u;

		public const uint PauseNoHay = 6u;

		public const uint PauseDropFull = 7u;

		public const uint PauseTooTall = 8u;

		public const float TravelClearance = 2.5f;

		public const float ReleaseHeight = 1.2f;

		public const int PickupSamples = 7;

		public const int BitePieces = 6000;

		public const int MaxBitesPerGrab = 10;

		private static readonly Color[] LinkColors = new Color[6]
		{
			new Color(0.95f, 0.55f, 0.12f),
			new Color(0.16f, 0.72f, 0.86f),
			new Color(0.86f, 0.3f, 0.72f),
			new Color(0.5f, 0.82f, 0.22f),
			new Color(0.97f, 0.82f, 0.2f),
			new Color(0.55f, 0.4f, 0.9f)
		};

		public static readonly Color UnlinkedColor = new Color(0.55f, 0.55f, 0.55f);

		public static bool Enabled => false;

		public static bool IsMarker(HayTool tool)
		{
			if (tool != HayTool.CranePickupMarker)
			{
				return tool == HayTool.CraneDropMarker;
			}
			return true;
		}

		public static bool IsCranePart(HayTool tool)
		{
			if (tool != HayTool.Crane)
			{
				return IsMarker(tool);
			}
			return true;
		}

		public static int GrabPieces(int haul)
		{
			return 6000 + 2000 * Mathf.Clamp(haul, 0, 7);
		}

		public static float SpeedMultiplier(int speed)
		{
			return 1f + 0.2f * (float)Mathf.Clamp(speed, 0, 7);
		}

		public static float Reach(int reach)
		{
			return 16f + 5f * (float)Mathf.Clamp(reach, 0, 5);
		}

		public static float HookHeight(int height)
		{
			return 20f + 7f * (float)Mathf.Clamp(height, 0, 5);
		}

		public static float GrabRadius(int haul)
		{
			return Mathf.Pow((float)GrabPieces(haul) / 330f / 4.1783185f, 1f / 3f);
		}

		public static float GrabHeight(int haul)
		{
			return GrabRadius(haul) * 1.2f;
		}

		public static float MinDrop(int haul)
		{
			return 1.6f + GrabHeight(haul);
		}

		public static float MaxDrop(int height)
		{
			return HookHeight(height) + 0.5f;
		}

		public static Quaternion Frame(Transform crane)
		{
			if (!(crane != null))
			{
				return Quaternion.identity;
			}
			return Quaternion.Euler(0f, crane.eulerAngles.y, 0f);
		}

		public static Vector3 JibDirection(Quaternion frame, float yaw)
		{
			return frame * (Quaternion.Euler(0f, yaw, 0f) * Vector3.forward);
		}

		public static Vector3 TrolleyPoint(Vector3 foot, Quaternion frame, Vector3 pose, int height)
		{
			return foot + JibDirection(frame, pose.x) * pose.y + Vector3.up * HookHeight(height);
		}

		public static Vector3 GrabBottom(Vector3 foot, Quaternion frame, Vector3 pose, int height)
		{
			return TrolleyPoint(foot, frame, pose, height) - Vector3.up * pose.z;
		}

		public static Pose Seat(Vector3 foot, Quaternion frame, float yaw, int height)
		{
			Quaternion quaternion = frame * Quaternion.Euler(0f, yaw, 0f);
			return new Pose(foot + Vector3.up * (HookHeight(height) - 3.2f) + quaternion * SeatLocal, quaternion);
		}

		public static Vector3 DefaultPose(int haul)
		{
			return new Vector3(0f, 8f, MinDrop(haul));
		}

		public static Vector3 NormalizePose(Vector3 pose, int haul, int reach, int height)
		{
			if (!IsFinite(pose) || (pose.y <= 0f && pose.z <= 0f))
			{
				pose = DefaultPose(haul);
			}
			return new Vector3(Mathf.Repeat(pose.x, 360f), Mathf.Clamp(pose.y, 4f, Reach(reach)), Mathf.Clamp(pose.z, MinDrop(haul), Mathf.Max(MinDrop(haul), MaxDrop(height))));
		}

		public static Vector3 Lerp(Vector3 from, Vector3 to, float t)
		{
			return new Vector3(Mathf.Repeat(Mathf.LerpAngle(from.x, to.x, t), 360f), Mathf.Lerp(from.y, to.y, t), Mathf.Lerp(from.z, to.z, t));
		}

		public static Vector3 PoseAt(in AutomationFlightState state, double now)
		{
			float num = ((state.Duration > 0f) ? Mathf.Clamp01((float)((now - state.Started) / (double)state.Duration)) : 1f);
			return Lerp(state.From, state.To, (state.Phase == 21) ? num : Mathf.SmoothStep(0f, 1f, num));
		}

		public static float ClosureAt(in AutomationFlightState state, double now)
		{
			float num = ((state.Duration > 0f) ? Mathf.Clamp01((float)((now - state.Started) / (double)state.Duration)) : 1f);
			if (state.Phase == 25)
			{
				return num;
			}
			if (state.Phase == 29)
			{
				return 1f - num;
			}
			return Mathf.Clamp01(state.Lift);
		}

		public static float MoveSeconds(Vector3 from, Vector3 to, float speed)
		{
			speed = Mathf.Max(0.1f, speed);
			float a = Mathf.Abs(Mathf.DeltaAngle(from.x, to.x)) / (16f * speed);
			float b = Mathf.Abs(to.y - from.y) / (3.5f * speed);
			return Mathf.Max(0.3f, 1.25f * Mathf.Max(a, b) + 0.2f);
		}

		public static float HoistSeconds(float fromDrop, float toDrop, float speed)
		{
			return Mathf.Max(0.3f, 1.25f * Mathf.Abs(toDrop - fromDrop) / (4.5f * Mathf.Max(0.1f, speed)) + 0.15f);
		}

		public static float GrabSeconds(float speed)
		{
			return 1.1f / Mathf.Max(0.1f, speed);
		}

		public static float ReleaseSeconds(float speed)
		{
			return 0.7f / Mathf.Max(0.1f, speed);
		}

		public static Vector3 StepDriven(Vector3 pose, Vector3 input, float dt, int haul, int speed, int reach, int height, float floorDrop)
		{
			float num = SpeedMultiplier(speed);
			dt = Mathf.Clamp(dt, 0f, 0.25f);
			input = new Vector3(Mathf.Clamp(input.x, -1f, 1f), Mathf.Clamp(input.y, -1f, 1f), Mathf.Clamp(input.z, -1f, 1f));
			pose.x += input.x * 16f * num * dt;
			pose.y += input.y * 3.5f * num * dt;
			pose.z -= input.z * 4.5f * num * dt;
			pose = NormalizePose(pose, haul, reach, height);
			if (float.IsFinite(floorDrop))
			{
				pose.z = Mathf.Max(MinDrop(haul), Mathf.Min(pose.z, floorDrop));
			}
			return pose;
		}

		public static Vector3 LimitDrivenStep(Vector3 from, Vector3 wanted, float elapsed, int haul, int speed, int reach, int height)
		{
			float num = SpeedMultiplier(speed) * 1.6f;
			elapsed = Mathf.Clamp(elapsed, 0.02f, 0.5f);
			wanted = NormalizePose(wanted, haul, reach, height);
			float num2 = 16f * num * elapsed + 1f;
			float num3 = 3.5f * num * elapsed + 0.1f;
			float num4 = 4.5f * num * elapsed + 0.1f;
			return NormalizePose(new Vector3(from.x + Mathf.Clamp(Mathf.DeltaAngle(from.x, wanted.x), 0f - num2, num2), from.y + Mathf.Clamp(wanted.y - from.y, 0f - num3, num3), from.z + Mathf.Clamp(wanted.z - from.z, 0f - num4, num4)), haul, reach, height);
		}

		public static bool IsCranePhase(byte phase)
		{
			if (phase >= 20)
			{
				return phase <= 30;
			}
			return false;
		}

		public static bool IsWorking(byte phase)
		{
			if (phase >= 22)
			{
				return phase <= 29;
			}
			return false;
		}

		public static double PauseRetrySeconds(uint reason)
		{
			if (reason != 6 && reason != 7)
			{
				return 2.0;
			}
			return 4.0;
		}

		public static Vector3 PickupSample(Vector3 marker, int index, float grabRadius)
		{
			index = Mathf.Clamp(index, 0, 6);
			if (index == 0)
			{
				return marker;
			}
			float f = (float)(index - 1) * MathF.PI * 2f / 6f;
			return marker + new Vector3(Mathf.Cos(f), 0f, Mathf.Sin(f)) * grabRadius * 1.1f;
		}

		public static Vector3 PoseOver(Vector3 foot, Quaternion frame, Vector3 point, float drop)
		{
			Vector3 vector = Quaternion.Inverse(frame) * (point - foot);
			vector.y = 0f;
			return new Vector3(Mathf.Repeat((vector.sqrMagnitude > 0.0001f) ? (Mathf.Atan2(vector.x, vector.z) * 57.29578f) : 0f, 360f), vector.magnitude, drop);
		}

		public static float FlatDistance(Vector3 foot, Vector3 point)
		{
			float num = point.x - foot.x;
			float num2 = point.z - foot.z;
			return Mathf.Sqrt(num * num + num2 * num2);
		}

		public static bool InReach(Vector3 foot, Vector3 point, int reach)
		{
			float num = FlatDistance(foot, point);
			if (num >= 3.75f)
			{
				return num <= Reach(reach) + 0.25f;
			}
			return false;
		}

		public static Vector3 EncodeLink(uint craneId)
		{
			if (craneId != 0)
			{
				return new Vector3(craneId & 0xFFFF, craneId >> 16, 1f);
			}
			return Vector3.zero;
		}

		public static uint DecodeLink(Vector3 encoded)
		{
			if (!IsFinite(encoded) || encoded.z < 0.5f)
			{
				return 0u;
			}
			float num = Mathf.Round(encoded.x);
			float num2 = Mathf.Round(encoded.y);
			if (num < 0f || num > 65535f || num2 < 0f || num2 > 65535f)
			{
				return 0u;
			}
			return (uint)num | ((uint)num2 << 16);
		}

		public static Vector3 EncodeCraneSettings(bool automatic)
		{
			return new Vector3(automatic ? 1f : 0f, 0f, 0f);
		}

		public static bool DecodeAutomatic(Vector3 encoded)
		{
			if (IsFinite(encoded))
			{
				return encoded.x > 0.5f;
			}
			return false;
		}

		public static uint ChooseCrane(IReadOnlyList<CraneSpot> cranes, Vector3 marker, HayTool kind, int reach)
		{
			uint num = 0u;
			float num2 = float.PositiveInfinity;
			if (cranes == null)
			{
				return num;
			}
			for (int i = 0; i < cranes.Count; i++)
			{
				CraneSpot craneSpot = cranes[i];
				if (craneSpot.Id != 0 && !craneSpot.Has(kind) && InReach(craneSpot.Foot, marker, reach))
				{
					float num3 = FlatDistance(craneSpot.Foot, marker);
					if (num3 < num2 - 0.001f || (Mathf.Abs(num3 - num2) <= 0.001f && craneSpot.Id < num))
					{
						num = craneSpot.Id;
						num2 = num3;
					}
				}
			}
			return num;
		}

		public static uint NextCrane(IReadOnlyList<CraneSpot> cranes, Vector3 marker, uint current, int reach)
		{
			List<(float, uint)> list = new List<(float, uint)>();
			if (cranes != null)
			{
				foreach (CraneSpot crane in cranes)
				{
					if (crane.Id != 0 && InReach(crane.Foot, marker, reach))
					{
						list.Add((FlatDistance(crane.Foot, marker), crane.Id));
					}
				}
			}
			if (list.Count == 0)
			{
				return 0u;
			}
			list.Sort(((float distance, uint id) a, (float distance, uint id) b) => (a.distance == b.distance) ? a.id.CompareTo(b.id) : a.distance.CompareTo(b.distance));
			int num = list.FindIndex(((float distance, uint id) entry) => entry.id == current);
			return list[(num + 1) % list.Count].Item2;
		}

		public static Color LinkColor(uint craneId)
		{
			if (craneId != 0)
			{
				return LinkColors[craneId % (uint)LinkColors.Length];
			}
			return UnlinkedColor;
		}

		internal static string PauseText(uint reason)
		{
			return reason switch
			{
				1u => "No electricity. Connect a fueled generator.", 
				2u => "Place the crane's pickup marker on the haystack", 
				3u => "Place the crane's drop marker on a belt, hopper or shredder", 
				4u => "The pickup marker is out of the crane's reach", 
				5u => "The drop marker is out of the crane's reach", 
				6u => "No hay at the pickup marker", 
				7u => "The drop spot is full", 
				8u => "The hay is too high for this crane: upgrade its height", 
				_ => string.Empty, 
			};
		}

		internal static string LineEffect(int category, int level, int next)
		{
			return category switch
			{
				53 => EconomyDisplay.HayText("Hay per grab: {0} / {1}", GrabPieces(level), GrabPieces(next)), 
				54 => GameLocalization.Format("Crane speed: {0:0}% / {1:0}%", 100f * SpeedMultiplier(level), 100f * SpeedMultiplier(next)), 
				55 => GameLocalization.Format("Reach: {0:0.#} m / {1:0.#} m", Reach(level), Reach(next)), 
				56 => GameLocalization.Format("Hook height: {0:0} m / {1:0} m", HookHeight(level), HookHeight(next)), 
				57 => GameLocalization.Text((level > 0) ? "Cranes work on their own between their markers" : "Gives each crane a pickup marker and a drop marker to work between on its own"), 
				_ => string.Empty, 
			};
		}

		internal static bool IsFinite(Vector3 value)
		{
			if (float.IsFinite(value.x) && float.IsFinite(value.y))
			{
				return float.IsFinite(value.z);
			}
			return false;
		}
	}
}
