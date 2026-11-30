using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	[DisallowMultipleComponent]
	internal sealed class MagnetTargetTintFeedback : MonoBehaviour
	{
		private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

		private static readonly int ColorId = Shader.PropertyToID("_Color");

		private MaterialPropertyBlock properties;

		private Renderer[] renderers;

		private Color[] originalColors;

		private int ownerToken;

		private float expiresAt;

		private float targetStrength;

		private float strength;

		private void Awake()
		{
			EnsureProperties();
			renderers = GetComponentsInChildren<Renderer>(includeInactive: true);
			originalColors = new Color[renderers.Length];
			for (int i = 0; i < renderers.Length; i++)
			{
				Material material = ((renderers[i] != null) ? renderers[i].sharedMaterial : null);
				originalColors[i] = ((material != null && material.HasProperty(BaseColorId)) ? material.GetColor(BaseColorId) : ((material != null) ? material.color : Color.white));
			}
		}

		public void Touch(int owner, float load01)
		{
			base.enabled = true;
			ownerToken = owner;
			expiresAt = Time.unscaledTime + 0.24f;
			targetStrength = Mathf.Lerp(0.12f, 0.3f, Mathf.Clamp01(load01));
		}

		public void Release(int owner)
		{
			if (ownerToken == owner)
			{
				expiresAt = float.NegativeInfinity;
			}
		}

		private void Update()
		{
			EnsureProperties();
			float num = ((Time.unscaledTime <= expiresAt) ? targetStrength : 0f);
			strength = Mathf.MoveTowards(strength, num, Time.unscaledDeltaTime * 2.8f);
			Color b = new Color(0.32f, 0.84f, 1f, 1f);
			for (int i = 0; i < renderers.Length; i++)
			{
				Renderer renderer = renderers[i];
				if (!(renderer == null))
				{
					Color value = Color.Lerp(originalColors[i], b, strength);
					renderer.GetPropertyBlock(properties);
					properties.SetColor(BaseColorId, value);
					properties.SetColor(ColorId, value);
					renderer.SetPropertyBlock(properties);
				}
			}
			if (num <= 0f && strength <= 0.0001f)
			{
				base.enabled = false;
			}
		}

		private void OnEnable()
		{
			expiresAt = Time.unscaledTime + 0.24f;
		}

		private void OnDisable()
		{
			strength = 0f;
			if (renderers == null)
			{
				return;
			}
			EnsureProperties();
			for (int i = 0; i < renderers.Length; i++)
			{
				Renderer renderer = renderers[i];
				if (!(renderer == null))
				{
					renderer.GetPropertyBlock(properties);
					properties.SetColor(BaseColorId, originalColors[i]);
					properties.SetColor(ColorId, originalColors[i]);
					renderer.SetPropertyBlock(properties);
				}
			}
		}

		private void EnsureProperties()
		{
			if (properties == null)
			{
				properties = new MaterialPropertyBlock();
			}
		}
	}
}
