using System;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class ClutcherPresentation : MonoBehaviour
	{
		private HayInventoryWorldItem machine;

		private Transform grip;

		private Transform piston;

		private Transform[] jaws;

		private GameObject cargo;

		private AudioSource motor;

		public void Configure(HayInventoryWorldItem owner)
		{
			machine = owner;
			grip = base.transform.Find("Grip");
			piston = base.transform.Find("Piston");
			if (grip == null || piston == null)
			{
				base.enabled = false;
				return;
			}
			jaws = new Transform[3];
			for (int i = 0; i < jaws.Length; i++)
			{
				jaws[i] = grip.Find("Jaw" + i);
			}
			bool flag = HaystackDirector.CarriesHandfuls(HayTool.Clutcher);
			cargo = (flag ? HayPiecePickup.CreateHandfulVisual(grip) : HayPiecePickup.CreateChunkVisual(grip));
			cargo.transform.localPosition = Vector3.forward * 0.22f;
			cargo.transform.localScale = Vector3.one * (flag ? 0.85f : 0.42f);
			cargo.SetActive(value: false);
			motor = base.gameObject.AddComponent<AudioSource>();
			GameplaySfxPlayback.ConfigureSpatialLoopSource(motor, 1f, 16f);
			motor.clip = global::RecoveryAudio.Resolve(Resources.Load<AudioClip>("Audio/ClawMachine/Movement/ClawMovingLoop"));
			motor.pitch = 0.75f;
		}

		private void LateUpdate()
		{
			if (machine == null || !machine.IsSpawned)
			{
				return;
			}
			AutomationFlightState state = machine.PresentedAutomation(out var renderTime);
			int num;
			if (machine.HasPower)
			{
				byte phase = state.Phase;
				if (phase == 1 || phase == 2)
				{
					num = ((renderTime < state.Started + (double)state.Duration) ? 1 : 0);
					goto IL_005d;
				}
			}
			num = 0;
			goto IL_005d;
			IL_005d:
			bool flag = (byte)num != 0;
			GameplaySfxPlayback.ApplyLoopVolume(motor, flag ? 0.3f : 0f);
			if (flag && !motor.isPlaying && motor.clip != null)
			{
				motor.Play();
			}
			else if (!flag && motor.isPlaying)
			{
				motor.Stop();
			}
			Vector3 vector = ClutcherPolicy.Mount(machine.transform);
			Vector3 vector2 = ClutcherPolicy.Grip(state, renderTime, vector);
			grip.position = vector2;
			Vector3 vector3 = vector2 - vector;
			if (vector3.sqrMagnitude < 0.001f)
			{
				vector3 = machine.transform.forward * 0.06f;
			}
			grip.rotation = Quaternion.LookRotation(vector3, machine.transform.up);
			piston.position = vector + vector3 * 0.5f;
			piston.rotation = Quaternion.LookRotation(vector3, machine.transform.up);
			piston.localScale = new Vector3(0.15f, 0.15f, Mathf.Max(0.06f, vector3.magnitude));
			bool flag2 = state.Phase == 2 && machine.StoredHay > 0;
			cargo.SetActive(flag2);
			for (int i = 0; i < jaws.Length; i++)
			{
				if (!(jaws[i] == null))
				{
					float f = (float)(i * 120) * (MathF.PI / 180f);
					float num2 = (flag2 ? 0.23f : 0.42f);
					jaws[i].localPosition = new Vector3(Mathf.Cos(f) * num2, Mathf.Sin(f) * num2, 0.2f);
				}
			}
		}

		private void OnDisable()
		{
			if (motor != null)
			{
				motor.Stop();
			}
		}
	}
}
