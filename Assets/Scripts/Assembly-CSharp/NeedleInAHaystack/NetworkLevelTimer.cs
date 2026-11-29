using System;
using NeedleInAHaystack.Gameplay;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	[RequireComponent(typeof(NetworkObject), typeof(GameLevelManager))]
	public sealed class NetworkLevelTimer : NetworkBehaviour
	{
		[SerializeField]
		private GameLevelManager levelManager;

		[SerializeField]
		private bool waitForNetworkSceneReady = true;

		private readonly NetworkVariable<LevelTimerPhase> networkPhase = new NetworkVariable<LevelTimerPhase>(LevelTimerPhase.Waiting);

		private readonly NetworkVariable<double> networkStartedAt = new NetworkVariable<double>(0.0);

		private readonly NetworkVariable<double> networkCompletionSeconds = new NetworkVariable<double>(0.0);

		private readonly NetworkVariable<float> networkClockSpeed = new NetworkVariable<float>(1f);

		private readonly NetworkVariable<float> networkNightOverride = new NetworkVariable<float>(-1f);

		private readonly LevelRunClock serverClock = new LevelRunClock();

		private bool serverSceneReady;

		public LevelTimerPhase Phase => networkPhase.Value;

		public bool IsRunning => Phase == LevelTimerPhase.Running;

		public bool IsCompleted => Phase == LevelTimerPhase.Completed;

		public double StartedAtServerTime => networkStartedAt.Value;

		public double CompletionSeconds => networkCompletionSeconds.Value;

		public double ElapsedSeconds
		{
			get
			{
				if (Phase == LevelTimerPhase.Completed)
				{
					return networkCompletionSeconds.Value;
				}
				if (Phase != LevelTimerPhase.Running || base.NetworkManager == null || !base.IsSpawned)
				{
					return 0.0;
				}
				return Math.Max(0.0, base.NetworkManager.ServerTime.Time - networkStartedAt.Value);
			}
		}

		public event Action Changed;

		public event Action<double> ServerRunCompleted;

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
		}

		public override void OnNetworkSpawn()
		{
			base.OnNetworkSpawn();
			NetworkVariable<LevelTimerPhase> networkVariable = networkPhase;
			networkVariable.OnValueChanged = (NetworkVariable<LevelTimerPhase>.OnValueChangedDelegate)Delegate.Combine(networkVariable.OnValueChanged, new NetworkVariable<LevelTimerPhase>.OnValueChangedDelegate(HandleReplicatedValueChanged));
			NetworkVariable<double> networkVariable2 = networkStartedAt;
			networkVariable2.OnValueChanged = (NetworkVariable<double>.OnValueChangedDelegate)Delegate.Combine(networkVariable2.OnValueChanged, new NetworkVariable<double>.OnValueChangedDelegate(HandleReplicatedValueChanged));
			NetworkVariable<double> networkVariable3 = networkCompletionSeconds;
			networkVariable3.OnValueChanged = (NetworkVariable<double>.OnValueChangedDelegate)Delegate.Combine(networkVariable3.OnValueChanged, new NetworkVariable<double>.OnValueChangedDelegate(HandleReplicatedValueChanged));
			NetworkVariable<float> networkVariable4 = networkClockSpeed;
			networkVariable4.OnValueChanged = (NetworkVariable<float>.OnValueChangedDelegate)Delegate.Combine(networkVariable4.OnValueChanged, new NetworkVariable<float>.OnValueChangedDelegate(HandleClockTuningChanged));
			NetworkVariable<float> networkVariable5 = networkNightOverride;
			networkVariable5.OnValueChanged = (NetworkVariable<float>.OnValueChangedDelegate)Delegate.Combine(networkVariable5.OnValueChanged, new NetworkVariable<float>.OnValueChangedDelegate(HandleClockTuningChanged));
			ApplySharedClockTuning();
			if (base.IsServer)
			{
				levelManager.LevelReset += HandleLevelReset;
				levelManager.LevelCompleted += HandleLevelCompleted;
				serverSceneReady = !waitForNetworkSceneReady;
				if (serverSceneReady)
				{
					BeginRunServer();
				}
			}
			Changed?.Invoke();
		}

		public override void OnNetworkDespawn()
		{
			if (base.IsServer && IsRunning)
			{
				CampaignProgressService.Instance?.TryPersistRunClock(ElapsedSeconds);
			}
			NetworkVariable<LevelTimerPhase> networkVariable = networkPhase;
			networkVariable.OnValueChanged = (NetworkVariable<LevelTimerPhase>.OnValueChangedDelegate)Delegate.Remove(networkVariable.OnValueChanged, new NetworkVariable<LevelTimerPhase>.OnValueChangedDelegate(HandleReplicatedValueChanged));
			NetworkVariable<double> networkVariable2 = networkStartedAt;
			networkVariable2.OnValueChanged = (NetworkVariable<double>.OnValueChangedDelegate)Delegate.Remove(networkVariable2.OnValueChanged, new NetworkVariable<double>.OnValueChangedDelegate(HandleReplicatedValueChanged));
			NetworkVariable<double> networkVariable3 = networkCompletionSeconds;
			networkVariable3.OnValueChanged = (NetworkVariable<double>.OnValueChangedDelegate)Delegate.Remove(networkVariable3.OnValueChanged, new NetworkVariable<double>.OnValueChangedDelegate(HandleReplicatedValueChanged));
			NetworkVariable<float> networkVariable4 = networkClockSpeed;
			networkVariable4.OnValueChanged = (NetworkVariable<float>.OnValueChangedDelegate)Delegate.Remove(networkVariable4.OnValueChanged, new NetworkVariable<float>.OnValueChangedDelegate(HandleClockTuningChanged));
			NetworkVariable<float> networkVariable5 = networkNightOverride;
			networkVariable5.OnValueChanged = (NetworkVariable<float>.OnValueChangedDelegate)Delegate.Remove(networkVariable5.OnValueChanged, new NetworkVariable<float>.OnValueChangedDelegate(HandleClockTuningChanged));
			RunClock.DebugSpeedMultiplier = 1f;
			ProceduralCampaignLevel.NightDebugOverride = -1f;
			if (base.IsServer && levelManager != null)
			{
				levelManager.LevelReset -= HandleLevelReset;
				levelManager.LevelCompleted -= HandleLevelCompleted;
			}
			serverClock.Clear();
			serverSceneReady = false;
			base.OnNetworkDespawn();
		}

		public bool RestartRunServer()
		{
			if (!base.IsSpawned || !base.IsServer || base.NetworkManager == null)
			{
				return false;
			}
			serverSceneReady = true;
			BeginRunServer();
			return true;
		}

		public bool SetSharedClockTuningServer(float speedMultiplier, float nightOverride)
		{
			if (!base.IsSpawned || !base.IsServer)
			{
				return false;
			}
			networkClockSpeed.Value = Mathf.Clamp(speedMultiplier, 0.25f, 8f);
			if (!Mathf.Approximately(networkClockSpeed.Value, 1f))
			{
				HaystackDirector.ActiveServerDirector?.MarkLeaderboardTaintedServer("clock_speed");
			}
			networkNightOverride.Value = ((nightOverride < 0f) ? (-1f) : Mathf.Clamp01(nightOverride));
			ApplySharedClockTuning();
			return true;
		}

		private void HandleClockTuningChanged(float _, float __)
		{
			ApplySharedClockTuning();
		}

		private void ApplySharedClockTuning()
		{
			RunClock.DebugSpeedMultiplier = networkClockSpeed.Value;
			ProceduralCampaignLevel.NightDebugOverride = networkNightOverride.Value;
			if (NeedleGameMode.ProjectEnabled)
			{
				NeedleGameMode.ForceNeutralEnvironment();
			}
		}

		public bool RestoreRunningElapsedServer(double elapsedSeconds)
		{
			if (!base.IsSpawned || !base.IsServer || base.NetworkManager == null || Phase != LevelTimerPhase.Running || double.IsNaN(elapsedSeconds) || double.IsInfinity(elapsedSeconds) || elapsedSeconds <= 0.0)
			{
				return false;
			}
			double num = Math.Max(0.0, base.NetworkManager.ServerTime.Time);
			double value = num - elapsedSeconds;
			serverClock.RestoreRunning(num, elapsedSeconds);
			networkStartedAt.Value = value;
			Changed?.Invoke();
			return true;
		}

		public bool RestoreCompletedRunServer(double completionSeconds)
		{
			if (!base.IsSpawned || !base.IsServer || base.NetworkManager == null || double.IsNaN(completionSeconds) || double.IsInfinity(completionSeconds) || completionSeconds < 0.0)
			{
				return false;
			}
			serverSceneReady = true;
			serverClock.RestoreCompleted(completionSeconds);
			networkStartedAt.Value = Math.Max(0.0, base.NetworkManager.ServerTime.Time - completionSeconds);
			networkCompletionSeconds.Value = completionSeconds;
			networkPhase.Value = LevelTimerPhase.Completed;
			Changed?.Invoke();
			return true;
		}

		private void HandleLevelReset()
		{
			if (base.IsServer && serverSceneReady)
			{
				BeginRunServer();
			}
		}

		private void HandleLevelCompleted()
		{
			if (base.IsServer && !(base.NetworkManager == null) && serverClock.TryComplete(base.NetworkManager.ServerTime.Time))
			{
				networkCompletionSeconds.Value = serverClock.CompletionSeconds;
				networkPhase.Value = LevelTimerPhase.Completed;
				ServerRunCompleted?.Invoke(serverClock.CompletionSeconds);
				Changed?.Invoke();
			}
		}

		private void BeginRunServer()
		{
			if (base.IsServer && !(base.NetworkManager == null))
			{
				serverClock.Start(base.NetworkManager.ServerTime.Time);
				networkStartedAt.Value = serverClock.StartedAt;
				networkCompletionSeconds.Value = 0.0;
				networkPhase.Value = LevelTimerPhase.Running;
				Changed?.Invoke();
			}
		}

		private void HandleReplicatedValueChanged<T>(T _, T __)
		{
			if (!base.IsServer)
			{
				Changed?.Invoke();
			}
		}

		protected override void __initializeVariables()
		{
			if (networkPhase == null)
			{
				throw new Exception("NetworkLevelTimer.networkPhase cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkPhase.Initialize(this);
			__nameNetworkVariable(networkPhase, "networkPhase");
			NetworkVariableFields.Add(networkPhase);
			if (networkStartedAt == null)
			{
				throw new Exception("NetworkLevelTimer.networkStartedAt cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkStartedAt.Initialize(this);
			__nameNetworkVariable(networkStartedAt, "networkStartedAt");
			NetworkVariableFields.Add(networkStartedAt);
			if (networkCompletionSeconds == null)
			{
				throw new Exception("NetworkLevelTimer.networkCompletionSeconds cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkCompletionSeconds.Initialize(this);
			__nameNetworkVariable(networkCompletionSeconds, "networkCompletionSeconds");
			NetworkVariableFields.Add(networkCompletionSeconds);
			if (networkClockSpeed == null)
			{
				throw new Exception("NetworkLevelTimer.networkClockSpeed cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkClockSpeed.Initialize(this);
			__nameNetworkVariable(networkClockSpeed, "networkClockSpeed");
			NetworkVariableFields.Add(networkClockSpeed);
			if (networkNightOverride == null)
			{
				throw new Exception("NetworkLevelTimer.networkNightOverride cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkNightOverride.Initialize(this);
			__nameNetworkVariable(networkNightOverride, "networkNightOverride");
			NetworkVariableFields.Add(networkNightOverride);
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			base.__initializeRpcs();
		}

		protected override string __getTypeName()
		{
			return "NetworkLevelTimer";
		}
	}
}
