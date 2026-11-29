using UnityEngine;

namespace NeedleInAHaystack
{
	internal sealed class RoyaleCrateParachute : MonoBehaviour
	{
		private const float FadeSeconds = 0.8f;

		private const float Gap = 0.2f;

		private HandheldItem crate;

		private float landsAt;

		private float fadeFrom = -1f;

		private Vector3 fullScale;

		private Vector3 centreOffset;

		private float bottomOffset;

		private Quaternion heading;

		internal void Configure(HandheldItem item, float descentSeconds)
		{
			crate = item;
			landsAt = Time.unscaledTime + Mathf.Max(0.5f, descentSeconds);
			fullScale = base.transform.localScale;
			base.transform.rotation = Quaternion.identity;
			Bounds bounds = RenderBounds(base.transform);
			centreOffset = bounds.center - base.transform.position;
			bottomOffset = bounds.min.y - base.transform.position.y;
			heading = Quaternion.Euler(0f, (item != null) ? item.transform.eulerAngles.y : 0f, 0f);
			Follow(1f);
		}

		private void LateUpdate()
		{
			if (crate == null || !crate.IsSpawned)
			{
				Object.Destroy(base.gameObject);
				return;
			}
			if (fadeFrom < 0f && (Time.unscaledTime >= landsAt || crate.IsHeld))
			{
				fadeFrom = Time.unscaledTime;
			}
			float num = ((fadeFrom < 0f) ? 1f : (1f - Mathf.Clamp01((Time.unscaledTime - fadeFrom) / 0.8f)));
			if (num <= 0f)
			{
				Object.Destroy(base.gameObject);
			}
			else
			{
				Follow(num);
			}
		}

		private void Follow(float size)
		{
			if (!(crate == null))
			{
				Bounds bounds = RenderBounds(crate.transform);
				base.transform.localScale = fullScale * size;
				base.transform.rotation = heading;
				Vector3 vector = heading * centreOffset * size;
				base.transform.position = new Vector3(bounds.center.x - vector.x, bounds.max.y + 0.2f - bottomOffset * size, bounds.center.z - vector.z);
			}
		}

		internal static Bounds RenderBounds(Transform root)
		{
			Bounds bounds = new Bounds(root.position, Vector3.zero);
			if (!Encapsulate(root, modelOnly: true, ref bounds))
			{
				Encapsulate(root, modelOnly: false, ref bounds);
			}
			return bounds;
		}

		private static bool Encapsulate(Transform root, bool modelOnly, ref Bounds bounds)
		{
			bool flag = false;
			Renderer[] componentsInChildren = root.GetComponentsInChildren<Renderer>(includeInactive: false);
			foreach (Renderer renderer in componentsInChildren)
			{
				if (!(renderer == null) && renderer.enabled && !(renderer is ParticleSystemRenderer) && (!modelOnly || renderer is MeshRenderer || renderer is SkinnedMeshRenderer))
				{
					if (!flag)
					{
						bounds = renderer.bounds;
						flag = true;
					}
					else
					{
						bounds.Encapsulate(renderer.bounds);
					}
				}
			}
			return flag;
		}
	}
}
