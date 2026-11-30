using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class GoldenGlowPulse : MonoBehaviour
	{
		private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

		[SerializeField]
		private Renderer targetRenderer;

		[SerializeField]
		private Color emissionColor = new Color(1f, 0.62f, 0.12f);

		[SerializeField]
		[Min(0f)]
		private float emissionStrength = 4.6f;

		[SerializeField]
		[Range(0f, 1f)]
		private float pulseAmount = 0.3f;

		[SerializeField]
		[Min(0.01f)]
		private float pulseSpeed = 2.1f;

		private MaterialPropertyBlock block;

		private float phase;

		public void Configure(Renderer renderer)
		{
			targetRenderer = renderer;
		}

		private void Reset()
		{
			targetRenderer = GetComponentInChildren<Renderer>();
		}

		private void OnEnable()
		{
			if (targetRenderer == null)
			{
				targetRenderer = GetComponentInChildren<Renderer>();
			}
			if (block == null)
			{
				block = new MaterialPropertyBlock();
			}
			phase = (float)(GetInstanceID() & 0x3FF) * 0.037f;
		}

		private void OnDisable()
		{
			if (targetRenderer != null && block != null)
			{
				block.Clear();
				targetRenderer.SetPropertyBlock(block);
			}
		}

		private void Update()
		{
			if (!(targetRenderer == null) && block != null)
			{
				float num = Mathf.Sin((Time.time + phase) * pulseSpeed);
				targetRenderer.GetPropertyBlock(block);
				block.SetColor(EmissionColorId, emissionColor * (emissionStrength * (1f + pulseAmount * num)));
				targetRenderer.SetPropertyBlock(block);
			}
		}
	}
}
