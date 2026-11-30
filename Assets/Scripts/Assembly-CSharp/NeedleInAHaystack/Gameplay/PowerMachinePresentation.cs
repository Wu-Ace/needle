using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class PowerMachinePresentation : MonoBehaviour
	{
		private HayInventoryWorldItem machine;

		private SpriteRenderer warning;

		private Sprite powerWarningSprite;

		private Sprite idleWarningSprite;

		private float idleSince = -1f;

		private bool confirmedNoHay;

		private float nextLookup;

		private Material wireMaterial;

		private bool generatorAudioObserved;

		private bool generatorAudioRunning;

		private readonly List<HayInventoryWorldItem> linked = new List<HayInventoryWorldItem>();

		private readonly List<LineRenderer> cables = new List<LineRenderer>();

		private readonly List<(Vector3 from, Vector3 to)> drawn = new List<(Vector3, Vector3)>();

		private int lastLinkCount = -1;

		internal const int CablePoints = 25;

		internal const float CableWidth = 0.045f;

		private static readonly Vector3[] cablePoints = new Vector3[25];

		public void Configure(HayInventoryWorldItem item)
		{
			machine = item;
			generatorAudioObserved = true;
			generatorAudioRunning = item.Tool == HayTool.Generator && item.PowerNodeActive && !item.GeneratorBroken;
		}

		private void LateUpdate()
		{
			UpdateGeneratorAudio();
			if (machine == null || !machine.IsSpawned || !machine.ToolActive || machine.IsHeld)
			{
				idleSince = -1f;
				confirmedNoHay = false;
				if (warning != null)
				{
					warning.enabled = false;
				}
				{
					foreach (LineRenderer cable in cables)
					{
						if (cable != null)
						{
							cable.enabled = false;
						}
					}
					return;
				}
			}
			if (FactoryPowerPolicy.RequiresPower(machine.Tool) || machine.Tool == HayTool.Generator)
			{
				if (warning == null)
				{
					GameObject gameObject = new GameObject("No power warning");
					gameObject.transform.SetParent(base.transform, worldPositionStays: false);
					warning = gameObject.AddComponent<SpriteRenderer>();
					powerWarningSprite = global::RecoveryArt.LoadSprite("UI/MinimalIcons/PowerWarning");
					idleWarningSprite = global::RecoveryArt.LoadSprite("UI/MinimalIcons/IdleWarning");
					warning.sprite = powerWarningSprite;
					if (warning.sprite != null)
					{
						gameObject.transform.localScale = Vector3.one * (0.65f / warning.sprite.bounds.size.y);
					}
					float num = AutomationBalance.PlacementSize(machine.Tool).y + 0.65f + ((machine.Tool == HayTool.BeltLift) ? (machine.BeltLiftRise - 2f) : 0f);
					gameObject.transform.localPosition = Vector3.up * num;
					if (machine.Tool == HayTool.Shredder)
					{
						float num2 = machine.transform.position.y;
						Renderer[] componentsInChildren = GetComponentsInChildren<Renderer>(includeInactive: true);
						foreach (Renderer renderer in componentsInChildren)
						{
							if (renderer != warning && renderer.enabled)
							{
								num2 = Mathf.Max(num2, renderer.bounds.max.y);
							}
						}
						gameObject.transform.position = new Vector3(machine.transform.position.x, num2 + 0.65f, machine.transform.position.z);
					}
				}
				bool flag = ((machine.Tool != HayTool.Generator) ? (!machine.HasPower) : (machine.GeneratorBroken || !machine.PowerNodeActive));
				double now = ((machine.NetworkManager != null) ? machine.NetworkManager.ServerTime.Time : 0.0);
				confirmedNoHay = !flag && KeepConfirmedNoHay(confirmedNoHay, machine.StoredHay, machine.Automation);
				bool flag2 = !flag && IsEmptyHarvesterIdle(machine.Tool, machine.StoredHay, machine.Automation, now);
				if (!flag2)
				{
					idleSince = -1f;
				}
				else if (idleSince < 0f)
				{
					idleSince = Time.unscaledTime;
				}
				bool flag3 = confirmedNoHay || (flag2 && Time.unscaledTime - idleSince >= 2f);
				Sprite sprite = (flag ? powerWarningSprite : idleWarningSprite);
				if (warning.sprite != sprite)
				{
					warning.sprite = sprite;
					if (sprite != null)
					{
						warning.transform.localScale = Vector3.one * (0.65f / sprite.bounds.size.y);
					}
				}
				warning.enabled = flag | flag3;
				Camera main = Camera.main;
				if (warning.enabled && main != null)
				{
					warning.transform.rotation = main.transform.rotation;
				}
			}
			if (machine.Tool == HayTool.PowerPole)
			{
				UpdatePoleCables();
			}
		}

		private void UpdatePoleCables()
		{
			if (Time.unscaledTime >= nextLookup)
			{
				nextLookup = Time.unscaledTime + 0.5f;
				linked.Clear();
				FactoryPowerPolicy.Layout current = PowerCableLayout.Current;
				int num = PowerCableLayout.IndexOf(machine);
				if (num < 0)
				{
					PowerCableLayout.Invalidate();
					current = PowerCableLayout.Current;
					num = PowerCableLayout.IndexOf(machine);
				}
				if (num >= 0)
				{
					IReadOnlyList<int> readOnlyList = current.Links(num);
					for (int i = 0; i < readOnlyList.Count; i++)
					{
						HayInventoryWorldItem hayInventoryWorldItem = PowerCableLayout.Item(readOnlyList[i]);
						if (!(hayInventoryWorldItem == null) && (hayInventoryWorldItem.Tool != HayTool.PowerPole || hayInventoryWorldItem.DropId <= machine.DropId))
						{
							linked.Add(hayInventoryWorldItem);
						}
					}
				}
				if (lastLinkCount >= 0 && linked.Count > lastLinkCount)
				{
					GameplayEventSfx.PlayWorld(GameplaySfxEvent.PowerLineConnected, machine.transform.position, 1f, 0.7f);
				}
				lastLinkCount = linked.Count;
			}
			Vector3 vector = PoleTerminal(machine.transform);
			int num2 = 0;
			foreach (HayInventoryWorldItem item in linked)
			{
				if (!(item == null) && item.ToolActive)
				{
					Vector3 to = ((item.Tool == HayTool.Generator) ? GeneratorTerminal(item.transform, (machine.DropId & 1) == 0) : PoleTerminal(item.transform));
					DrawCable(num2++, vector, to);
				}
			}
			for (int j = num2; j < cables.Count; j++)
			{
				if (cables[j] != null)
				{
					cables[j].enabled = false;
				}
			}
		}

		internal static Vector3 PoleTerminal(Transform pole)
		{
			if (!MachineRemakes.TryGetTerminal(pole, "WireTerminal", out var point))
			{
				return pole.TransformPoint(0f, 3.85f, 0f);
			}
			return point;
		}

		internal static Vector3 GeneratorTerminal(Transform generator, bool terminalA)
		{
			if (!MachineRemakes.TryGetTerminal(generator, terminalA ? "WireTerminalA" : "WireTerminalB", out var point))
			{
				return generator.TransformPoint(terminalA ? new Vector3(-0.45f, 1.89f, 0.5f) : new Vector3(0.55f, 1.97f, 0.6f));
			}
			return point;
		}

		internal static void SagCable(Vector3 from, Vector3 to, Vector3[] points)
		{
			float num = Mathf.Min(1.3f, Vector3.Distance(from, to) * 0.08f);
			int num2 = points.Length - 1;
			for (int i = 0; i <= num2; i++)
			{
				float num3 = (float)i / (float)num2;
				points[i] = Vector3.Lerp(from, to, num3) - Vector3.up * (4f * num3 * (1f - num3) * num);
			}
		}

		private void DrawCable(int index, Vector3 from, Vector3 to)
		{
			while (cables.Count <= index)
			{
				GameObject obj = new GameObject("Power cable");
				obj.transform.SetParent(base.transform, worldPositionStays: false);
				LineRenderer lineRenderer = obj.AddComponent<LineRenderer>();
				lineRenderer.useWorldSpace = true;
				lineRenderer.positionCount = 25;
				float startWidth = (lineRenderer.endWidth = 0.045f);
				lineRenderer.startWidth = startWidth;
				if (wireMaterial == null)
				{
					wireMaterial = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
					wireMaterial.color = new Color(0.035f, 0.035f, 0.03f);
				}
				lineRenderer.sharedMaterial = wireMaterial;
				cables.Add(lineRenderer);
				drawn.Add((Vector3.zero, Vector3.zero));
			}
			LineRenderer lineRenderer2 = cables[index];
			lineRenderer2.enabled = true;
			if (!(drawn[index].from == from) || !(drawn[index].to == to))
			{
				drawn[index] = (from, to);
				SagCable(from, to, cablePoints);
				lineRenderer2.SetPositions(cablePoints);
			}
		}

		internal static bool KeepConfirmedNoHay(bool previous, int storedHay, AutomationFlightState state)
		{
			if (storedHay == 0)
			{
				if (state.Phase != 7)
				{
					if (previous)
					{
						return state.Phase == 8;
					}
					return false;
				}
				return true;
			}
			return false;
		}

		internal static bool IsEmptyHarvesterIdle(HayTool tool, int storedHay, AutomationFlightState state, double now)
		{
			if (!AutomationBalance.IsHarvester(tool) || storedHay > 0)
			{
				return false;
			}
			if (state.Phase == 0)
			{
				return true;
			}
			if (state.Phase == 7 && (state.From - state.To).sqrMagnitude < 0.0001f)
			{
				return true;
			}
			if (state.Phase == 3)
			{
				if (!(now >= state.Started + (double)state.Duration))
				{
					return (state.From - state.To).sqrMagnitude < 0.0001f;
				}
				return true;
			}
			return false;
		}

		private void OnDisable()
		{
			if (generatorAudioRunning)
			{
				GameplayEventSfx.SetWorldLoop(GameplaySfxEvent.GeneratorRunning, base.transform, playing: false, 0f);
			}
			generatorAudioObserved = (generatorAudioRunning = false);
			idleSince = -1f;
			confirmedNoHay = false;
			if (warning != null)
			{
				warning.enabled = false;
			}
			foreach (LineRenderer cable in cables)
			{
				if (cable != null)
				{
					cable.enabled = false;
				}
			}
		}

		private void OnDestroy()
		{
			if (wireMaterial != null)
			{
				Object.Destroy(wireMaterial);
			}
		}

		private void UpdateGeneratorAudio()
		{
			if (!(machine == null) && machine.Tool == HayTool.Generator)
			{
				bool flag = machine.IsSpawned && machine.ToolActive && !machine.IsHeld && !machine.GeneratorBroken && machine.PowerNodeActive;
				if (flag && generatorAudioObserved && !generatorAudioRunning)
				{
					GameplayEventSfx.PlayWorld(GameplaySfxEvent.GeneratorStartup, base.transform.position, 1f, 0.8f);
				}
				if (flag || generatorAudioRunning)
				{
					GameplayEventSfx.SetWorldLoop(GameplaySfxEvent.GeneratorRunning, base.transform, flag, 0.65f);
				}
				generatorAudioObserved = true;
				generatorAudioRunning = flag;
			}
		}
	}
}
