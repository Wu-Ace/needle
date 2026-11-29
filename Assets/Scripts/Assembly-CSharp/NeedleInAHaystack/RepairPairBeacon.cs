using System;
using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class RepairPairBeacon : MonoBehaviour
	{
		private sealed class PulsedRenderer
		{
			public Renderer Target;

			public Color RestColor;

			public bool UsesLegacyColor;

			public MaterialPropertyBlock Block;
		}

		private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

		private static readonly int LegacyColorId = Shader.PropertyToID("_Color");

		private static readonly Color PulseTint = new Color(1f, 0.8f, 0.28f);

		private const float PulseFrequency = 1.15f;

		private const float PulseStrength = 0.55f;

		private readonly List<PulsedRenderer> pulsed = new List<PulsedRenderer>(12);

		private RepairSocket socket;

		private GrabbableBody trackedModule;

		private bool cleared = true;

		public void Configure(RepairSocket configuredSocket)
		{
			socket = configuredSocket;
			RebuildRendererSet();
		}

		private void OnDisable()
		{
			ClearPulse();
		}

		private void Update()
		{
			if (socket == null)
			{
				ClearPulse();
				return;
			}
			if (socket.DesignatedRepairBody != trackedModule)
			{
				RebuildRendererSet();
			}
			bool flag = trackedModule != null && trackedModule.TryGetComponent<InstalledObjectiveVisual>(out var component) && component.IsInstalled;
			if ((socket.IsCompleted | flag) || !socket.IsObjectiveAvailable)
			{
				ClearPulse();
				return;
			}
			cleared = false;
			float t = (Mathf.Sin(Time.time * 1.15f * MathF.PI * 2f) + 1f) * 0.5f * 0.55f;
			for (int i = 0; i < pulsed.Count; i++)
			{
				PulsedRenderer pulsedRenderer = pulsed[i];
				if (!(pulsedRenderer.Target == null))
				{
					Color value = Color.Lerp(pulsedRenderer.RestColor, PulseTint, t);
					pulsedRenderer.Block.SetColor(pulsedRenderer.UsesLegacyColor ? LegacyColorId : BaseColorId, value);
					pulsedRenderer.Target.SetPropertyBlock(pulsedRenderer.Block);
				}
			}
		}

		private void RebuildRendererSet()
		{
			ClearPulse();
			pulsed.Clear();
			trackedModule = ((socket != null) ? socket.DesignatedRepairBody : null);
			if (socket != null)
			{
				CollectRenderers(socket.transform);
			}
			if (trackedModule != null)
			{
				CollectRenderers(trackedModule.transform);
			}
		}

		private void CollectRenderers(Transform root)
		{
			Renderer[] componentsInChildren = root.GetComponentsInChildren<Renderer>(includeInactive: true);
			foreach (Renderer renderer in componentsInChildren)
			{
				if (renderer == null || renderer is ParticleSystemRenderer)
				{
					continue;
				}
				Material sharedMaterial = renderer.sharedMaterial;
				if (!(sharedMaterial == null))
				{
					bool flag = sharedMaterial.HasProperty(BaseColorId);
					bool flag2 = !flag && sharedMaterial.HasProperty(LegacyColorId);
					if (flag || flag2)
					{
						pulsed.Add(new PulsedRenderer
						{
							Target = renderer,
							RestColor = sharedMaterial.GetColor(flag ? BaseColorId : LegacyColorId),
							UsesLegacyColor = flag2,
							Block = new MaterialPropertyBlock()
						});
					}
				}
			}
		}

		private void ClearPulse()
		{
			if (cleared)
			{
				return;
			}
			cleared = true;
			for (int i = 0; i < pulsed.Count; i++)
			{
				PulsedRenderer pulsedRenderer = pulsed[i];
				if (!(pulsedRenderer.Target == null))
				{
					pulsedRenderer.Block.Clear();
					pulsedRenderer.Target.SetPropertyBlock(pulsedRenderer.Block);
				}
			}
		}
	}
}
