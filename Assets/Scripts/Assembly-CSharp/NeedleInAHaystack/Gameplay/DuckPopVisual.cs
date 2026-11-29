using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class DuckPopVisual : MonoBehaviour
	{
		private Vector3 originalScale;

		private float started;

		public static void Show(Vector3 root, Quaternion rotation, float size, bool goose, HayRarity rarity)
		{
			GameObject gameObject = SearchPileVisuals.CreateModel(SearchPileMode.GooseInDucks, goose);
			if (!(gameObject == null))
			{
				gameObject.transform.SetPositionAndRotation(root, rotation);
				gameObject.transform.localScale = Vector3.one * size;
				MaterialPropertyBlock materialPropertyBlock = new MaterialPropertyBlock();
				materialPropertyBlock.SetFloat("_Rarity", (int)rarity);
				materialPropertyBlock.SetFloat("_Goose", goose ? 1f : 0f);
				Renderer[] componentsInChildren = gameObject.GetComponentsInChildren<Renderer>();
				for (int i = 0; i < componentsInChildren.Length; i++)
				{
					componentsInChildren[i].SetPropertyBlock(materialPropertyBlock);
				}
				DuckPopVisual duckPopVisual = gameObject.AddComponent<DuckPopVisual>();
				duckPopVisual.originalScale = gameObject.transform.localScale;
				duckPopVisual.started = Time.time;
				Object.Destroy(gameObject, 0.24f);
			}
		}

		private void Update()
		{
			float num = Mathf.Clamp01((Time.time - started) / 0.24f);
			base.transform.localScale = Vector3.Scale(originalScale, new Vector3(Mathf.Lerp(1f, 0.6f, num), Mathf.Lerp(1f, 0.025f, Mathf.Sqrt(num)), Mathf.Lerp(1f, 1.2f, num))) * (1f - num * num);
		}
	}
}
