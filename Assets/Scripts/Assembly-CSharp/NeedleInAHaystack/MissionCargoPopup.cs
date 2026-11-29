using TMPro;
using UnityEngine;

namespace NeedleInAHaystack
{
	internal sealed class MissionCargoPopup : MonoBehaviour
	{
		private const float Lifetime = 2.35f;

		private TMP_Text label;

		private Vector3 origin;

		private float bornAt;

		public static void Show(Vector3 position, string message, Color color)
		{
			MissionCargoPopup missionCargoPopup = new GameObject("Mission Cargo Status").AddComponent<MissionCargoPopup>();
			missionCargoPopup.origin = position;
			missionCargoPopup.transform.position = position;
			missionCargoPopup.bornAt = Time.unscaledTime;
			missionCargoPopup.label = missionCargoPopup.gameObject.AddComponent<TextMeshPro>();
			missionCargoPopup.label.text = message;
			missionCargoPopup.label.alignment = TextAlignmentOptions.Center;
			missionCargoPopup.label.fontSize = 2.4f;
			missionCargoPopup.label.fontStyle = FontStyles.Bold;
			missionCargoPopup.label.color = color;
			missionCargoPopup.label.outlineColor = Color.black;
			missionCargoPopup.label.outlineWidth = 0.24f;
			Renderer component = missionCargoPopup.label.GetComponent<Renderer>();
			if (component != null)
			{
				component.sortingOrder = 310;
			}
		}

		private void LateUpdate()
		{
			float num = Time.unscaledTime - bornAt;
			float num2 = Mathf.Clamp01(num / 2.35f);
			base.transform.position = origin + Vector3.up * Mathf.Lerp(0f, 1.05f, num2);
			Camera main = Camera.main;
			if (main != null)
			{
				Vector3 vector = base.transform.position - main.transform.position;
				if (vector.sqrMagnitude > 0.001f)
				{
					base.transform.rotation = Quaternion.LookRotation(vector.normalized, Vector3.up);
				}
			}
			if (label != null)
			{
				Color color = label.color;
				color.a = 1f - num2 * num2;
				label.color = color;
			}
			if (num >= 2.35f)
			{
				Object.Destroy(base.gameObject);
			}
		}
	}
}
