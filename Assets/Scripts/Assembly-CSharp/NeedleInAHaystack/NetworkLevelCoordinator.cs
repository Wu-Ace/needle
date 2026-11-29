using System;
using NeedleInAHaystack.Gameplay;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	[RequireComponent(typeof(NetworkObject), typeof(GameLevelManager))]
	public sealed class NetworkLevelCoordinator : NetworkBehaviour
	{
		[SerializeField]
		private GameLevelManager levelManager;

		[SerializeField]
		[Min(0.25f)]
		private float playerResetCooldown = 2f;

		private readonly NetworkVariable<int> networkPartySize = new NetworkVariable<int>(1);

		private readonly NetworkVariable<bool> networkComplete = new NetworkVariable<bool>(value: false);

		private double lastResetTime = double.NegativeInfinity;

		public static NetworkLevelCoordinator Instance { get; private set; }

		public int PartySize => networkPartySize.Value;

		public bool IsComplete => networkComplete.Value;

		public bool CanLocalPlayerReset
		{
			get
			{
				if (base.IsSpawned)
				{
					return base.IsServer;
				}
				return false;
			}
		}

		public event Action Changed;

		private void Reset()
		{
			levelManager = GetComponent<GameLevelManager>();
		}

		private void Awake()
		{
			if (levelManager == null)
			{
				levelManager = GetComponent<GameLevelManager>();
			}
			Instance = this;
		}

		public override void OnDestroy()
		{
			if (Instance == this)
			{
				Instance = null;
			}
			base.OnDestroy();
		}

		public override void OnNetworkSpawn()
		{
			base.OnNetworkSpawn();
			NetworkVariable<int> networkVariable = networkPartySize;
			networkVariable.OnValueChanged = (NetworkVariable<int>.OnValueChangedDelegate)Delegate.Combine(networkVariable.OnValueChanged, new NetworkVariable<int>.OnValueChangedDelegate(HandlePartySizeChanged));
			NetworkVariable<bool> networkVariable2 = networkComplete;
			networkVariable2.OnValueChanged = (NetworkVariable<bool>.OnValueChangedDelegate)Delegate.Combine(networkVariable2.OnValueChanged, new NetworkVariable<bool>.OnValueChangedDelegate(HandleCompletionChanged));
			if (base.IsServer)
			{
				levelManager.LevelCompleted += HandleLevelCompleted;
				base.NetworkManager.OnClientConnectedCallback += HandleRosterChanged;
				base.NetworkManager.OnClientDisconnectCallback += HandleRosterChanged;
				if (NeedleGameMode.IsGameplayScene(this))
				{
					int num = Mathf.Clamp(GameNetworkSession.CountPlayableClients(base.NetworkManager), 1, 6);
					networkPartySize.Value = num;
					levelManager.SetPartySize(num);
				}
				else
				{
					ResetAuthoritativeLevel(bypassCooldown: true);
				}
			}
			Changed?.Invoke();
		}

		public override void OnNetworkDespawn()
		{
			NetworkVariable<int> networkVariable = networkPartySize;
			networkVariable.OnValueChanged = (NetworkVariable<int>.OnValueChangedDelegate)Delegate.Remove(networkVariable.OnValueChanged, new NetworkVariable<int>.OnValueChangedDelegate(HandlePartySizeChanged));
			NetworkVariable<bool> networkVariable2 = networkComplete;
			networkVariable2.OnValueChanged = (NetworkVariable<bool>.OnValueChangedDelegate)Delegate.Remove(networkVariable2.OnValueChanged, new NetworkVariable<bool>.OnValueChangedDelegate(HandleCompletionChanged));
			if (base.IsServer && base.NetworkManager != null)
			{
				levelManager.LevelCompleted -= HandleLevelCompleted;
				base.NetworkManager.OnClientConnectedCallback -= HandleRosterChanged;
				base.NetworkManager.OnClientDisconnectCallback -= HandleRosterChanged;
			}
			base.OnNetworkDespawn();
		}

		public void ResetLevelFromUi()
		{
			if (CanLocalPlayerReset)
			{
				ResetAuthoritativeLevel();
			}
		}

		public bool RestoreCompletedLevelServer()
		{
			if (!base.IsSpawned || !base.IsServer)
			{
				return false;
			}
			networkComplete.Value = true;
			Changed?.Invoke();
			return true;
		}

		private void HandleRosterChanged(ulong _)
		{
			if (base.IsServer)
			{
				int num = ((!(base.NetworkManager != null)) ? 1 : Mathf.Clamp(GameNetworkSession.CountPlayableClients(base.NetworkManager), 1, 6));
				networkPartySize.Value = num;
				levelManager.SetPartySize(num);
				Changed?.Invoke();
			}
		}

		private void ResetAuthoritativeLevel(bool bypassCooldown = false)
		{
			if (!base.IsServer)
			{
				return;
			}
			double unscaledTimeAsDouble = Time.unscaledTimeAsDouble;
			if (bypassCooldown || !(unscaledTimeAsDouble - lastResetTime < (double)playerResetCooldown))
			{
				lastResetTime = unscaledTimeAsDouble;
				TwoHandGrabController[] array = UnityEngine.Object.FindObjectsByType<TwoHandGrabController>(FindObjectsSortMode.None);
				for (int i = 0; i < array.Length; i++)
				{
					array[i].ForceReleaseAllServer();
				}
				PhysicsPlayerController[] array2 = UnityEngine.Object.FindObjectsByType<PhysicsPlayerController>(FindObjectsSortMode.None);
				for (int j = 0; j < array2.Length; j++)
				{
					array2[j].ResetToSpawnServer();
				}
				int num = ((!(base.NetworkManager != null)) ? 1 : Mathf.Clamp(GameNetworkSession.CountPlayableClients(base.NetworkManager), 1, 6));
				networkPartySize.Value = num;
				networkComplete.Value = false;
				levelManager.InitializeLevel(num);
				Changed?.Invoke();
			}
		}

		private void Update()
		{
			if (base.IsSpawned && base.IsServer && !networkComplete.Value && levelManager != null && levelManager.IsComplete)
			{
				networkComplete.Value = true;
				Changed?.Invoke();
			}
		}

		private void HandleLevelCompleted()
		{
			if (base.IsServer && base.IsSpawned)
			{
				networkComplete.Value = true;
				Changed?.Invoke();
			}
		}

		private void HandlePartySizeChanged(int _, int __)
		{
			Changed?.Invoke();
		}

		private void HandleCompletionChanged(bool _, bool __)
		{
			Changed?.Invoke();
		}

		public void FailRunServer()
		{
			if (base.IsServer)
			{
				ResetAuthoritativeLevel(bypassCooldown: true);
			}
		}

		protected override void __initializeVariables()
		{
			if (networkPartySize == null)
			{
				throw new Exception("NetworkLevelCoordinator.networkPartySize cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkPartySize.Initialize(this);
			__nameNetworkVariable(networkPartySize, "networkPartySize");
			NetworkVariableFields.Add(networkPartySize);
			if (networkComplete == null)
			{
				throw new Exception("NetworkLevelCoordinator.networkComplete cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkComplete.Initialize(this);
			__nameNetworkVariable(networkComplete, "networkComplete");
			NetworkVariableFields.Add(networkComplete);
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			base.__initializeRpcs();
		}

		protected override string __getTypeName()
		{
			return "NetworkLevelCoordinator";
		}
	}
}
