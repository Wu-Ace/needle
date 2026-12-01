using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class HitFlash : MonoBehaviour
	{
		private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

		private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

		private static readonly int HitFlashColorId = Shader.PropertyToID("_HitFlashColor");

		private static readonly int HitFlashStrengthId = Shader.PropertyToID("_HitFlashStrength");

		[SerializeField]
		private Color flashColor = new Color(0.85f, 0.12f, 0.1f);

		[SerializeField]
		[Min(0.05f)]
		private float flashDuration = 0.28f;

		[SerializeField]
		[Range(0f, 1f)]
		private float peakStrength = 0.85f;

		private readonly List<Renderer> targets = new List<Renderer>();

		private readonly List<Color> baseColors = new List<Color>();

		private readonly List<Color> emissionColors = new List<Color>();

		private readonly List<bool> dedicatedFlashTargets = new List<bool>();

		private readonly List<Color> dedicatedFlashColors = new List<Color>();

		private readonly List<float> dedicatedFlashStrengths = new List<float>();

		private MaterialPropertyBlock block;

		private FirstPersonArmsRig armsRig;

		private float remaining;

		private float activeDuration;

		private float activePeakStrength;

		private Color activeFlashColor;

		private bool capturedBaseline;

		private int capturedCount;

		private void Awake()
		{
			if (block == null)
			{
				block = new MaterialPropertyBlock();
			}
			armsRig = GetComponent<FirstPersonArmsRig>();
			activeDuration = flashDuration;
			activePeakStrength = peakStrength;
			activeFlashColor = flashColor;
		}

		public void Play()
		{
			activeDuration = flashDuration;
			activePeakStrength = peakStrength;
			activeFlashColor = flashColor;
			remaining = activeDuration;
			RefreshTargets();
		}

		internal void PlayBeeSting()
        {
            activeDuration = .11f;
            activePeakStrength = peakStrength;
            activeFlashColor = flashColor;
            remaining = activeDuration;
            RefreshTargets();
        }

        public void PlayRecovery()
		{
			activeDuration = 0.55f;
			activePeakStrength = 0.34f;
			activeFlashColor = new Color(1f, 0.72f, 0.34f, 1f);
			remaining = activeDuration;
			RefreshTargets();
		}

		private void RefreshTargets()
		{
			targets.Clear();
			Renderer[] componentsInChildren = GetComponentsInChildren<Renderer>(includeInactive: true);
			foreach (Renderer renderer in componentsInChildren)
			{
				if (renderer is SkinnedMeshRenderer)
				{
					targets.Add(renderer);
				}
			}
			Renderer renderer2 = ((armsRig != null) ? armsRig.ViewmodelRenderer : null);
			if (renderer2 != null && !targets.Contains(renderer2))
			{
				targets.Add(renderer2);
			}
			CaptureBaseline();
		}

		private void CaptureBaseline()
		{
			if (!capturedBaseline || capturedCount != targets.Count)
			{
				baseColors.Clear();
				emissionColors.Clear();
				dedicatedFlashTargets.Clear();
				dedicatedFlashColors.Clear();
				dedicatedFlashStrengths.Clear();
				for (int i = 0; i < targets.Count; i++)
				{
					Renderer renderer = targets[i];
					Material material = ((renderer != null) ? renderer.sharedMaterial : null);
					bool flag = material != null && material.HasProperty(HitFlashColorId) && material.HasProperty(HitFlashStrengthId);
					dedicatedFlashTargets.Add(flag);
					dedicatedFlashColors.Add(flag ? material.GetColor(HitFlashColorId) : Color.clear);
					dedicatedFlashStrengths.Add(flag ? material.GetFloat(HitFlashStrengthId) : 0f);
					baseColors.Add((material != null && material.HasProperty(BaseColorId)) ? material.GetColor(BaseColorId) : Color.white);
					emissionColors.Add((material != null && material.HasProperty(EmissionColorId)) ? material.GetColor(EmissionColorId) : Color.black);
				}
				capturedBaseline = true;
				capturedCount = targets.Count;
			}
		}

		private void LateUpdate()
		{
			if (remaining <= 0f || targets.Count == 0)
			{
				return;
			}
			remaining -= Time.deltaTime;
			float num = Mathf.Clamp01(remaining / Mathf.Max(0.0001f, activeDuration));
			float num2 = activePeakStrength * num * num;
			bool flag = remaining <= 0f;
			for (int i = 0; i < targets.Count; i++)
			{
				Renderer renderer = targets[i];
				if (!(renderer == null))
				{
					Color color = ((i < baseColors.Count) ? baseColors[i] : Color.white);
					Color color2 = ((i < emissionColors.Count) ? emissionColors[i] : Color.black);
					renderer.GetPropertyBlock(block);
					if (i < dedicatedFlashTargets.Count && dedicatedFlashTargets[i])
					{
						Color color3 = ((i < dedicatedFlashColors.Count) ? dedicatedFlashColors[i] : Color.clear);
						float num3 = ((i < dedicatedFlashStrengths.Count) ? dedicatedFlashStrengths[i] : 0f);
						block.SetColor(HitFlashColorId, flag ? color3 : activeFlashColor);
						block.SetFloat(HitFlashStrengthId, flag ? num3 : num2);
					}
					else
					{
						block.SetColor(BaseColorId, flag ? color : Color.Lerp(color, activeFlashColor, num2));
						block.SetColor(EmissionColorId, flag ? color2 : Color.Lerp(color2, activeFlashColor, num2 * 0.75f));
					}
					renderer.SetPropertyBlock(block);
				}
			}
		}
	}
}
