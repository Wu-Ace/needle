using UnityEngine;
using UnityEngine.UI;

namespace NeedleInAHaystack
{
	public sealed class ControllerTabHints : MonoBehaviour
	{
		private RectTransform[] tabs;

		private Image previous;

		private Image next;

		private string family;

		private bool triggers;

		public static ControllerTabHints Attach(Component host, params RectTransform[] tabs)
		{
			if (host == null || tabs == null || tabs.Length < 2)
			{
				return null;
			}
			ControllerTabHints obj = host.GetComponent<ControllerTabHints>() ?? host.gameObject.AddComponent<ControllerTabHints>();
			obj.tabs = tabs;
			return obj;
		}

		public static ControllerTabHints AttachTriggers(Component host, params RectTransform[] tabs)
		{
			ControllerTabHints controllerTabHints = Attach(host, tabs);
			if (controllerTabHints != null)
			{
				controllerTabHints.triggers = true;
				controllerTabHints.family = null;
			}
			return controllerTabHints;
		}

		private void LateUpdate()
		{
			if (tabs == null)
			{
				return;
			}
			bool flag = LocalPauseSettingsService.Instance != null && LocalPauseSettingsService.Instance.LastInputWasGamepad;
			RectTransform rectTransform = null;
			RectTransform rectTransform2 = null;
			RectTransform[] array = tabs;
			foreach (RectTransform rectTransform3 in array)
			{
				if (!(rectTransform3 == null) && rectTransform3.gameObject.activeInHierarchy)
				{
					if (rectTransform == null)
					{
						rectTransform = rectTransform3;
					}
					rectTransform2 = rectTransform3;
				}
			}
			bool flag2 = flag && !ControllerTextEntry.IsOpen && rectTransform != null && rectTransform2 != null && rectTransform != rectTransform2;
			if (flag2)
			{
				flag2 = Place(ref previous, rectTransform, right: false) & Place(ref next, rectTransform2, right: true);
			}
			if (!flag2)
			{
				if (previous != null)
				{
					previous.gameObject.SetActive(value: false);
				}
				if (next != null)
				{
					next.gameObject.SetActive(value: false);
				}
			}
		}

		private bool Place(ref Image glyph, RectTransform tab, bool right)
		{
			string text = ControllerInputIcons.CurrentFamily();
			if (glyph == null)
			{
				RectTransform rectTransform = (RectTransform)new GameObject(right ? "R1 hint" : "L1 hint", typeof(RectTransform), typeof(Image)).transform;
				glyph = rectTransform.GetComponent<Image>();
				glyph.preserveAspect = true;
				glyph.raycastTarget = false;
			}
			if (glyph.sprite == null || text != family)
			{
				string text2 = ((!triggers) ? (right ? "rightShoulder" : "leftShoulder") : (right ? "rightTrigger" : "leftTrigger"));
				if (!ControllerInputIcons.TryResolve("PAD_CONTROL:" + text2, out var sprite))
				{
					return false;
				}
				glyph.sprite = sprite;
				if (right)
				{
					family = text;
				}
			}
			RectTransform rectTransform2 = glyph.rectTransform;
			if (rectTransform2.parent != tab)
			{
				rectTransform2.SetParent(tab, worldPositionStays: false);
			}
			float num = Mathf.Clamp(tab.rect.height * 0.95f, 38f, 60f);
			Vector2 anchorMin = (rectTransform2.anchorMax = new Vector2(right ? 1f : 0f, 0f));
			rectTransform2.anchorMin = anchorMin;
			rectTransform2.pivot = new Vector2(0.5f, 0.5f);
			rectTransform2.anchoredPosition = new Vector2(right ? (-6f) : 6f, 4f);
			rectTransform2.sizeDelta = new Vector2(num, num);
			if (!glyph.gameObject.activeSelf)
			{
				glyph.gameObject.SetActive(value: true);
			}
			return true;
		}
	}
}
