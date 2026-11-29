using TMPro;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	[DisallowMultipleComponent]
	public sealed class CompetitivePileSlot : MonoBehaviour
	{
		[Range(0f, 5f)]
		public int slot;

		private HaystackDirector director;

		private TextMeshPro label;

		private float nextLabelRefresh;

		private void LateUpdate()
		{
			if (!Application.isPlaying)
			{
				return;
			}
			if (director == null)
			{
				director = GetComponent<HaystackDirector>();
			}
			director?.RefreshCompetitiveVisibility();
			if (DevAdminPanel.HideGameplayHud || !(director != null) || !director.IsSpawned || !director.CompetitiveIncluded)
			{
				if (label != null)
				{
					label.gameObject.SetActive(value: false);
				}
				return;
			}
			if (label == null)
			{
				GameObject gameObject = new GameObject("Pile owner label");
				gameObject.transform.SetParent(base.transform, worldPositionStays: false);
				label = NetworkPlayerNameTag.CreateWorldLabel(gameObject, 14f, Color.white);
				label.richText = false;
				label.rectTransform.sizeDelta = new Vector2(28f, 3f);
			}
			label.gameObject.SetActive(value: true);
			label.transform.position = director.DomeCenterWorld + Vector3.up * (director.DomeHeight + 2f);
			if (Camera.main != null)
			{
				label.transform.rotation = Camera.main.transform.rotation;
			}
			if (!(Time.unscaledTime < nextLabelRefresh))
			{
				nextLabelRefresh = Time.unscaledTime + 0.5f;
				label.text = (string.IsNullOrEmpty(director.CompetitiveName) ? GameLocalization.Text("Unclaimed haystack") : GameLocalization.Format("{0}'s haystack", director.CompetitiveName));
				label.color = (director.CompetitiveLocal ? ((Color)new Color32(byte.MaxValue, 220, 125, byte.MaxValue)) : Color.white);
				GameUiTypography.Apply(label);
			}
		}
	}
}
