using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace NeedleInAHaystack.Gameplay
{
	internal sealed class BenchSeatPresentation : MonoBehaviour
	{
		private HayInventoryWorldItem bench;

		private readonly List<ulong> sitters = new List<ulong>();

		private readonly List<CapsuleCollider> hiddenCapsules = new List<CapsuleCollider>();

		private readonly List<PhysicsPlayerController> seenPlayers = new List<PhysicsPlayerController>();

		private readonly List<PhysicsPlayerController> players = new List<PhysicsPlayerController>();

		private void Update()
		{
			if (bench == null)
			{
				bench = GetComponentInParent<HayInventoryWorldItem>();
			}
			if (bench == null || !bench.IsSpawned || !bench.ToolActive || bench.Tool != HayTool.Bench)
			{
				RestoreCapsules();
				return;
			}
			HaystackDirector.CopyBenchSitters(bench.DropId, sitters);
			SyncReplicaCapsules();
			TickLocalStandUp();
		}

		private void TickLocalStandUp()
		{
			NetworkManager singleton = NetworkManager.Singleton;
			PhysicsPlayerController physicsPlayerController = ((singleton != null && singleton.LocalClient != null && singleton.LocalClient.PlayerObject != null) ? singleton.LocalClient.PlayerObject.GetComponent<PhysicsPlayerController>() : null);
			if (physicsPlayerController == null || !physicsPlayerController.IsOwner || !physicsPlayerController.AcceptGameplayInput || !sitters.Contains(physicsPlayerController.OwnerClientId))
			{
				return;
			}
			LocalPauseSettingsService instance = LocalPauseSettingsService.Instance;
			bool num;
			if (!(instance != null))
			{
				if (Keyboard.current == null)
				{
					return;
				}
				num = Keyboard.current.spaceKey.wasPressedThisFrame;
			}
			else
			{
				num = instance.WasBindingPressedThisFrame(GameBindingAction.Jump);
			}
			if (num)
			{
				HaystackDirector.StandFromBenchOwner(physicsPlayerController);
			}
		}

		private void SyncReplicaCapsules()
		{
			for (int num = hiddenCapsules.Count - 1; num >= 0; num--)
			{
				PhysicsPlayerController physicsPlayerController = seenPlayers[num];
				if (!(physicsPlayerController != null) || !physicsPlayerController.IsSpawned || !sitters.Contains(physicsPlayerController.OwnerClientId))
				{
					if (hiddenCapsules[num] != null)
					{
						hiddenCapsules[num].enabled = true;
					}
					hiddenCapsules.RemoveAt(num);
					seenPlayers.RemoveAt(num);
				}
			}
			if (sitters.Count == 0)
			{
				return;
			}
			PhysicsPlayerController.CopySpawnedPlayers(players);
			for (int i = 0; i < players.Count; i++)
			{
				PhysicsPlayerController physicsPlayerController2 = players[i];
				if (!(physicsPlayerController2 == null) && !physicsPlayerController2.IsOwner && sitters.Contains(physicsPlayerController2.OwnerClientId) && !seenPlayers.Contains(physicsPlayerController2))
				{
					CapsuleCollider component = physicsPlayerController2.GetComponent<CapsuleCollider>();
					if (!(component == null) && component.enabled)
					{
						component.enabled = false;
						hiddenCapsules.Add(component);
						seenPlayers.Add(physicsPlayerController2);
					}
				}
			}
		}

		private void RestoreCapsules()
		{
			for (int i = 0; i < hiddenCapsules.Count; i++)
			{
				if (hiddenCapsules[i] != null)
				{
					hiddenCapsules[i].enabled = true;
				}
			}
			hiddenCapsules.Clear();
			seenPlayers.Clear();
		}

		private void OnDisable()
		{
			RestoreCapsules();
		}
	}
}
