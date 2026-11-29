using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	[DisallowMultipleComponent]
	public sealed class HaySalePopupPool : MonoBehaviour
	{
		private sealed class Slot
		{
			public GameObject Root;

			public TextMeshPro Label;

			public Vector3 Origin;

			public float StartedAt;

			public float LastAddedAt;

			public float PulseStartedAt;

			public float ExpiresAt;

			public int Credits;

			public bool Percentage;
			public bool HayAdded;

			public bool Active;
		}

		private const int InitialPoolSize = 12;

		private const float Lifetime = 2.15f;

		private static HaySalePopupPool instance;

		private readonly List<Slot> slots = new List<Slot>(12);

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			instance = null;
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
		private static void Prewarm()
		{
			if (!(instance != null))
			{
				GameObject obj = new GameObject("Hay Sale Popup Pool");
				UnityEngine.Object.DontDestroyOnLoad(obj);
				instance = obj.AddComponent<HaySalePopupPool>();
				for (int i = 0; i < 12; i++)
				{
					instance.slots.Add(instance.CreateSlot(i));
				}
			}
		}

		public static void Show(Vector3 worldPosition, int credits)
		{
            // Cash is credited silently. Hay and percentage feedback have separate entry points.
        }

		internal static void ShowHayAdded(Vector3 worldPosition, int amount)
        {
            if (amount > 0 && instance != null)
                instance.ShowInternal(worldPosition, amount, hayAdded: true);
        }

        public static void ShowPercentage(Vector3 worldPosition, int percentage)
		{
			if (percentage > 0 && !(instance == null))
			{
				instance.ShowInternal(worldPosition, percentage, percentage: true);
			}
		}

		private Slot CreateSlot(int index)
		{
			GameObject gameObject = new GameObject($"Payout {index + 1:00}");
			gameObject.transform.SetParent(base.transform, worldPositionStays: false);
			TextMeshPro textMeshPro = gameObject.AddComponent<TextMeshPro>();
			textMeshPro.alignment = TextAlignmentOptions.Center;
			textMeshPro.fontSize = 3.25f;
			textMeshPro.fontStyle = FontStyles.Bold;
			textMeshPro.color = new Color(0.38f, 1f, 0.35f, 1f);
			textMeshPro.outlineColor = new Color32(20, 28, 18, byte.MaxValue);
			textMeshPro.outlineWidth = 0.22f;
			textMeshPro.enableWordWrapping = false;
			textMeshPro.raycastTarget = false;
			textMeshPro.sortingOrder = 240;
			textMeshPro.rectTransform.sizeDelta = new Vector2(5f, 1.5f);
			gameObject.SetActive(value: false);
			return new Slot
			{
				Root = gameObject,
				Label = textMeshPro
			};
		}

		private void ShowInternal(Vector3 worldPosition, int credits, bool percentage = false, bool hayAdded = false)
		{
			float unscaledTime = Time.unscaledTime;
			Slot slot = null;
			for (int i = 0; i < slots.Count; i++)
			{
				Slot slot2 = slots[i];
				if (slot2.Active && slot2.HayAdded == hayAdded && slot2.Percentage == percentage && (!percentage || slot2.Credits == credits) && slot2.Credits < 0 == credits < 0 && HaySaleMergePolicy.CanMerge(slot2.Origin, slot2.LastAddedAt, worldPosition, unscaledTime))
				{
					slot = slot2;
					break;
				}
			}
			if (slot != null)
			{
				if (!percentage)
				{
					slot.Credits = (int)Math.Clamp((long)slot.Credits + (long)credits, -2147483648L, 2147483647L);
				}
				slot.LastAddedAt = unscaledTime;
				slot.PulseStartedAt = unscaledTime;
				slot.ExpiresAt = unscaledTime + 2.15f;
				ApplyAmount(slot);
				slot.Label.alpha = 1f;
				return;
			}
			for (int j = 0; j < slots.Count; j++)
			{
				if (!slots[j].Active)
				{
					slot = slots[j];
					break;
				}
			}
			if (slot == null)
			{
				slot = slots[0];
				for (int k = 1; k < slots.Count; k++)
				{
					if (slots[k].ExpiresAt < slot.ExpiresAt)
					{
						slot = slots[k];
					}
				}
			}
			slot.Origin = worldPosition;
			slot.StartedAt = unscaledTime;
			slot.LastAddedAt = unscaledTime;
			slot.PulseStartedAt = unscaledTime;
			slot.ExpiresAt = unscaledTime + 2.15f;
			slot.Credits = credits;
			slot.Percentage = percentage;
			slot.HayAdded = hayAdded;
			slot.Active = true;
			ApplyAmount(slot);
			slot.Label.alpha = 1f;
			slot.Root.transform.SetPositionAndRotation(worldPosition, Quaternion.identity);
			slot.Root.transform.localScale = Vector3.one * 0.18f;
			slot.Root.SetActive(value: true);
		}

		private static void ApplyAmount(Slot slot)
		{
			if (slot.HayAdded)
            {
                slot.Label.text = "Hay+" + slot.Credits.ToString("N0");
                slot.Label.color = new Color(1f, .84f, .24f);
                slot.Label.outlineColor = new Color32(45, 32, 8, byte.MaxValue);
                return;
            }

            bool flag = slot.Credits < 0;
			slot.Label.text = string.Format("{0}${1}", flag ? "-" : "+", EconomyDisplay.Money(Math.Abs((long)slot.Credits)));
			if (slot.Percentage)
			{
				slot.Label.text = GameLocalization.Format("{0}%", "+" + slot.Credits);
			}
			slot.Label.color = (flag ? new Color(1f, 0.22f, 0.18f, 1f) : new Color(0.38f, 1f, 0.35f, 1f));
			slot.Label.outlineColor = (flag ? new Color32(45, 10, 8, byte.MaxValue) : new Color32(20, 28, 18, byte.MaxValue));
		}

		private void LateUpdate()
		{
			Camera main = Camera.main;
			Transform transform = ((main != null) ? main.transform : null);
			float unscaledTime = Time.unscaledTime;
			for (int i = 0; i < slots.Count; i++)
			{
				Slot slot = slots[i];
				if (!slot.Active)
				{
					continue;
				}
				if (unscaledTime >= slot.ExpiresAt)
				{
					slot.Active = false;
					slot.Root.SetActive(value: false);
					continue;
				}
				float num = Mathf.Max(0f, unscaledTime - slot.StartedAt);
				float num2 = Mathf.Clamp01(num / 2.15f);
				float t = Mathf.Clamp01(num / 0.16f);
				float num3 = Mathf.Clamp01((unscaledTime - slot.PulseStartedAt) / 0.22f);
				float num4 = 1f + Mathf.Sin(num3 * MathF.PI) * 0.36f;
				float num5 = Mathf.SmoothStep(0.72f, 1f, t);
				Vector3 vector = slot.Origin + Vector3.up * (0.08f + num2 * 0.72f + Mathf.Sin(num2 * MathF.PI) * 0.1f);
				float scale = 1f;
				slot.Label.alpha = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((slot.ExpiresAt - unscaledTime) / 0.72f));
				if (transform != null)
				{
					Vector3 forward = vector - transform.position;
					if (forward.sqrMagnitude > 0.0001f)
					{
						slot.Root.transform.rotation = Quaternion.LookRotation(forward, transform.up);
					}
					vector = HaySalePopupViewPolicy.Resolve(vector, transform.position, out scale);
				}
				slot.Root.transform.localScale = Vector3.one * num4 * num5 * scale;
				slot.Root.transform.position = vector;
			}
		}
	}
}
