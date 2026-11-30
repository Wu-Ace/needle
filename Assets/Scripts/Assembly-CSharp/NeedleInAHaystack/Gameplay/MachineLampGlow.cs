using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	[DisallowMultipleComponent]
	internal sealed class MachineLampGlow : MonoBehaviour
	{
		private sealed class Lamp
		{
			public Renderer Renderer;

			public int Slot;

			public Material Unlit;

			public Material Lit;

			public Light Light;

			public Color Color;
		}

		internal const float GlowIntensity = 4f;

		internal const float LightIntensity = 1.4f;

		internal const float LightRange = 2f;

		internal const float LightDistance = 12f;

		internal const float MaximumLampSize = 0.45f;

		private static readonly Dictionary<Color, Material> LitMaterials = new Dictionary<Color, Material>();

		private readonly List<Lamp> lamps = new List<Lamp>();

		private HayInventoryWorldItem machine;

		private HayTool tool;

		private bool lit;

		private float nextCheckAt;

		private Material pulseMaterial;

		private MaterialPropertyBlock pulseBlock;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			LitMaterials.Clear();
		}

		internal static void Attach(GameObject visual, GameObject model, HayTool machineTool)
		{
			if (!(visual == null) && !(model == null))
			{
				(visual.GetComponent<MachineLampGlow>() ?? visual.AddComponent<MachineLampGlow>()).Bind(model, machineTool);
			}
		}

		private void Bind(GameObject model, HayTool machineTool)
		{
			foreach (Lamp lamp in lamps)
			{
				if (lamp.Light != null)
				{
					Object.Destroy(lamp.Light.gameObject);
				}
			}
			lamps.Clear();
			tool = machineTool;
			lit = false;
			MeshRenderer[] componentsInChildren = model.GetComponentsInChildren<MeshRenderer>(includeInactive: true);
			foreach (MeshRenderer meshRenderer in componentsInChildren)
			{
				MeshFilter component = meshRenderer.GetComponent<MeshFilter>();
				Mesh mesh = ((component != null) ? component.sharedMesh : null);
				Material[] sharedMaterials = meshRenderer.sharedMaterials;
				for (int j = 0; j < sharedMaterials.Length; j++)
				{
					Material material = sharedMaterials[j];
					if (!(material == null) && material.name.StartsWith("Remade accent"))
					{
						Bounds bounds = ((mesh != null && j < mesh.subMeshCount) ? mesh.GetSubMesh(j).bounds : default(Bounds));
						Vector3 vector = Vector3.Scale(bounds.size, meshRenderer.transform.lossyScale);
						if (!(mesh == null) && !(Mathf.Max(vector.x, vector.y, vector.z) > 0.45f))
						{
							Color color = (material.HasProperty("_BaseColor") ? material.GetColor("_BaseColor") : material.color);
							GameObject obj = new GameObject("Machine lamp light");
							obj.transform.SetParent(meshRenderer.transform, worldPositionStays: false);
							obj.transform.localPosition = bounds.center;
							Light light = obj.AddComponent<Light>();
							light.type = LightType.Point;
							light.color = color;
							light.range = 2f;
							light.intensity = 0f;
							light.shadows = LightShadows.None;
							light.enabled = false;
							lamps.Add(new Lamp
							{
								Renderer = meshRenderer,
								Slot = j,
								Unlit = material,
								Lit = LitMaterial(material, color),
								Light = light,
								Color = color
							});
						}
					}
				}
			}
			nextCheckAt = 0f;
		}

		private static Material LitMaterial(Material unlit, Color color)
		{
			if (LitMaterials.TryGetValue(color, out var value) && value != null)
			{
				return value;
			}
			Material material = new Material(global::RecoveryArt.LoadMaterial("MachineRemakes/Materials/MachineLampLit") ?? unlit)
			{
				name = "Remade accent lit",
				hideFlags = HideFlags.DontSave
			};
			material.SetColor("_BaseColor", color);
			material.EnableKeyword("_EMISSION");
			material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
			material.SetColor("_EmissionColor", color.linear * 4f);
			LitMaterials[color] = material;
			return material;
		}

		private void LateUpdate()
		{
			if (lamps.Count == 0)
			{
				return;
			}
			if (Time.unscaledTime >= nextCheckAt)
			{
				nextCheckAt = Time.unscaledTime + 0.2f;
				if (machine == null)
				{
					machine = GetComponentInParent<HayInventoryWorldItem>();
				}
				bool flag = machine != null && machine.IsSpawned && machine.ToolActive && !machine.IsHeld && !machine.GeneratorBroken && ((tool == HayTool.Generator) ? (machine.GeneratorSeconds > 0) : machine.HasPower);
				if (flag != lit)
				{
					SetLit(flag);
				}
				Camera main = Camera.main;
				bool flag2 = lit && main != null && lamps.Count > 0 && lamps[0].Renderer != null && (lamps[0].Renderer.transform.position - main.transform.position).sqrMagnitude < 144f;
				foreach (Lamp lamp in lamps)
				{
					if (lamp.Light != null && lamp.Light.enabled != flag2)
					{
						lamp.Light.enabled = flag2;
					}
				}
			}
			if (!lit || tool != HayTool.ConveyorDetector)
			{
				return;
			}
			float num = 0.35f + 0.65f * (0.5f + 0.5f * Mathf.Sin(Time.time * 4f));
			foreach (Lamp lamp2 in lamps)
			{
				if (!(lamp2.Renderer == null))
				{
					if (pulseBlock == null)
					{
						pulseBlock = new MaterialPropertyBlock();
					}
					lamp2.Renderer.GetPropertyBlock(pulseBlock, lamp2.Slot);
					pulseBlock.SetColor("_EmissionColor", lamp2.Color.linear * (4f * num));
					lamp2.Renderer.SetPropertyBlock(pulseBlock, lamp2.Slot);
					if (lamp2.Light != null)
					{
						lamp2.Light.intensity = 1.4f * num;
					}
				}
			}
		}

		private void SetLit(bool on)
		{
			lit = on;
			foreach (Lamp lamp in lamps)
			{
				if (!(lamp.Renderer == null))
				{
					Material[] sharedMaterials = lamp.Renderer.sharedMaterials;
					if (lamp.Slot < sharedMaterials.Length)
					{
						sharedMaterials[lamp.Slot] = (on ? lamp.Lit : lamp.Unlit);
						lamp.Renderer.sharedMaterials = sharedMaterials;
					}
					if (!on)
					{
						lamp.Renderer.SetPropertyBlock(null, lamp.Slot);
					}
					if (lamp.Light != null)
					{
						lamp.Light.enabled = false;
						lamp.Light.intensity = (on ? 1.4f : 0f);
					}
				}
			}
		}

		private void OnDestroy()
		{
			foreach (Lamp lamp in lamps)
			{
				if (lamp.Light != null)
				{
					Object.Destroy(lamp.Light.gameObject);
				}
			}
		}
	}
}
