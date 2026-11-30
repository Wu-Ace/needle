using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class VanCommunityPoster : MonoBehaviour
	{
		[SerializeField]
		private Renderer posterRenderer;

		public Renderer PosterRenderer => posterRenderer;

		public void SetPosterTexture(Texture texture)
		{
			if (!(posterRenderer == null) && !(texture == null))
			{
				Material material = posterRenderer.material;
				if (material.HasProperty("_BaseMap"))
				{
					material.SetTexture("_BaseMap", texture);
				}
				if (material.HasProperty("_MainTex"))
				{
					material.SetTexture("_MainTex", texture);
				}
			}
		}
	}
}
