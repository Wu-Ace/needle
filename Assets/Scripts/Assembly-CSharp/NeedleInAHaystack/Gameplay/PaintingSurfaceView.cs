using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	[DisallowMultipleComponent]
	internal sealed class PaintingSurfaceView : MonoBehaviour
	{
		[SerializeField]
		private Renderer face;

		private Material blank;

		private HayInventoryWorldItem item;

		private bool held;

		private ulong heldCanvas;

		private ulong shownCanvas;

		internal ulong CanvasId
		{
			get
			{
				if (held)
				{
					return heldCanvas;
				}
				if (item == null)
				{
					item = GetComponentInParent<HayInventoryWorldItem>();
				}
				if (!(item != null))
				{
					return 0uL;
				}
				return item.CanvasIdentity;
			}
		}

		internal void Configure(Renderer faceRenderer)
		{
			face = faceRenderer;
			blank = ((faceRenderer != null) ? faceRenderer.sharedMaterial : null);
		}

		internal void SetHeldCanvas(ulong canvasId)
		{
			held = true;
			heldCanvas = canvasId;
		}

		private void LateUpdate()
		{
			if (face == null)
			{
				return;
			}
			ulong canvasId = CanvasId;
			if (canvasId == 0L)
			{
				if (shownCanvas != 0L && blank != null)
				{
					face.sharedMaterial = blank;
				}
				shownCanvas = 0uL;
				return;
			}
			PaintingCanvasData data = PaintingStore.Ensure(canvasId);
			NetworkManager singleton = NetworkManager.Singleton;
			if (singleton != null && singleton.IsClient && !singleton.IsServer && PaintingStore.ShouldRequest(data, Time.unscaledTimeAsDouble))
			{
				HaystackDirector.ActiveLocalDirector?.RequestPaintingOwner(canvasId);
			}
			Material material = PaintingStore.MaterialFor(data, blank);
			if (material != null && face.sharedMaterial != material)
			{
				face.sharedMaterial = material;
			}
			shownCanvas = canvasId;
		}
	}
}
