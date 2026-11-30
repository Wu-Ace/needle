using System;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class IndoorStageGate : MonoBehaviour
	{
		[SerializeField]
		private Collider[] blockingColliders = Array.Empty<Collider>();

		[SerializeField]
		private Renderer[] closedRenderers = Array.Empty<Renderer>();

		[SerializeField]
		private Renderer[] openRenderers = Array.Empty<Renderer>();

		public bool IsOpen { get; private set; }

		private void Awake()
		{
			NormalizeArrays();
		}

		public void Configure(Collider[] blockers, Renderer[] blockerRenderers, Renderer[] openedRenderers = null)
		{
			blockingColliders = blockers ?? Array.Empty<Collider>();
			closedRenderers = blockerRenderers ?? Array.Empty<Renderer>();
			openRenderers = openedRenderers ?? Array.Empty<Renderer>();
			ApplyOpen(IsOpen);
		}

		public void SetOpen(bool open)
		{
			NormalizeArrays();
			IsOpen = open;
			for (int i = 0; i < blockingColliders.Length; i++)
			{
				Collider collider = blockingColliders[i];
				if (collider != null)
				{
					collider.enabled = !open;
				}
			}
			for (int j = 0; j < closedRenderers.Length; j++)
			{
				Renderer renderer = closedRenderers[j];
				if (renderer != null)
				{
					renderer.enabled = !open;
				}
			}
			for (int k = 0; k < openRenderers.Length; k++)
			{
				Renderer renderer2 = openRenderers[k];
				if (renderer2 != null)
				{
					renderer2.enabled = open;
				}
			}
		}

		private void ApplyOpen(bool open)
		{
			SetOpen(open);
		}

		private void NormalizeArrays()
		{
			if (blockingColliders == null)
			{
				blockingColliders = Array.Empty<Collider>();
			}
			if (closedRenderers == null)
			{
				closedRenderers = Array.Empty<Renderer>();
			}
			if (openRenderers == null)
			{
				openRenderers = Array.Empty<Renderer>();
			}
		}
	}
}
