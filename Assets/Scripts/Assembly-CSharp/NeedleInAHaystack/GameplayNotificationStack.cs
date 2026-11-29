using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NeedleInAHaystack
{
	public sealed class GameplayNotificationStack : MonoBehaviour
	{
		private sealed class Row
		{
			public RectTransform Root;

			public CanvasGroup Group;

			public float Born;

			public float Height;

			public string Key;

			public bool Pinned;

			public TMP_Text Label;
		}

		private readonly struct Notice
		{
			public readonly string Text;

			public readonly Sprite Icon;

			public readonly string Key;

			public Notice(string text, Sprite icon, string key)
			{
				Text = text;
				Icon = icon;
				Key = key;
			}
		}

		private const int VisibleLimit = 4;

		private const int QueueLimit = 12;

		private const float FadeIn = 0.5f;

		private const float Hold = 5.5f;

		private const float FadeOut = 0.65f;

		private readonly List<Row> visible = new List<Row>();

		private readonly Queue<Notice> pending = new Queue<Notice>();

		private TMP_Text textStyle;

		internal static float FadeInAlpha(float elapsed)
		{
			return Mathf.SmoothStep(0f, 1f, elapsed / 0.5f);
		}

		public static GameplayNotificationStack Create(RectTransform hudRoot, TMP_Text style)
		{
			if (hudRoot == null || style == null)
			{
				return null;
			}
			GameObject obj = new GameObject("Gameplay notifications", typeof(RectTransform), typeof(GameplayNotificationStack));
			RectTransform obj2 = (RectTransform)obj.transform;
			obj2.SetParent(hudRoot, worldPositionStays: false);
			Vector2 vector = (obj2.pivot = Vector2.one);
			Vector2 anchorMin = (obj2.anchorMax = vector);
			obj2.anchorMin = anchorMin;
			obj2.anchoredPosition = new Vector2(-36f, -28f);
			obj2.sizeDelta = new Vector2(520f, 440f);
			GameplayNotificationStack component = obj.GetComponent<GameplayNotificationStack>();
			component.textStyle = style;
			return component;
		}

		public void Show(string localizedText, Sprite icon, string eventKey = null)
		{
			if (string.IsNullOrWhiteSpace(localizedText) || icon == null || textStyle == null)
			{
				return;
			}
			if (!string.IsNullOrEmpty(eventKey))
			{
				foreach (Row item in visible)
				{
					if (item.Key == eventKey)
					{
						return;
					}
				}
				foreach (Notice item2 in pending)
				{
					if (item2.Key == eventKey)
					{
						return;
					}
				}
			}
			if (pending.Count == 12)
			{
				pending.Dequeue();
			}
			pending.Enqueue(new Notice(localizedText, icon, eventKey));
			FillRows();
		}

		public void Clear()
		{
			pending.Clear();
			foreach (Row item in visible)
			{
				RemoveRow(item);
			}
			visible.Clear();
		}

		public void SetPinned(string key, string text, Sprite icon)
		{
			Row row = visible.Find((Row row2) => row2.Key == key);
			if (string.IsNullOrEmpty(text))
			{
				if (row != null)
				{
					RemoveRow(row);
					visible.Remove(row);
				}
			}
			else if (!(textStyle == null) && !(icon == null))
			{
				if (row == null)
				{
					AddRow(new Notice(text, icon, key));
					row = visible[visible.Count - 1];
					row.Pinned = true;
					visible.Remove(row);
					visible.Insert(0, row);
				}
				if (row.Label.text != text)
				{
					row.Label.text = text;
					float num = Mathf.Clamp(Mathf.Ceil(row.Label.GetPreferredValues(text, 470f, 0f).x) + 2f, 1f, 470f);
					float num2 = Mathf.Clamp(row.Label.GetPreferredValues(text, num, 0f).y + 12f, 46f, 108f);
					row.Label.rectTransform.sizeDelta = new Vector2(num, num2);
					row.Root.sizeDelta = new Vector2(num + 50f, num2);
					row.Height = num2;
				}
				row.Group.alpha = 1f;
			}
		}

		private void FillRows()
		{
			while (visible.Count < 4 && pending.Count > 0)
			{
				AddRow(pending.Dequeue());
			}
		}

		private static void RemoveRow(Row row)
		{
			if (!(row.Root == null))
			{
				if (Application.isPlaying)
				{
					Object.Destroy(row.Root.gameObject);
				}
				else
				{
					Object.DestroyImmediate(row.Root.gameObject);
				}
			}
		}

		private void AddRow(Notice notice)
		{
			GameObject obj = new GameObject("Notification", typeof(RectTransform), typeof(CanvasGroup));
			RectTransform rectTransform = (RectTransform)obj.transform;
			rectTransform.SetParent(base.transform, worldPositionStays: false);
			Vector2 vector = (rectTransform.pivot = new Vector2(1f, 1f));
			Vector2 anchorMin = (rectTransform.anchorMax = vector);
			rectTransform.anchorMin = anchorMin;
			rectTransform.sizeDelta = new Vector2(520f, 56f);
			CanvasGroup component = obj.GetComponent<CanvasGroup>();
			component.blocksRaycasts = false;
			component.interactable = false;
			component.alpha = 0f;
			GameObject obj2 = new GameObject("Icon", typeof(RectTransform), typeof(Image));
			RectTransform obj3 = (RectTransform)obj2.transform;
			obj3.SetParent(rectTransform, worldPositionStays: false);
			anchorMin = (obj3.anchorMax = new Vector2(0f, 1f));
			obj3.anchorMin = anchorMin;
			obj3.pivot = new Vector2(0f, 1f);
			obj3.anchoredPosition = new Vector2(0f, -2f);
			obj3.sizeDelta = new Vector2(38f, 38f);
			Image component2 = obj2.GetComponent<Image>();
			component2.sprite = notice.Icon;
			HudOutline.Icon(component2);
			if (MinimalUiIcons.IsInk(notice.Icon))
			{
				component2.material = MinimalUiIcons.Material;
			}
			component2.color = Color.white;
			component2.preserveAspect = true;
			component2.raycastTarget = false;
			GameObject obj4 = new GameObject("Message", typeof(RectTransform), typeof(TextMeshProUGUI));
			RectTransform rectTransform2 = (RectTransform)obj4.transform;
			rectTransform2.SetParent(rectTransform, worldPositionStays: false);
			vector = (rectTransform2.pivot = Vector2.one);
			anchorMin = (rectTransform2.anchorMax = vector);
			rectTransform2.anchorMin = anchorMin;
			rectTransform2.anchoredPosition = Vector2.zero;
			rectTransform2.sizeDelta = new Vector2(470f, 96f);
			TextMeshProUGUI component3 = obj4.GetComponent<TextMeshProUGUI>();
			component3.font = textStyle.font;
			component3.fontSharedMaterial = textStyle.fontSharedMaterial;
			component3.fontSize = 27f;
			component3.fontStyle = textStyle.fontStyle;
			component3.color = Color.white;
			component3.alignment = TextAlignmentOptions.TopRight;
			component3.textWrappingMode = TextWrappingModes.Normal;
			component3.raycastTarget = false;
			component3.text = notice.Text;
			HudOutline.Text(component3);
			GameLocalization.KeepOriginal(component3);
			float num = Mathf.Clamp(Mathf.Ceil(component3.GetPreferredValues(notice.Text, 470f, 0f).x) + 2f, 1f, 470f);
			float num2 = Mathf.Clamp(component3.GetPreferredValues(notice.Text, num, 0f).y + 12f, 46f, 108f);
			component3.overflowMode = TextOverflowModes.Ellipsis;
			rectTransform2.sizeDelta = new Vector2(num, num2);
			rectTransform.sizeDelta = new Vector2(num + 50f, num2);
			float num3 = 0f;
			foreach (Row item in visible)
			{
				num3 -= item.Height + 12f;
			}
			rectTransform.anchoredPosition = new Vector2(0f, num3);
			visible.Add(new Row
			{
				Root = rectTransform,
				Group = component,
				Born = Time.unscaledTime,
				Height = num2,
				Key = notice.Key,
				Label = component3
			});
		}

		private void Update()
		{
			for (int num = visible.Count - 1; num >= 0; num--)
			{
				Row row = visible[num];
				float num2 = Time.unscaledTime - row.Born;
				if (row.Pinned && row.Root != null)
				{
					row.Group.alpha = 1f;
				}
				else if (num2 >= 6.65f || row.Root == null)
				{
					RemoveRow(row);
					visible.RemoveAt(num);
				}
				else
				{
					row.Group.alpha = ((num2 < 0.5f) ? FadeInAlpha(num2) : (1f - Mathf.SmoothStep(0f, 1f, (num2 - 0.5f - 5.5f) / 0.65f)));
				}
			}
			FillRows();
			float num3 = 0f;
			foreach (Row item in visible)
			{
				item.Root.anchoredPosition = Vector2.Lerp(item.Root.anchoredPosition, new Vector2(0f, num3), 1f - Mathf.Exp((0f - Time.unscaledDeltaTime) * 14f));
				num3 -= item.Height + 12f;
			}
		}
	}
}
