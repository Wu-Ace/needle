using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TextCore;

namespace NeedleInAHaystack
{
	public static class InputGlyphText
	{
		private static readonly Regex Tokens = new Regex("\\[(?<key>[A-Za-z0-9 /:_.\\-]+)\\]|(?<![A-Za-z])(?<key>(?:LEFT|RIGHT|MIDDLE)(?: MOUSE)? (?:BUTTON|CLICK)|ESC|LMB|RMB|MMB|WASD)(?=\\s|/|$)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

		private static readonly Dictionary<string, string> cache = new Dictionary<string, string>(StringComparer.Ordinal);

		private static InputIconLibrary library;

		private static TMP_SpriteAsset atlas;

		private static readonly Dictionary<int, TMP_SpriteAsset> dynamicAssets = new Dictionary<int, TMP_SpriteAsset>();

		private static int revision;

		private static float nextRefresh;

		private static int lastInputDeviceKey = -1;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetRuntimeState()
		{
			foreach (TMP_SpriteAsset value in dynamicAssets.Values)
			{
				if (!(value == null))
				{
					if (value.material != null)
					{
						UnityEngine.Object.DestroyImmediate(value.material);
					}
					UnityEngine.Object.DestroyImmediate(value);
				}
			}
			dynamicAssets.Clear();
			cache.Clear();
			library = null;
			atlas = null;
			revision = 0;
			nextRefresh = 0f;
			lastInputDeviceKey = -1;
		}

		public static bool TryResolve(string token, out Sprite sprite)
		{
			sprite = null;
			if (string.IsNullOrWhiteSpace(token))
			{
				return false;
			}
			if (SteamInputRuntime.TryResolvePromptToken(token, out sprite, out var fallbackText))
			{
				return sprite != null;
			}
			if (token.StartsWith("PAD_ACTION:", StringComparison.Ordinal) || token.StartsWith("PAD_CONTROL:", StringComparison.Ordinal))
			{
				return ControllerInputIcons.TryResolve(token, out sprite);
			}
			LocalPauseSettingsService instance = LocalPauseSettingsService.Instance;
			bool flag = instance != null && instance.LastInputWasGamepad;
			fallbackText = token.ToUpperInvariant();
			GameBindingAction? gameBindingAction;
			switch (fallbackText)
			{
			case "E":
				gameBindingAction = GameBindingAction.Interact;
				break;
			case "LMB":
			case "LEFT CLICK":
			case "LEFT BUTTON":
			case "LEFT MOUSE BUTTON":
			case "LEFT MOUSE CLICK":
				gameBindingAction = GameBindingAction.LeftGrab;
				break;
			case "RMB":
			case "RIGHT CLICK":
			case "RIGHT BUTTON":
			case "RIGHT MOUSE BUTTON":
			case "RIGHT MOUSE CLICK":
				gameBindingAction = GameBindingAction.RightGrab;
				break;
			case "SPACE":
				gameBindingAction = GameBindingAction.Jump;
				break;
			case "MOVE_FORWARD":
				gameBindingAction = GameBindingAction.MoveForward;
				break;
			case "MOVE_LEFT":
				gameBindingAction = GameBindingAction.MoveLeft;
				break;
			case "MOVE_BACK":
				gameBindingAction = GameBindingAction.MoveBackward;
				break;
			case "MOVE_RIGHT":
				gameBindingAction = GameBindingAction.MoveRight;
				break;
			default:
				gameBindingAction = null;
				break;
			}
			GameBindingAction? gameBindingAction2 = gameBindingAction;
			if (gameBindingAction2.HasValue)
			{
				if (flag)
				{
					SteamInputRuntime instance2 = SteamInputRuntime.Instance;
					if (instance2 != null && instance2.HasController && SteamInputRuntime.TryResolvePromptToken(instance2.GetPromptToken(gameBindingAction2.Value), out sprite, out fallbackText))
					{
						return true;
					}
					return ControllerInputIcons.TryResolve(ControllerInputIcons.NativeToken(gameBindingAction2.Value), out sprite);
				}
				token = InputControlPath.ToHumanReadableString((instance != null) ? instance.GetBindingPath(gameBindingAction2.Value) : LocalGameKeyBindings.CreateDefaults().Get(gameBindingAction2.Value), InputControlPath.HumanReadableStringOptions.OmitDevice).ToUpperInvariant();
			}
			else
			{
				if (flag && string.Equals(token, "G", StringComparison.OrdinalIgnoreCase))
				{
					return ControllerInputIcons.TryResolve(ControllerInputIcons.ControlToken("buttonNorth"), out sprite);
				}
				if (flag && (string.Equals(token, "ESC", StringComparison.OrdinalIgnoreCase) || string.Equals(token, "ESCAPE", StringComparison.OrdinalIgnoreCase)))
				{
					if (SteamInputRuntime.Instance != null && SteamInputRuntime.Instance.TryGetMenuBackGlyph(out sprite))
					{
						return true;
					}
					return ControllerInputIcons.TryResolve(ControllerInputIcons.ControlToken("buttonEast"), out sprite);
				}
			}
			if ((object)library == null)
			{
				library = Resources.Load<InputIconLibrary>("UI/InputGlyphLibrary");
			}
			if (library != null)
			{
				return library.TryGet(token, out sprite);
			}
			return false;
		}

		public static string Format(string text)
		{
			if (string.IsNullOrEmpty(text))
			{
				return text;
			}
			if (cache.TryGetValue(text, out var value))
			{
				return value;
			}
			if ((object)atlas == null)
			{
				atlas = Resources.Load<TMP_SpriteAsset>("Sprite Assets/NeedleInputGlyphs");
			}
			if (atlas == null)
			{
				return text;
			}
			value = Tokens.Replace(text, (Match match) =>
			{
				string value2 = match.Groups["key"].Value;
				if (string.Equals(value2, "WASD", StringComparison.OrdinalIgnoreCase))
				{
					LocalPauseSettingsService instance = LocalPauseSettingsService.Instance;
					if ((object)instance != null && instance.LastInputWasGamepad)
					{
						return AsTag("MOVE_FORWARD") ?? match.Value;
					}
					string[] array = new string[4]
					{
						AsTag("MOVE_FORWARD"),
						AsTag("MOVE_LEFT"),
						AsTag("MOVE_BACK"),
						AsTag("MOVE_RIGHT")
					};
					if (!Array.Exists(array, (string part) => part == null))
					{
						return string.Join(" ", array);
					}
					return match.Value;
				}
				if (value2.Contains('/'))
				{
					string[] array2 = value2.Split('/');
					List<string> list = new List<string>();
					string[] array3 = array2;
					for (int num = 0; num < array3.Length; num++)
					{
						string text2 = AsTag(array3[num].Trim());
						if (text2 == null)
						{
							return match.Value;
						}
						list.Add(text2);
					}
					return string.Join(" ", list);
				}
				return AsTag(value2) ?? match.Value;
			});
			if (cache.Count > 512)
			{
				cache.Clear();
			}
			cache[text] = value;
			return value;
		}

		private static string AsTag(string token)
		{
			if (!TryResolve(token, out var sprite))
			{
				return null;
			}
			if (atlas.GetSpriteIndexFromName(sprite.name) >= 0)
			{
				return "<sprite=\"NeedleInputGlyphs\" name=\"" + sprite.name + "\" tint=0>";
			}
			int instanceID = sprite.GetInstanceID();
			if (!dynamicAssets.TryGetValue(instanceID, out var value))
			{
				value = ScriptableObject.CreateInstance<TMP_SpriteAsset>();
				value.name = "NeedleInputDynamic" + instanceID;
				value.hideFlags = HideFlags.HideAndDontSave;
				value.spriteSheet = sprite.texture;
				value.faceInfo = new FaceInfo
				{
					pointSize = 100f,
					scale = 1f,
					ascentLine = 90f,
					descentLine = -10f,
					lineHeight = 110f
				};
				value.material = new Material(Shader.Find("TextMeshPro/Sprite"))
				{
					hideFlags = HideFlags.HideAndDontSave
				};
				value.material.mainTexture = sprite.texture;
				Rect rect = sprite.rect;
				float num = 100f * rect.width / rect.height;
				TMP_SpriteGlyph tMP_SpriteGlyph = new TMP_SpriteGlyph(0u, new GlyphMetrics(num, 100f, 0f, 85f, num + 8f), new GlyphRect((int)rect.x, (int)rect.y, (int)rect.width, (int)rect.height), 1f, 0);
				value.spriteGlyphTable.Add(tMP_SpriteGlyph);
				value.spriteCharacterTable.Add(new TMP_SpriteCharacter(65534u, value, tMP_SpriteGlyph)
				{
					name = "input"
				});
				value.UpdateLookupTables();
				MaterialReferenceManager.AddSpriteAsset(TMP_TextUtilities.GetSimpleHashCode(value.name), value);
				dynamicAssets[instanceID] = value;
			}
			return "<sprite=\"" + value.name + "\" index=0 tint=0>";
		}

		public static void RefreshBindings()
		{
			int num = (Gamepad.current?.deviceId ?? 0) * 2;
			LocalPauseSettingsService instance = LocalPauseSettingsService.Instance;
			int num2 = num + (((object)instance != null && instance.LastInputWasGamepad) ? 1 : 0);
			if (Time.unscaledTime < nextRefresh && num2 == lastInputDeviceKey)
			{
				return;
			}
			lastInputDeviceKey = num2;
			nextRefresh = Time.unscaledTime + 0.2f;
			LocalPauseSettingsService instance2 = LocalPauseSettingsService.Instance;
			int hashCode = ControllerInputIcons.CurrentFamily().GetHashCode();
			hashCode = hashCode * 31 + ((instance2 != null && instance2.LastInputWasGamepad) ? 1 : 0);
			if (instance2 != null)
			{
				foreach (GameBindingAction value in Enum.GetValues(typeof(GameBindingAction)))
				{
					hashCode = hashCode * 31 + instance2.GetBindingPath(value).GetHashCode();
					hashCode = hashCode * 31 + instance2.GetGamepadBindingPath(value).GetHashCode();
				}
			}
			SteamInputRuntime instance3 = SteamInputRuntime.Instance;
			if ((object)instance2 != null && instance2.LastInputWasGamepad && instance3 != null && instance3.HasController)
			{
				foreach (GameBindingAction value2 in Enum.GetValues(typeof(GameBindingAction)))
				{
					hashCode = hashCode * 31 + instance3.GetActionOriginName(value2).GetHashCode();
				}
				if (instance3.TryGetMenuBackGlyph(out var sprite))
				{
					hashCode = hashCode * 31 + sprite.GetInstanceID();
				}
			}
			if (hashCode != revision)
			{
				revision = hashCode;
				cache.Clear();
				GameLocalization.RefreshInputGlyphs();
			}
		}
	}
}
