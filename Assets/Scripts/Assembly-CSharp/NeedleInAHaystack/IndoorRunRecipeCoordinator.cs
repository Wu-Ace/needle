using System;
using System.Globalization;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DefaultExecutionOrder(-1000)]
	[DisallowMultipleComponent]
	[RequireComponent(typeof(NetworkObject))]
	public sealed class IndoorRunRecipeCoordinator : NetworkBehaviour
	{
		private const string SeedArgument = "-ctr-run-seed";

		private readonly NetworkVariable<IndoorRunRecipe> replicatedRecipe = new NetworkVariable<IndoorRunRecipe>();

		private bool commandLineSeedResolved;

		private bool hasCommandLineSeed;

		private uint commandLineSeed;

		public static IndoorRunRecipeCoordinator Instance { get; private set; }

		public IndoorRunRecipe CurrentRecipe => replicatedRecipe.Value;

		public bool HasRecipe => replicatedRecipe.Value.IsInitialized;

		public uint Seed => replicatedRecipe.Value.Seed;

		public string DisplaySeed
		{
			get
			{
				if (!HasRecipe)
				{
					return string.Empty;
				}
				return replicatedRecipe.Value.Seed.ToString(CultureInfo.InvariantCulture);
			}
		}

		public event Action<IndoorRunRecipe> RecipeChanged;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			Instance = null;
		}

		private void Awake()
		{
			if (Instance != null && Instance != this)
			{
				Debug.LogError("Only one IndoorRunRecipeCoordinator may exist in the staircase scene.", this);
			}
			Instance = this;
		}

		public override void OnNetworkSpawn()
		{
			base.OnNetworkSpawn();
			NetworkVariable<IndoorRunRecipe> networkVariable = replicatedRecipe;
			networkVariable.OnValueChanged = (NetworkVariable<IndoorRunRecipe>.OnValueChangedDelegate)Delegate.Combine(networkVariable.OnValueChanged, new NetworkVariable<IndoorRunRecipe>.OnValueChangedDelegate(HandleRecipeChanged));
			if (base.IsServer)
			{
				EnsureGeneratedServer();
			}
			if (replicatedRecipe.Value.IsInitialized)
			{
				RecipeChanged?.Invoke(replicatedRecipe.Value);
			}
		}

		public override void OnNetworkDespawn()
		{
			NetworkVariable<IndoorRunRecipe> networkVariable = replicatedRecipe;
			networkVariable.OnValueChanged = (NetworkVariable<IndoorRunRecipe>.OnValueChangedDelegate)Delegate.Remove(networkVariable.OnValueChanged, new NetworkVariable<IndoorRunRecipe>.OnValueChangedDelegate(HandleRecipeChanged));
			if (Instance == this)
			{
				Instance = null;
			}
			base.OnNetworkDespawn();
		}

		public override void OnDestroy()
		{
			if (Instance == this)
			{
				Instance = null;
			}
			base.OnDestroy();
		}

		public bool TryGetStageRecipe(int stageIndex, out IndoorStageRecipe recipe)
		{
			IndoorRunRecipe value = replicatedRecipe.Value;
			if (!value.IsInitialized || stageIndex < 0 || stageIndex >= 8)
			{
				recipe = default;
				return false;
			}
			recipe = value.GetStage(stageIndex);
			return true;
		}

		public bool EnsureGeneratedServer()
		{
			if (!base.IsServer || replicatedRecipe.Value.IsInitialized)
			{
				return replicatedRecipe.Value.IsInitialized;
			}
			return RegenerateServer(ResolveNextSeed(), ResolvePartySize());
		}

		public bool RegenerateServer(uint seed, int partySize)
		{
			if (!base.IsServer)
			{
				return false;
			}
			IndoorRunRecipe indoorRunRecipe = IndoorRunRecipeGenerator.Generate(seed, partySize);
			if (!IndoorRunRecipeGenerator.TryValidate(indoorRunRecipe, out var reason))
			{
				Debug.LogError($"Rejected generated indoor recipe seed {seed}: {reason}", this);
				return false;
			}
			replicatedRecipe.Value = indoorRunRecipe;
			Debug.Log($"Indoor run recipe ready: seed={indoorRunRecipe.Seed}, party={indoorRunRecipe.PartySize}, " + $"generation={indoorRunRecipe.GenerationVersion}.", this);
			return true;
		}

		public bool RegenerateForNewRunServer()
		{
			return RegenerateServer(ResolveNextSeed(), ResolvePartySize());
		}

		private uint ResolveNextSeed()
		{
			ResolveCommandLineSeed();
			if (hasCommandLineSeed)
			{
				return commandLineSeed;
			}
			byte[] value = Guid.NewGuid().ToByteArray();
			uint num = BitConverter.ToUInt32(value, 0) ^ BitConverter.ToUInt32(value, 8);
			if (num != 0)
			{
				return num;
			}
			return 3272702491u;
		}

		private void ResolveCommandLineSeed()
		{
			if (commandLineSeedResolved)
			{
				return;
			}
			commandLineSeedResolved = true;
			string[] commandLineArgs = Environment.GetCommandLineArgs();
			for (int i = 0; i + 1 < commandLineArgs.Length; i++)
			{
				if (string.Equals(commandLineArgs[i], "-ctr-run-seed", StringComparison.OrdinalIgnoreCase))
				{
					if (uint.TryParse(commandLineArgs[i + 1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var result))
					{
						commandLineSeed = result;
						hasCommandLineSeed = true;
					}
					else
					{
						Debug.LogWarning("Ignored invalid -ctr-run-seed value '" + commandLineArgs[i + 1] + "'.", this);
					}
					break;
				}
			}
		}

		private int ResolvePartySize()
		{
			if (!(base.NetworkManager != null) || !base.NetworkManager.IsListening)
			{
				return 1;
			}
			return Mathf.Clamp(GameNetworkSession.CountPlayableClients(base.NetworkManager), 1, 4);
		}

		private void HandleRecipeChanged(IndoorRunRecipe previous, IndoorRunRecipe current)
		{
			if (!previous.Equals(current))
			{
				RecipeChanged?.Invoke(current);
			}
		}

		protected override void __initializeVariables()
		{
			if (replicatedRecipe == null)
			{
				throw new Exception("IndoorRunRecipeCoordinator.replicatedRecipe cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			replicatedRecipe.Initialize(this);
			__nameNetworkVariable(replicatedRecipe, "replicatedRecipe");
			NetworkVariableFields.Add(replicatedRecipe);
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			base.__initializeRpcs();
		}

		protected override string __getTypeName()
		{
			return "IndoorRunRecipeCoordinator";
		}
	}
}
