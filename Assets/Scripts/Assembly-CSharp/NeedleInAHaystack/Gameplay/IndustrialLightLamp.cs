using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	[DisallowMultipleComponent]
	internal sealed class IndustrialLightLamp : MonoBehaviour
	{
		private sealed class Glass
		{
			public Renderer Renderer;

			public int Slot;

			public Material Unlit;

			public Material Lit;
		}

		private readonly List<Glass> glass = new List<Glass>();

		private Light lamp;

		private HayInventoryWorldItem machine;

		private float nextPowerCheckAt;

		private bool built;

		private bool registered;

		private bool glassLit;

		internal float LightLevel;

		internal bool WantsLight;

		internal bool Powered;

		internal Light Lamp => lamp;

		internal bool GlassLit => glassLit;

		internal Vector3 LightPosition
		{
			get
			{
				if (!(lamp != null))
				{
					return base.transform.TransformPoint(IndustrialLightPolicy.LightPoint);
				}
				return lamp.transform.position;
			}
		}

		private void Start()
		{
			if (Application.isPlaying)
			{
				Build();
				RefreshPower();
				Register();
			}
		}

		private void OnEnable()
		{
			if (built && Application.isPlaying)
			{
				Register();
			}
		}

		private void Register()
		{
			IndustrialLightBudget.Register(this);
			registered = true;
		}

		private void OnDisable()
		{
			if (registered)
			{
				registered = false;
				IndustrialLightBudget.Unregister(this);
				LightLevel = 0f;
				WantsLight = false;
				if (lamp != null)
				{
					lamp.enabled = false;
				}
			}
		}

		private void LateUpdate()
		{
			if (Time.unscaledTime >= nextPowerCheckAt)
			{
				nextPowerCheckAt = Time.unscaledTime + 0.2f;
				RefreshPower();
			}
			IndustrialLightBudget.Tick();
		}

		private void RefreshPower()
		{
			if (machine == null)
			{
				machine = GetComponentInParent<HayInventoryWorldItem>();
			}
			Powered = machine != null && machine.IsSpawned && machine.ToolActive && !machine.IsHeld && machine.HasPower;
			SetGlass(Powered);
		}

		internal void Build()
		{
			if (built)
			{
				return;
			}
			built = true;
			Renderer[] componentsInChildren = GetComponentsInChildren<Renderer>(includeInactive: true);
			foreach (Renderer renderer in componentsInChildren)
			{
				Material[] sharedMaterials = renderer.sharedMaterials;
				for (int j = 0; j < sharedMaterials.Length; j++)
				{
					Material material = IndustrialLightVisual.LitFor(sharedMaterials[j]);
					if (material != null)
					{
						glass.Add(new Glass
						{
							Renderer = renderer,
							Slot = j,
							Unlit = sharedMaterials[j],
							Lit = material
						});
					}
				}
			}
			GameObject gameObject = new GameObject("Industrial light lamp");
			gameObject.transform.SetParent(base.transform, worldPositionStays: false);
			gameObject.transform.localPosition = IndustrialLightPolicy.LightPoint;
			gameObject.transform.localRotation = IndustrialLightPolicy.LightRotation;
			lamp = gameObject.AddComponent<Light>();
			lamp.type = LightType.Spot;
			lamp.color = IndustrialLightPolicy.LightColor;
			lamp.range = 80f;
			lamp.spotAngle = 140f;
			lamp.innerSpotAngle = 100f;
			lamp.intensity = 0f;
			lamp.shadows = LightShadows.None;
			lamp.enabled = false;
		}

		internal void SetGlass(bool on)
		{
			if (glassLit == on)
			{
				return;
			}
			glassLit = on;
			foreach (Glass item in glass)
			{
				if (!(item.Renderer == null))
				{
					Material[] sharedMaterials = item.Renderer.sharedMaterials;
					if (item.Slot < sharedMaterials.Length)
					{
						sharedMaterials[item.Slot] = (on ? item.Lit : item.Unlit);
						item.Renderer.sharedMaterials = sharedMaterials;
					}
				}
			}
		}

		internal void ApplyLight(float strength)
		{
			if (lamp != null)
			{
				lamp.intensity = 220f * Mathf.Clamp01(strength);
			}
		}

		internal void ShowForIcon()
		{
			Build();
			SetGlass(on: true);
			if (!(lamp == null))
			{
				lamp.enabled = true;
				lamp.intensity = 220f;
			}
		}
	}
}
