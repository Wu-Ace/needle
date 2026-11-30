using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack.Gameplay
{
	[DisallowMultipleComponent]
	internal sealed class HayToolCubeLoadPresentation : MonoBehaviour
	{
		private const float TineClearance = 0.235f;

		private GameObject model;

		private bool modelIsHandful;

		internal static readonly Vector3 ShovelPilePosition = new Vector3(0f, 0.225f, -0.012f);

		internal const float ShovelPileHalfWidth = 0.195f;

		internal const float ShovelPileHalfLength = 0.165f;

		internal const float ShovelPileHeight = 0.135f;

		private HayStrandHeap heap;

		internal static Vector3 CubePosition(HayTool tool)
		{
			if (tool != HayTool.Pitchfork)
			{
				return new Vector3(0f, 0.23f, 0.17f);
			}
			return new Vector3(0f, 0.145f, 0.65f);
		}

		internal static Vector3 CubeScale(HayTool tool)
		{
			return Vector3.one * (((tool == HayTool.Pitchfork) ? 0.2f : 0.3f) / HayPiecePickup.ChunkColliderSize.x);
		}

		internal void SetFill(float fill)
		{
			if (heap != null)
			{
				heap.SetFill(fill);
			}
		}

		public void SetLoaded(bool loaded, bool handful = false)
		{
			if (model != null && modelIsHandful != handful)
			{
				model.SetActive(value: false);
				UnityEngine.Object.Destroy(model);
				model = null;
			}
			if (loaded && model == null)
			{
				Renderer componentInChildren = base.transform.parent.GetComponentInChildren<Renderer>(includeInactive: true);
				modelIsHandful = handful;
				heap = (handful ? HayStrandHeap.Create(base.transform, 0.195f, 0.165f, 0.135f, 7127) : null);
				model = (handful ? heap.gameObject : HayPiecePickup.CreateChunkVisual(base.transform));
				model.name = "Attached Hay Cube";
				Transform[] componentsInChildren = model.GetComponentsInChildren<Transform>(includeInactive: true);
				for (int i = 0; i < componentsInChildren.Length; i++)
				{
					componentsInChildren[i].gameObject.layer = base.gameObject.layer;
				}
				Renderer[] componentsInChildren2 = model.GetComponentsInChildren<Renderer>(includeInactive: true);
				foreach (Renderer obj in componentsInChildren2)
				{
					obj.shadowCastingMode = ((!(componentInChildren != null)) ? ShadowCastingMode.On : componentInChildren.shadowCastingMode);
					obj.receiveShadows = componentInChildren == null || componentInChildren.receiveShadows;
				}
			}
			if (model != null)
			{
				model.SetActive(loaded);
			}
		}

		internal static Vector3 ResolveTineTipSocket(Transform pitchforkModel, Transform excludedLoad)
		{
			if (pitchforkModel == null)
			{
				return new Vector3(0f, 0.235f, 1.38f);
			}
			Renderer[] componentsInChildren = pitchforkModel.GetComponentsInChildren<Renderer>(includeInactive: true);
			bool flag = false;
			foreach (Renderer renderer in componentsInChildren)
			{
				if (renderer != null && (excludedLoad == null || !renderer.transform.IsChildOf(excludedLoad)) && IsTineName(renderer.name))
				{
					flag = true;
					break;
				}
			}
			float num = float.PositiveInfinity;
			float num2 = float.NegativeInfinity;
			float num3 = 0f;
			float num4 = float.NegativeInfinity;
			int num5 = 0;
			foreach (Renderer renderer2 in componentsInChildren)
			{
				if (!(renderer2 == null) && (!(excludedLoad != null) || !renderer2.transform.IsChildOf(excludedLoad)) && (!flag || IsTineName(renderer2.name)))
				{
					Matrix4x4 matrix4x = pitchforkModel.worldToLocalMatrix * renderer2.transform.localToWorldMatrix;
					Bounds localBounds = renderer2.localBounds;
					num3 += matrix4x.MultiplyPoint3x4(localBounds.center).y;
					num5++;
					for (int k = 0; k < 8; k++)
					{
						Vector3 point = localBounds.center + Vector3.Scale(localBounds.extents, new Vector3(((k & 1) == 0) ? (-1f) : 1f, ((k & 2) == 0) ? (-1f) : 1f, ((k & 4) == 0) ? (-1f) : 1f));
						point = matrix4x.MultiplyPoint3x4(point);
						num = Mathf.Min(num, point.x);
						num2 = Mathf.Max(num2, point.x);
						num4 = Mathf.Max(num4, point.z);
					}
				}
			}
			if (num5 == 0 || !float.IsFinite(num4))
			{
				return new Vector3(0f, 0.235f, 1.38f);
			}
			return new Vector3((num + num2) * 0.5f, num3 / (float)num5 + 0.235f, num4);
		}

		private static bool IsTineName(string value)
		{
			if (!string.IsNullOrWhiteSpace(value))
			{
				if (value.IndexOf("tine", StringComparison.OrdinalIgnoreCase) < 0)
				{
					return value.IndexOf("prong", StringComparison.OrdinalIgnoreCase) >= 0;
				}
				return true;
			}
			return false;
		}
	}
}
