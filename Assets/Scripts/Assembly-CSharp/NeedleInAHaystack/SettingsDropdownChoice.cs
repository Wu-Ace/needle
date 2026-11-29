using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	internal sealed class SettingsDropdownChoice : MonoBehaviour
	{
		[SerializeField]
		private Toggle toggle;

		[SerializeField]
		private TMP_Text label;

		[SerializeField]
		private Color currentColor = Color.black;

		[SerializeField]
		private Color otherColor = Color.white;

		internal static void Attach(Toggle toggle, TMP_Text label, Color current, Color other)
		{
			if (!(toggle == null) && !(label == null))
			{
				SettingsDropdownChoice obj = toggle.GetComponent<SettingsDropdownChoice>() ?? toggle.gameObject.AddComponent<SettingsDropdownChoice>();
				obj.toggle = toggle;
				obj.label = label;
				obj.currentColor = current;
				obj.otherColor = other;
				obj.Show(toggle.isOn);
			}
		}

		private void Awake()
		{
			if (toggle != null)
			{
				toggle.onValueChanged.AddListener(Show);
			}
		}

		private void OnEnable()
		{
			if (toggle != null)
			{
				Show(toggle.isOn);
			}
		}

		private void OnDestroy()
		{
			if (toggle != null)
			{
				toggle.onValueChanged.RemoveListener(Show);
			}
		}

		private void Show(bool current)
		{
			if (label != null)
			{
				label.color = (current ? currentColor : otherColor);
			}
		}
	}
}
