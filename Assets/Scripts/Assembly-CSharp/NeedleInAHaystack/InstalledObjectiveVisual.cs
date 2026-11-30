using System;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class InstalledObjectiveVisual : NetworkBehaviour
	{
		private readonly NetworkVariable<bool> networkInstalled = new NetworkVariable<bool>(value: false);

		public bool IsInstalled => networkInstalled.Value;

		public override void OnNetworkSpawn()
		{
			base.OnNetworkSpawn();
			NetworkVariable<bool> networkVariable = networkInstalled;
			networkVariable.OnValueChanged = (NetworkVariable<bool>.OnValueChangedDelegate)Delegate.Combine(networkVariable.OnValueChanged, new NetworkVariable<bool>.OnValueChangedDelegate(HandleInstalledChanged));
			if (networkInstalled.Value)
			{
				ApplyColliders(enabled: false);
			}
		}

		public override void OnNetworkDespawn()
		{
			NetworkVariable<bool> networkVariable = networkInstalled;
			networkVariable.OnValueChanged = (NetworkVariable<bool>.OnValueChangedDelegate)Delegate.Remove(networkVariable.OnValueChanged, new NetworkVariable<bool>.OnValueChangedDelegate(HandleInstalledChanged));
			base.OnNetworkDespawn();
		}

		public void MarkInstalledServer()
		{
			if (base.IsSpawned && base.IsServer && !networkInstalled.Value)
			{
				networkInstalled.Value = true;
				ApplyColliders(enabled: false);
			}
		}

		public void ClearInstalledServer()
		{
			if (base.IsSpawned && base.IsServer && networkInstalled.Value)
			{
				networkInstalled.Value = false;
				ApplyColliders(enabled: true);
			}
		}

		private void HandleInstalledChanged(bool _, bool current)
		{
			ApplyColliders(!current);
		}

		private void ApplyColliders(bool enabled)
		{
			Collider[] componentsInChildren = GetComponentsInChildren<Collider>(includeInactive: true);
			for (int i = 0; i < componentsInChildren.Length; i++)
			{
				componentsInChildren[i].enabled = enabled;
			}
		}

		protected override void __initializeVariables()
		{
			if (networkInstalled == null)
			{
				throw new Exception("InstalledObjectiveVisual.networkInstalled cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkInstalled.Initialize(this);
			__nameNetworkVariable(networkInstalled, "networkInstalled");
			NetworkVariableFields.Add(networkInstalled);
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			base.__initializeRpcs();
		}

		protected override string __getTypeName()
		{
			return "InstalledObjectiveVisual";
		}
	}
}
