using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	[RequireComponent(typeof(NetworkObject), typeof(PhysicsPlayerController))]
	public sealed class NetworkPlayerNameTag : NetworkBehaviour
	{
		private const int MaximumNameLength = 32;

		[SerializeField]
		private PhysicsPlayerController player;

		[SerializeField]
		private Transform anchor;

		[Tooltip("Fallback font when the shared main game font is unavailable.")]
		[SerializeField]
		private TMP_FontAsset themeFont;

		[SerializeField]
		[Range(0.02f, 0.2f)]
		private float characterSize = 0.03f;

		[SerializeField]
		[Min(3f)]
		private float maximumVisibleDistance = 34f;

		[SerializeField]
		private Color nameColor = Color.white;

		[Tooltip("Metres above a downed crew member's head the tag sits, so it clears the body.")]
		[SerializeField]
		[Min(0f)]
		private float downedTagRise = 0.55f;

		private readonly NetworkVariable<FixedString64Bytes> replicatedName = new NetworkVariable<FixedString64Bytes>();

		private GameObject visualRoot;

		private TMP_Text nameText;

		private Renderer textRenderer;

		private CrewRagdoll ragdoll;

		private bool tagDisplaced;

		private Vector3 restingLocalPosition;

		public string DisplayName
		{
			get
			{
				string text = replicatedName.Value.ToString();
				if (!string.IsNullOrWhiteSpace(text))
				{
					return text;
				}
				return BuildFallbackName(base.OwnerClientId);
			}
		}

		private void Reset()
		{
			player = GetComponent<PhysicsPlayerController>();
		}

		private void Awake()
		{
			if (player == null)
			{
				player = GetComponent<PhysicsPlayerController>();
			}
			if (ragdoll == null)
			{
				ragdoll = GetComponent<CrewRagdoll>();
			}
		}

		public override void OnNetworkSpawn()
		{
			base.OnNetworkSpawn();
			NetworkVariable<FixedString64Bytes> networkVariable = replicatedName;
			networkVariable.OnValueChanged = (NetworkVariable<FixedString64Bytes>.OnValueChangedDelegate)Delegate.Combine(networkVariable.OnValueChanged, new NetworkVariable<FixedString64Bytes>.OnValueChangedDelegate(HandleNameChanged));
			EnsureVisual();
			ApplyName();
			if (base.IsOwner)
			{
				SubmitDisplayNameServerRpc(ResolveLocalSteamName());
			}
		}

		public override void OnNetworkDespawn()
		{
			NetworkVariable<FixedString64Bytes> networkVariable = replicatedName;
			networkVariable.OnValueChanged = (NetworkVariable<FixedString64Bytes>.OnValueChangedDelegate)Delegate.Remove(networkVariable.OnValueChanged, new NetworkVariable<FixedString64Bytes>.OnValueChangedDelegate(HandleNameChanged));
			DestroyVisual();
			base.OnNetworkDespawn();
		}

		private void LateUpdate()
		{
			if (!(visualRoot == null) && !(textRenderer == null))
			{
				FollowRagdollHead();
				Camera main = Camera.main;
				bool flag = FilmCameraController.IsActive || MarketingStagingController.IsActive;
				bool flag2 = main != null && Vector3.SqrMagnitude(main.transform.position - visualRoot.transform.position) <= maximumVisibleDistance * maximumVisibleDistance;
				LocalPauseSettingsService instance = LocalPauseSettingsService.Instance;
				bool flag3 = ((object)instance == null || instance.EffectiveSettings?.hideNametags != true) && main != null && (player == null || (!player.IsAdminHiddenFromLocalViewer && !player.IsDeveloperSpectator)) && (flag || !base.IsOwner) && (flag | flag2);
				textRenderer.enabled = flag3;
				if (flag3)
				{
					visualRoot.transform.rotation = Quaternion.LookRotation(visualRoot.transform.position - main.transform.position, main.transform.up);
				}
			}
		}

		private void FollowRagdollHead()
		{
			if (ragdoll == null || !ragdoll.IsRagdolling)
			{
				if (tagDisplaced)
				{
					tagDisplaced = false;
					visualRoot.transform.localPosition = restingLocalPosition;
				}
				return;
			}
			Transform headAnchor = ragdoll.HeadAnchor;
			if (!(headAnchor == null))
			{
				if (!tagDisplaced)
				{
					tagDisplaced = true;
					restingLocalPosition = visualRoot.transform.localPosition;
				}
				visualRoot.transform.position = headAnchor.position + Vector3.up * downedTagRise;
			}
		}

		[ServerRpc]
		private void SubmitDisplayNameServerRpc(FixedString64Bytes proposedName)
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				if (base.OwnerClientId != networkManager.LocalClientId)
				{
					if (networkManager.LogLevel <= LogLevel.Normal)
					{
						Debug.LogError("Only the owner can invoke a ServerRpc that requires ownership!");
					}
					return;
				}
				ServerRpcParams serverRpcParams = default;
				FastBufferWriter bufferWriter = __beginSendServerRpc(3930992151u, serverRpcParams, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in proposedName, default(FastBufferWriter.ForFixedStrings));
				__endSendServerRpc(ref bufferWriter, 3930992151u, serverRpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsServer || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				replicatedName.Value = ToReplicatedName(SanitizeDisplayName(proposedName.ToString(), base.OwnerClientId));
			}
		}

		public static string SanitizeDisplayName(string value, ulong clientId)
		{
			if (string.IsNullOrWhiteSpace(value))
			{
				return BuildFallbackName(clientId);
			}
			try
			{
				value = value.Normalize(NormalizationForm.FormKC);
			}
			catch (ArgumentException)
			{
			}
			value = PlainMathLetters(value);
			value = value.Trim();
			char[] array = new char[Mathf.Min(value.Length, 32)];
			int num = 0;
			for (int i = 0; i < value.Length; i++)
			{
				if (num >= array.Length)
				{
					break;
				}
				char c = value[i];
				if (char.IsControl(c) || c == '\n' || c == '\r')
				{
					continue;
				}
				if (char.IsHighSurrogate(c))
				{
					if (i + 1 < value.Length && char.IsLowSurrogate(value[i + 1]))
					{
						if (num + 2 > array.Length)
						{
							break;
						}
						array[num++] = c;
						array[num++] = value[++i];
					}
				}
				else if (!char.IsLowSurrogate(c))
				{
					array[num++] = c;
				}
			}
			string text = new string(array, 0, num).Trim();
			if (!string.IsNullOrWhiteSpace(text))
			{
				return text;
			}
			return BuildFallbackName(clientId);
		}

		private static string BuildFallbackName(ulong clientId)
		{
			return $"Crew {clientId + 1}";
		}

		internal static string PlainMathLetters(string value)
		{
			if (string.IsNullOrEmpty(value) || value.IndexOf('\ud835') < 0)
			{
				return value;
			}
			StringBuilder stringBuilder = new StringBuilder(value.Length);
			for (int i = 0; i < value.Length; i++)
			{
				if (char.IsHighSurrogate(value[i]) && i + 1 < value.Length && char.IsLowSurrogate(value[i + 1]))
				{
					int num = char.ConvertToUtf32(value[i], value[i + 1]);
					if (num >= 119808 && num <= 120483)
					{
						int num2 = (num - 119808) % 52;
						stringBuilder.Append((char)((num2 < 26) ? (65 + num2) : (97 + num2 - 26)));
						i++;
						continue;
					}
					if (num >= 120782 && num <= 120831)
					{
						stringBuilder.Append((char)(48 + (num - 120782) % 10));
						i++;
						continue;
					}
				}
				stringBuilder.Append(value[i]);
			}
			return stringBuilder.ToString();
		}

		internal static FixedString64Bytes ToReplicatedName(string value)
		{
			FixedString64Bytes fs = default;
			FixedStringMethods.CopyFromTruncated(ref fs, value ?? string.Empty);
			return fs;
		}

		private static FixedString64Bytes ResolveLocalSteamName()
		{
			return ToReplicatedName(SteamLobbySessionAdapter.GetLocalPersonaNameOrEmpty());
		}

		private void EnsureVisual()
		{
			if (!(visualRoot != null))
			{
				visualRoot = new GameObject("Remote Player Name Tag");
				visualRoot.transform.SetParent((anchor != null) ? anchor : base.transform, worldPositionStays: false);
				visualRoot.transform.localPosition = ((anchor != null) ? Vector3.zero : new Vector3(0f, 3.25f, 0f));
				TextMeshPro textMeshPro = CreateWorldLabel(visualRoot, characterSize * 64f, nameColor, themeFont);
				textMeshPro.text = DisplayName;
				PlainTextOutline.Apply(textMeshPro, Color.black, 0.4f);
				nameText = textMeshPro;
				textRenderer = textMeshPro.renderer;
				textRenderer.shadowCastingMode = ShadowCastingMode.Off;
				textRenderer.receiveShadows = false;
			}
		}

		internal static TextMeshPro CreateWorldLabel(GameObject root, float size, Color color, TMP_FontAsset fallbackFont = null)
		{
			TextMeshPro textMeshPro = root.AddComponent<TextMeshPro>();
			TMP_FontAsset tMP_FontAsset = ((GameUiTypography.MainFont != null) ? GameUiTypography.MainFont : fallbackFont);
			if (tMP_FontAsset != null)
			{
				textMeshPro.font = tMP_FontAsset;
			}
			textMeshPro.alignment = TextAlignmentOptions.Center;
			textMeshPro.fontStyle = FontStyles.Bold;
			textMeshPro.fontSize = size;
			textMeshPro.textWrappingMode = TextWrappingModes.NoWrap;
			textMeshPro.rectTransform.sizeDelta = new Vector2(6f, 1f);
			textMeshPro.color = color;
			textMeshPro.renderer.shadowCastingMode = ShadowCastingMode.Off;
			textMeshPro.renderer.receiveShadows = false;
			return textMeshPro;
		}

		private void HandleNameChanged(FixedString64Bytes _, FixedString64Bytes __)
		{
			ApplyName();
		}

		private void ApplyName()
		{
			if (!(nameText == null))
			{
				string value = DrawableName(nameText, DisplayName, base.OwnerClientId);
				nameText.text = GameLocalization.PlayerText(value);
			}
		}

		internal static string DrawableName(TMP_Text label, string name, ulong clientId)
		{
			TMP_FontAsset tMP_FontAsset = ((label != null) ? label.font : null);
			if (tMP_FontAsset == null || string.IsNullOrEmpty(name) || tMP_FontAsset.HasCharacters(name, out var missingCharacters, searchFallbacks: true, tryAddCharacter: true) || missingCharacters == null)
			{
				return name;
			}
			HashSet<uint> hashSet = new HashSet<uint>(missingCharacters);
			StringBuilder stringBuilder = new StringBuilder(name.Length);
			bool flag = false;
			int num;
			for (num = 0; num < name.Length; num++)
			{
				char c = name[num];
				int num2 = ((!char.IsHighSurrogate(c) || num + 1 >= name.Length || !char.IsLowSurrogate(name[num + 1])) ? 1 : 2);
				uint item = (uint)((num2 == 2) ? char.ConvertToUtf32(c, name[num + 1]) : c);
				if (char.IsWhiteSpace(c) || !hashSet.Contains(item))
				{
					stringBuilder.Append(name, num, num2);
					flag |= !char.IsWhiteSpace(c);
				}
				num += num2 - 1;
			}
			string text = stringBuilder.ToString().Trim();
			if (!flag || text.Length <= 0)
			{
				return GameLocalization.Format("Crew {0}", clientId + 1);
			}
			return text;
		}

		private void DestroyVisual()
		{
			if (visualRoot != null)
			{
				UnityEngine.Object.Destroy(visualRoot);
			}
			visualRoot = null;
			nameText = null;
			textRenderer = null;
		}

		protected override void __initializeVariables()
		{
			if (replicatedName == null)
			{
				throw new Exception("NetworkPlayerNameTag.replicatedName cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			replicatedName.Initialize(this);
			__nameNetworkVariable(replicatedName, "replicatedName");
			NetworkVariableFields.Add(replicatedName);
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			__registerRpc(3930992151u, __rpc_handler_3930992151, "SubmitDisplayNameServerRpc", RpcInvokePermission.Owner);
			base.__initializeRpcs();
		}

		private static void __rpc_handler_3930992151(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				return;
			}
			if (rpcParams.Server.Receive.SenderClientId != target.OwnerClientId)
			{
				if (networkManager.LogLevel <= LogLevel.Normal)
				{
					Debug.LogError("Only the owner can invoke a ServerRpc that requires ownership!");
				}
			}
			else
			{
				reader.ReadValueSafe(out FixedString64Bytes value, default(FastBufferWriter.ForFixedStrings));
				((NetworkPlayerNameTag)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((NetworkPlayerNameTag)target).SubmitDisplayNameServerRpc(value);
				((NetworkPlayerNameTag)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		protected override string __getTypeName()
		{
			return "NetworkPlayerNameTag";
		}
	}
}
