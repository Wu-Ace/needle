using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal static class RobotVacuumIntakes
	{
		internal static readonly HayTool[] Receivers = new HayTool[3]
		{
			HayTool.Conveyor,
			HayTool.Shredder,
			HayTool.Generator
		};

		internal static readonly Vector3 GeneratorChuteDrop = new Vector3(0f, 0.8325f, -0.92f);

		private static readonly float[] ParkingAngles = new float[5] { 0f, 45f, -45f, 90f, -90f };

		internal const float NearParking = 1.2f;

		internal const float FarParking = 1.6f;

		internal static int ParkingAttempts => ParkingAngles.Length * 2;

		internal static bool IsReceiver(HayTool tool)
		{
			if (tool != HayTool.Conveyor && tool != HayTool.Shredder)
			{
				return tool == HayTool.Generator;
			}
			return true;
		}

		internal static bool IsIntake(HayTool tool)
		{
			if (tool != HayTool.Shredder)
			{
				return tool == HayTool.Generator;
			}
			return true;
		}

		internal static bool GeneratorTakesFuel(bool broken, int stored, int incoming, int level, bool fullGame)
		{
			if (!broken)
			{
				if (fullGame)
				{
					return FactoryPowerPolicy.CanAcceptFuel(stored, Mathf.Max(1, incoming), level);
				}
				return true;
			}
			return false;
		}

		internal static Vector3 IntakeOutward(Vector3 machinePosition, Vector3 machineForward, Vector3 release)
		{
			Vector3 vector = Vector3.ProjectOnPlane(release - machinePosition, Vector3.up);
			if (vector.sqrMagnitude >= 0.01f)
			{
				return vector.normalized;
			}
			vector = Vector3.ProjectOnPlane(machineForward, Vector3.up);
			if (!(vector.sqrMagnitude >= 0.0001f))
			{
				return Vector3.forward;
			}
			return vector.normalized;
		}

		internal static Vector3 ParkingOffset(Vector3 outward, int attempt)
		{
			int num = Mathf.Clamp(attempt, 0, ParkingAttempts - 1);
			float num2 = ((num < ParkingAngles.Length) ? 1.2f : 1.6f);
			return Quaternion.AngleAxis(ParkingAngles[num % ParkingAngles.Length], Vector3.up) * outward * num2;
		}
	}
}
