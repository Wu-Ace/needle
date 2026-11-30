using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal sealed class RobotVacuumPresentation : MonoBehaviour
	{
		private HayInventoryWorldItem machine;

		private Transform model;

		private Transform[] wheels;

		private float groundOffset;

		private double lastSoundPhaseStart = double.NaN;

		private double nextActionSound;

		private byte lastSoundPhase;

		internal void Configure(HayInventoryWorldItem value)
		{
			machine = value;
			model = base.transform.Find("Model");
			if (model != null)
			{
				groundOffset = Mathf.Max(0f, model.localPosition.y - 0.02f);
			}
			List<Transform> list = new List<Transform>();
			if (model != null)
			{
				Transform[] componentsInChildren = model.GetComponentsInChildren<Transform>(includeInactive: true);
				foreach (Transform transform in componentsInChildren)
				{
					string text = transform.name.ToLowerInvariant();
					if (text.Contains("wheel") || text.Contains("tire") || text.Contains("tyre"))
					{
						list.Add(transform);
					}
				}
			}
			wheels = list.ToArray();
		}

		private void LateUpdate()
		{
			if (!(machine == null) && !(model == null) && machine.IsSpawned)
			{
				AutomationFlightState state = machine.PresentedAutomation(out var renderTime);
				UpdateActionAudio(state, renderTime);
				float t = AutomationMotion.Progress(state, renderTime);
				Vector3 vector = ((state.Phase == 0) ? machine.transform.position : Vector3.Lerp(state.From, state.To, Mathf.SmoothStep(0f, 1f, t)));
				if (RobotVacuumGrounding.TryResolve(vector, machine.transform, out var grounded))
				{
					vector = grounded;
				}
				model.position = vector + Vector3.up * groundOffset;
				Vector3 forward = Vector3.ProjectOnPlane(state.To - state.From, Vector3.up);
				if (forward.sqrMagnitude > 0.01f)
				{
					model.rotation = Quaternion.Slerp(model.rotation, Quaternion.LookRotation(forward), 1f - Mathf.Exp(-10f * Time.deltaTime));
				}
				float num = ((state.Duration > 0.01f) ? (Vector3.Distance(state.From, state.To) / state.Duration) : 0f);
				Transform[] array = wheels;
				for (int i = 0; i < array.Length; i++)
				{
					array[i].Rotate(Vector3.up, num * 260f * Time.deltaTime, Space.Self);
				}
			}
		}

		private void UpdateActionAudio(AutomationFlightState state, double now)
		{
			if (lastSoundPhaseStart == state.Started && lastSoundPhase == state.Phase)
			{
				return;
			}
			bool num = !double.IsNaN(lastSoundPhaseStart);
			lastSoundPhaseStart = state.Started;
			lastSoundPhase = state.Phase;
			if (num && machine.ToolActive && machine.HasPower && !machine.IsHeld && !(now < nextActionSound))
			{
				byte phase = state.Phase;
				if ((phase == 1 || phase == 2 || phase == 3) && !(state.Duration <= 0f) && !(now < state.Started) && !(now - state.Started > 0.5) && !((state.To - state.From).sqrMagnitude < 0.01f))
				{
					nextActionSound = now + 2.0;
					GameplayEventSfx.PlayAttached(GameplaySfxEvent.RobotVacuumAction, model, 1f, 0.65f);
				}
			}
		}
	}
}
