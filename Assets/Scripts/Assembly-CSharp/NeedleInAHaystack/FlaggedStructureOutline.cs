using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack
{
	internal static class FlaggedStructureOutline
	{
		internal static readonly Color WarningColor = new Color(1f, 0.16f, 0.12f, 1f);

		internal const float ShowSeconds = 30f;

		internal const float FadeSeconds = 2f;

		private const int MaximumRenderers = 1024;

		private static readonly List<Renderer> renderers = new List<Renderer>();

		private static readonly List<Renderer> scratch = new List<Renderer>();

		private static float until = -1f;

		private static readonly List<PhysicsPlayerController> players = new List<PhysicsPlayerController>();

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void Reset()
		{
			renderers.Clear();
			scratch.Clear();
			until = -1f;
		}

		internal static void Show(IEnumerable<Component> structures)
		{
			renderers.Clear();
			if (structures != null)
			{
				foreach (Component structure in structures)
				{
					if (structure == null)
					{
						continue;
					}
					scratch.Clear();
					structure.GetComponentsInChildren(includeInactive: false, scratch);
					foreach (Renderer item in scratch)
					{
						if ((item is MeshRenderer || item is SkinnedMeshRenderer) && item.enabled && !item.forceRenderingOff && renderers.Count < 1024)
						{
							renderers.Add(item);
						}
					}
				}
			}
			scratch.Clear();
			until = ((renderers.Count > 0) ? (Time.unscaledTime + 30f) : (-1f));
		}

		internal static void Clear()
		{
			renderers.Clear();
			until = -1f;
		}

		internal static bool TryGet(Camera camera, out IReadOnlyList<Renderer> result, out Color color)
		{
			result = renderers;
			color = WarningColor;
			if (renderers.Count == 0)
			{
				return false;
			}
			float num = until - Time.unscaledTime;
			if (num <= 0f)
			{
				Clear();
				return false;
			}
			if (camera == null || camera.cameraType != CameraType.Game || !IsLocalView(camera))
			{
				return false;
			}
			for (int num2 = renderers.Count - 1; num2 >= 0; num2--)
			{
				if (renderers[num2] == null || !renderers[num2].gameObject.activeInHierarchy)
				{
					renderers.RemoveAt(num2);
				}
			}
			color.a = Mathf.Clamp01(num / 2f);
			return renderers.Count > 0;
		}

		private static bool IsLocalView(Camera camera)
		{
			PhysicsPlayerController.CopySpawnedPlayers(players);
			bool result = false;
			foreach (PhysicsPlayerController player in players)
			{
				if (player != null && player.IsOwner && player.ViewCamera == camera)
				{
					result = true;
					break;
				}
			}
			players.Clear();
			return result;
		}
	}
}
