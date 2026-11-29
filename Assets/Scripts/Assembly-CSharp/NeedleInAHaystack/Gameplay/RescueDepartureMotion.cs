using System;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class RescueDepartureMotion
	{
		public const float EntryStart = 1.2f;

		public static float RopeLength(int crew)
		{
			return Mathf.Max(5.8f, (float)(Mathf.Clamp(crew, 1, 6) - 1) * 2.35f + 5.8f);
		}

		public static float EntryDuration(HelicopterRescueSettings settings)
		{
			return Mathf.Clamp(settings.DepartureEntrySeconds, 0f, Mathf.Max(0f, settings.DepartureSeconds - 1.2f - 2f));
		}

		public static float EntryEnd(HelicopterRescueSettings settings)
		{
			return 1.2f + EntryDuration(settings);
		}

		public static Pose Helicopter(HelicopterRescueSettings settings, float age)
		{
			float num = age * Mathf.Max(0.2f, settings.DepartureMotionSpeed);
			Vector3 a = new Vector3(Mathf.Sin(num * 0.72f) + 0.18f * Mathf.Sin(num * 1.61f), Mathf.Sin(num * 0.93f), Mathf.Sin(num * 0.53f + 0.8f));
			Vector3 a2 = new Vector3(Mathf.Sin(num * 0.83f), Mathf.Sin(num * 0.39f), Mathf.Sin(num * 0.67f + 0.45f));
			float num2 = EntryDuration(settings);
			float num3 = ((num2 <= 0.001f) ? 1f : Mathf.Clamp01((age - 1.2f) / num2));
			float num4 = 1f - num3 * num3 * num3 * (num3 * (num3 * 6f - 15f) + 10f);
			return new Pose(Vector3.up * settings.HoverHeight + Vector3.Scale(a, settings.DepartureDrift) + settings.DepartureEntryOffset * num4, Quaternion.Euler(Vector3.Scale(a2, settings.DepartureTilt) + settings.DepartureEntryTilt * num4));
		}

		public static Quaternion Rider(HelicopterRescueSettings settings, Vector3 ropeUp, float age, int slot)
		{
			float num = age * Mathf.Max(0.2f, settings.DepartureMotionSpeed);
			float num2 = (float)slot * 0.73f;
			Quaternion to = ((ropeUp.sqrMagnitude > 0.5f) ? Quaternion.FromToRotation(Vector3.up, ropeUp) : Quaternion.identity);
			to = Quaternion.RotateTowards(Quaternion.identity, to, 18f);
			float departureCrewSway = settings.DepartureCrewSway;
			Vector3 vector = Helicopter(settings, age).rotation * Vector3.forward;
			float num3 = Mathf.Atan2(vector.x, vector.z) * 57.29578f;
			return to * Quaternion.Euler(Mathf.Sin(num * 0.92f + num2) * departureCrewSway * 0.55f, num3 + settings.RiderFacing(slot) + Mathf.Sin(num * 0.55f + num2) * departureCrewSway * 0.55f, Mathf.Sin(num * 0.76f + num2) * departureCrewSway);
		}

		public static Pose RiderBody(HelicopterRescueSettings settings, RescueRopePhysics rope, float length, float age, int order, int slot, HayHeldPresentationProfile pose)
		{
			float fraction = 1f - (float)order * 2.35f / length;
			Quaternion quaternion = Quaternion.Euler(pose.ObserverBodyEuler);
			Quaternion quaternion2 = Rider(settings, rope.UpAt(fraction), age, slot) * quaternion;
			Vector3 vector = Quaternion.Inverse(quaternion) * (pose.ObserverPosition - pose.ObserverBodyPosition);
			return new Pose(rope.At(fraction) - quaternion2 * vector, quaternion2);
		}

		public static Pose Camera(HelicopterRescueSettings settings, int crew, float age, float aspect)
		{
			float num = settings.HoverHeight + settings.RopeAnchorHeight - RopeLength(crew) - 2f;
			float num2 = settings.HoverHeight + 7f;
			float num3 = (num + num2) * 0.5f;
			float f = Mathf.Clamp(settings.DepartureFieldOfView, 25f, 80f) * 0.5f * (MathF.PI / 180f);
			float num4 = Mathf.Max(27f, (num2 - num) * 1.5f, 12f / (Mathf.Tan(f) * Mathf.Max(0.5f, aspect)));
			num4 *= Mathf.Clamp(settings.DepartureCameraDistance, 0.5f, 2f);
			float t = Mathf.Clamp01(age / Mathf.Max(5f, settings.DepartureSeconds));
			float f2 = Mathf.Lerp(settings.DepartureCameraOrbit.x, settings.DepartureCameraOrbit.y, t) * (MathF.PI / 180f);
			float num5 = ((settings.ForestTerrain != null) ? settings.ForestCameraLift : 0f);
			Vector3 vector = new Vector3(Mathf.Sin(f2) * num4, num3 + settings.DepartureCameraHeight + num5, Mathf.Cos(f2) * num4) + settings.DepartureCameraPositionOffset;
			vector += new Vector3(Mathf.Sin(age * 0.37f), Mathf.Sin(age * 0.51f) * 0.45f, Mathf.Cos(age * 0.29f)) * settings.DepartureCameraDrift;
			Vector3 forward = Vector3.up * num3 + settings.DepartureCameraTargetOffset - vector;
			return new Pose(vector, (forward.sqrMagnitude > 0.001f) ? Quaternion.LookRotation(forward) : Quaternion.identity);
		}

		public static void ApplyCamera(Camera camera, HelicopterRescueSettings settings, int crew, float age, float aspect)
		{
			Pose pose = Camera(settings, crew, age, aspect);
			camera.rect = new Rect(0f, 0f, 1f, 1f);
			camera.orthographic = false;
			camera.usePhysicalProperties = false;
			camera.lensShift = Vector2.zero;
			camera.fieldOfView = settings.DepartureFieldOfView;
			camera.aspect = aspect;
			camera.ResetProjectionMatrix();
			camera.ResetWorldToCameraMatrix();
			camera.transform.SetLocalPositionAndRotation(pose.position, pose.rotation);
		}
	}
}
