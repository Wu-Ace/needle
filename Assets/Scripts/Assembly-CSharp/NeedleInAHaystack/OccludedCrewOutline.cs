using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack
{
	internal static class OccludedCrewOutline
	{
		private static readonly List<PhysicsPlayerController> players = new List<PhysicsPlayerController>();

		private static readonly List<SkinnedMeshRenderer> scratch = new List<SkinnedMeshRenderer>();

		private static readonly List<Renderer> renderers = new List<Renderer>();

		private static Camera cachedCamera;

		private static float refreshAt;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void Reset()
		{
			players.Clear();
			scratch.Clear();
			renderers.Clear();
			cachedCamera = null;
			refreshAt = 0f;
		}

		internal static bool TryGet(Camera camera, out IReadOnlyList<Renderer> result)
		{
			result = renderers;
			if (FullGameFeatures.Enabled && !(camera == null) && camera.cameraType == CameraType.Game)
			{
				LocalPauseSettingsService instance = LocalPauseSettingsService.Instance;
				if ((object)instance == null || instance.EffectiveSettings?.playerOutlines != false)
				{
					PhysicsPlayerController.CopySpawnedPlayers(players);
					PhysicsPlayerController physicsPlayerController = null;
					foreach (PhysicsPlayerController player in players)
					{
						if (player.IsOwner && player.ViewCamera == camera)
						{
							physicsPlayerController = player;
							break;
						}
					}
					if (physicsPlayerController == null)
					{
						return false;
					}
					if (cachedCamera != camera || Time.unscaledTime >= refreshAt)
					{
						cachedCamera = camera;
						refreshAt = Time.unscaledTime + 0.25f;
						renderers.Clear();
						foreach (PhysicsPlayerController player2 in players)
						{
							if (player2 == physicsPlayerController || player2.gameObject.scene != physicsPlayerController.gameObject.scene)
							{
								continue;
							}
							scratch.Clear();
							player2.GetComponentsInChildren(includeInactive: false, scratch);
							foreach (SkinnedMeshRenderer item in scratch)
							{
								if (item.enabled && !item.forceRenderingOff && (camera.cullingMask & (1 << item.gameObject.layer)) != 0 && item.GetComponentInParent<HandheldItem>() == null)
								{
									renderers.Add(item);
								}
							}
						}
					}
					return renderers.Count > 0;
				}
			}
			return false;
		}
	}
}
