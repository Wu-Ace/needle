using System;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class MachineActionAudio : MonoBehaviour
	{
		private HayInventoryWorldItem machine;

		private AudioSource motor;

		private AudioClip[] armVariations;

		private int nextArmVariation;

		private double armCueStarted = double.NegativeInfinity;

		private double nextArmCue;

		private double observedArmStart = double.NaN;

		private byte observedArmPhase;

		private float armCueDuration;

		internal const float ArmCueSpacing = 1.4f;

		private double pendingPressSound = double.NaN;

		private double observedStart = double.NaN;

		public void Configure(HayInventoryWorldItem owner)
		{
			if (!(machine == owner) || !(motor != null))
			{
				machine = owner;
				motor = base.gameObject.AddComponent<AudioSource>();
				GameplaySfxPlayback.ConfigureSpatialLoopSource(motor, 1f, 16f);
				motor.clip = global::RecoveryAudio.Resolve(Resources.Load<AudioClip>("Audio/ClawMachine/Movement/ClawMovingLoop"));
				motor.pitch = ((owner.Tool == HayTool.BalePress) ? 0.7f : ((owner.Tool == HayTool.Sorter) ? 1.15f : 0.9f));
				GameplaySfxPlayback.ApplyLoopVolume(motor, 0.25f);
				if (owner.Tool == HayTool.RobotArm)
				{
					motor.loop = false;
					GameplaySfxLibrary gameplaySfxLibrary = GameplaySfxLibrary.ResolveActiveLibrary();
					armVariations = ((gameplaySfxLibrary != null) ? gameplaySfxLibrary.GetEventBank(GameplaySfxEvent.RobotArmMovement) : null);
					nextArmVariation = (int)((uint)owner.GetInstanceID() % 6u);
				}
			}
		}

		private void Update()
		{
			if (machine == null || motor == null)
			{
				return;
			}
			if (machine.Tool != HayTool.RobotArm)
			{
				GameplaySfxPlayback.ApplyLoopVolume(motor, 0.25f);
			}
			AutomationFlightState state = machine.PresentedAutomation(out var renderTime);
			bool flag = machine.IsSpawned && machine.ToolActive && machine.HasPower && state.Phase > 0 && state.Phase != 4 && renderTime < state.Started + (double)((machine.Tool == HayTool.RobotArm) ? state.Duration : 0.6f);
			if (machine.Tool == HayTool.RobotArm)
			{
				UpdateArmAudio(state, renderTime, flag);
			}
			else if (flag && !motor.isPlaying && motor.clip != null)
			{
				motor.Play();
			}
			else if (!flag && motor.isPlaying)
			{
				motor.Stop();
			}
			HayTool tool = machine.Tool;
			if (tool == HayTool.Splitter || tool == HayTool.Sorter)
			{
				GameplayEventSfx.SetWorldLoop(GameplaySfxEvent.ConveyorAmbience, base.transform, machine.ToolActive && machine.HasPower, 0.22f);
			}
			if (state.Started != observedStart)
			{
				bool num = !double.IsNaN(observedStart) && renderTime - state.Started < 1.0;
				observedStart = state.Started;
				if (num && machine.Tool == HayTool.BalePress)
				{
					pendingPressSound = state.Started + (double)(Mathf.Max(0.02f, state.Duration) * 0.5f);
				}
			}
			if (!double.IsNaN(pendingPressSound) && renderTime >= pendingPressSound)
			{
				pendingPressSound = double.NaN;
				if (machine.ToolActive && machine.HasPower)
				{
					GameplayEventSfx.PlayWorld(GameplaySfxEvent.HayPresserSteamHiss, base.transform.position, 1f, 0.9f);
				}
			}
		}

		internal static bool IsArmCueWindow(AutomationFlightState state, double now)
		{
			byte phase = state.Phase;
			if ((phase != 1 && phase != 2 && phase != 3) || state.Duration <= 0f)
			{
				return false;
			}
			double num = now - state.Started;
			double num2 = Math.Min(0.1, (double)state.Duration * 0.15);
			if (num < num2 || num > num2 + 0.2 || num >= (double)state.Duration)
			{
				return false;
			}
			float progress = AutomationMotion.Progress(state, now);
			float progress2 = AutomationMotion.Progress(state, now - 0.03);
			return (AutomationMotion.ArmPosition(state, progress) - AutomationMotion.ArmPosition(state, progress2)).sqrMagnitude > 4E-06f;
		}

		private void UpdateArmAudio(AutomationFlightState state, double now, bool moving)
		{
			bool flag = observedArmStart == state.Started && observedArmPhase == state.Phase;
			if (moving && !flag && IsArmCueWindow(state, now))
			{
				observedArmStart = state.Started;
				observedArmPhase = state.Phase;
				if (now >= nextArmCue && !motor.isPlaying && motor.clip != null)
				{
					if (armVariations != null && armVariations.Length != 0)
					{
						AudioClip audioClip = armVariations[nextArmVariation++ % armVariations.Length];
						if (audioClip != null)
						{
							motor.clip = global::RecoveryAudio.Resolve(audioClip);
						}
						nextArmVariation %= armVariations.Length;
					}
					armCueStarted = now;
					armCueDuration = motor.clip.length / Mathf.Max(0.01f, Mathf.Abs(motor.pitch));
					nextArmCue = now + (double)Mathf.Max(1.4f, armCueDuration);
					motor.volume = 0f;
					motor.Play();
				}
			}
			float num = (float)(now - armCueStarted);
			if ((machine != null && (!machine.IsSpawned || !machine.ToolActive || !machine.HasPower)) || num < 0f || num >= armCueDuration)
			{
				if (motor.isPlaying)
				{
					motor.Stop();
				}
				motor.volume = 0f;
			}
			else
			{
				GameplaySfxPlayback.ApplyLoopVolume(motor, 0.6f * Mathf.Min(Mathf.Clamp01(num / 0.04f), Mathf.Clamp01((armCueDuration - num) / 0.12f)));
			}
		}

		private void OnDisable()
		{
			pendingPressSound = double.NaN;
			armCueStarted = double.NegativeInfinity;
			if (motor != null)
			{
				motor.Stop();
			}
			if (machine != null)
			{
				HayTool tool = machine.Tool;
				if (tool == HayTool.Splitter || tool == HayTool.Sorter)
				{
					GameplayEventSfx.SetWorldLoop(GameplaySfxEvent.ConveyorAmbience, base.transform, playing: false, 0f);
				}
			}
		}
	}
}
