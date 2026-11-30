using System;
using System.Collections.Generic;
using NeedleInAHaystack.Gameplay;
using UnityEngine;

namespace NeedleInAHaystack
{
	internal sealed class MarketPresentationPolish
	{
		private sealed class DisplayState
		{
			public Transform Transform;

			public Vector3 Position;

			public Quaternion Rotation;

			public float Weight;
		}

		private sealed class AwningState
		{
			public Transform Transform;

			public Vector3 Position;

			public Quaternion Rotation;

			public float Phase;
		}

		private readonly List<DisplayState> displays = new List<DisplayState>();

		private readonly List<AwningState> awnings = new List<AwningState>();

		private readonly HashSet<int> knownDisplays = new HashSet<int>();

		private readonly HashSet<int> knownAwnings = new HashSet<int>();

		private readonly Dictionary<int, int> scannedBooths = new Dictionary<int, int>();

		private readonly List<Renderer> boothRenderers = new List<Renderer>(64);

		private readonly List<HayToolStationMarker> toolStations = new List<HayToolStationMarker>(24);

		private readonly List<HayGloveUpgradeStationMarker> gloveStations = new List<HayGloveUpgradeStationMarker>(4);

		private Transform machine;

		private Vector3 center;

		private bool hasCenter;

		public void SetMachine(Transform value)
		{
			machine = value;
		}

		public void Refresh()
		{
			HayToolStationMarker.CopyActiveStations(toolStations);
			Vector3 zero = Vector3.zero;
			int num = 0;
			for (int i = 0; i < toolStations.Count; i++)
			{
				HayToolStationMarker hayToolStationMarker = toolStations[i];
				if (hayToolStationMarker == null || !hayToolStationMarker.IsPurchaseDisplay)
				{
					continue;
				}
				Transform displayVisual = hayToolStationMarker.DisplayVisual;
				if (displayVisual != null)
				{
					zero += displayVisual.position;
					num++;
					if (knownDisplays.Add(displayVisual.GetInstanceID()))
					{
						displays.Add(new DisplayState
						{
							Transform = displayVisual,
							Position = displayVisual.localPosition,
							Rotation = displayVisual.localRotation
						});
					}
				}
				Transform transform = ((hayToolStationMarker.transform.parent != null) ? hayToolStationMarker.transform.parent : hayToolStationMarker.transform);
				int instanceID = transform.GetInstanceID();
				int hierarchyCount = transform.hierarchyCount;
				if (scannedBooths.TryGetValue(instanceID, out var value) && value == hierarchyCount)
				{
					continue;
				}
				scannedBooths[instanceID] = hierarchyCount;
				transform.GetComponentsInChildren(includeInactive: true, boothRenderers);
				for (int j = 0; j < boothRenderers.Count; j++)
				{
					Transform transform2 = boothRenderers[j].transform;
					string name = transform2.name;
					if ((name.IndexOf("awning", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("canopy", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("cloth", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("fabric", StringComparison.OrdinalIgnoreCase) >= 0) && knownAwnings.Add(transform2.GetInstanceID()))
					{
						awnings.Add(new AwningState
						{
							Transform = transform2,
							Position = transform2.localPosition,
							Rotation = transform2.localRotation,
							Phase = Hash01((uint)transform2.GetInstanceID()) * MathF.PI * 2f
						});
					}
				}
			}
			HayGloveUpgradeStationMarker.CopyActiveStations(gloveStations);
			for (int k = 0; k < gloveStations.Count; k++)
			{
				Transform transform3 = ((gloveStations[k] != null) ? gloveStations[k].DisplayVisual : null);
				if (!(transform3 == null))
				{
					zero += transform3.position;
					num++;
					if (knownDisplays.Add(transform3.GetInstanceID()))
					{
						displays.Add(new DisplayState
						{
							Transform = transform3,
							Position = transform3.localPosition,
							Rotation = transform3.localRotation
						});
					}
				}
			}
			if (num > 0)
			{
				center = zero / num;
				hasCenter = true;
			}
		}

		public bool TryGetCenter(out Vector3 value)
		{
			value = center;
			return hasCenter;
		}

		public void Tick(Vector3 listener, float windStrength, Transform audioAnchor)
		{
			HayToolStationMarker.TryGetLocalHovered(out var marker);
			HayGloveUpgradeStationMarker.TryGetLocalHovered(out var marker2);
			Transform transform = ((marker != null) ? marker.DisplayVisual : ((marker2 != null) ? marker2.DisplayVisual : null));
			bool reducedMotion = GameplayPresentationSettings.ReducedMotion;
			float unscaledDeltaTime = Time.unscaledDeltaTime;
			for (int num = displays.Count - 1; num >= 0; num--)
			{
				DisplayState displayState = displays[num];
				if (displayState.Transform == null)
				{
					displays.RemoveAt(num);
				}
				else
				{
					float target = ((!reducedMotion && displayState.Transform == transform) ? 1f : 0f);
					displayState.Weight = Mathf.MoveTowards(displayState.Weight, target, unscaledDeltaTime * 4.8f);
					float num2 = displayState.Weight * displayState.Weight * (3f - 2f * displayState.Weight);
					displayState.Transform.localPosition = displayState.Position + Vector3.up * (0.025f * num2);
					displayState.Transform.localRotation = displayState.Rotation * Quaternion.Euler(0f, Mathf.Sin(Time.unscaledTime * 1.5f) * 2.2f * num2, 0f);
				}
			}
			float num3 = WeatherHazardDirector.NormalizeWindForPresentation(windStrength);
			float num4 = (reducedMotion ? 0f : num3);
			for (int num5 = awnings.Count - 1; num5 >= 0; num5--)
			{
				AwningState awningState = awnings[num5];
				if (awningState.Transform == null)
				{
					awnings.RemoveAt(num5);
				}
				else
				{
					float num6 = Mathf.Sin(Time.unscaledTime * 1.35f + awningState.Phase) * 0.55f + Mathf.Sin(Time.unscaledTime * 2.17f + awningState.Phase * 0.7f) * 0.22f;
					awningState.Transform.localPosition = awningState.Position + Vector3.up * (num6 * num4 * 0.012f);
					awningState.Transform.localRotation = awningState.Rotation * Quaternion.Euler(num6 * num4 * 1.25f, 0f, num6 * num4 * 0.48f);
				}
			}
			bool flag = audioAnchor != null && hasCenter && (listener - center).sqrMagnitude <= 576f;
			GameplayEventSfx.SetWorldLoop(GameplaySfxEvent.MarketFabricRustle, audioAnchor, flag && num3 > 0.18f, num3 * 0.22f);
			_ = machine;
		}

		public void Reset()
		{
			for (int i = 0; i < displays.Count; i++)
			{
				DisplayState displayState = displays[i];
				if (!(displayState.Transform == null))
				{
					displayState.Transform.localPosition = displayState.Position;
					displayState.Transform.localRotation = displayState.Rotation;
				}
			}
			for (int j = 0; j < awnings.Count; j++)
			{
				AwningState awningState = awnings[j];
				if (!(awningState.Transform == null))
				{
					awningState.Transform.localPosition = awningState.Position;
					awningState.Transform.localRotation = awningState.Rotation;
				}
			}
		}

		private static float Hash01(uint value)
		{
			value ^= value >> 16;
			value *= 2146121005;
			value ^= value >> 15;
			value *= 2221713035u;
			value ^= value >> 16;
			return (float)(value & 0xFFFFFF) / 16777215f;
		}
	}
}
