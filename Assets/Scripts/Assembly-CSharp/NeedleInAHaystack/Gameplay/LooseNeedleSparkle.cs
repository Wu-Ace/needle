using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack.Gameplay
{
	internal sealed class LooseNeedleSparkle : MonoBehaviour
	{
		private const float SightCheckSeconds = 0.2f;

		private float nextSightCheck;

		private bool inHay;

		private AudioSource angel;

		private HayPiecePickup pickup;

		private HayInventoryWorldItem item;

		private MeshRenderer glint;

		private Mesh mesh;

		private Material material;

		private float previousReveal;

		private bool cuePlayed;

		internal static void Ensure(GameObject target)
		{
			if (Application.isPlaying && !target.TryGetComponent<LooseNeedleSparkle>(out var _))
			{
				target.AddComponent<LooseNeedleSparkle>();
			}
		}

		private void Awake()
		{
			pickup = GetComponent<HayPiecePickup>();
			item = GetComponent<HayInventoryWorldItem>();
			Shader shader = Resources.Load<Shader>("NeedleGlint") ?? Shader.Find("NeedleInAHaystack/Needle Glint");
			if (shader == null)
			{
				base.enabled = false;
				return;
			}
			material = new Material(shader)
			{
				hideFlags = HideFlags.HideAndDontSave
			};
			material.SetColor("_BaseColor", new Color(2f, 1.95f, 1.75f));
			GameObject gameObject = new GameObject("Needle metallic sparkle")
			{
				layer = base.gameObject.layer
			};
			gameObject.transform.SetParent(base.transform, worldPositionStays: false);
			mesh = new Mesh
			{
				name = "Needle sparkle",
				hideFlags = HideFlags.HideAndDontSave
			};
			mesh.vertices = new Vector3[9]
			{
				Vector3.zero,
				Vector3.up,
				new Vector3(0.14f, 0.14f, 0f),
				Vector3.right,
				new Vector3(0.14f, -0.14f, 0f),
				Vector3.down,
				new Vector3(-0.14f, -0.14f, 0f),
				Vector3.left,
				new Vector3(-0.14f, 0.14f, 0f)
			};
			mesh.triangles = new int[24]
			{
				0, 1, 2, 0, 2, 3, 0, 3, 4, 0,
				4, 5, 0, 5, 6, 0, 6, 7, 0, 7,
				8, 0, 8, 1
			};
			mesh.RecalculateBounds();
			gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
			gameObject.AddComponent<OutlineExcluded>();
			glint = gameObject.AddComponent<MeshRenderer>();
			glint.sharedMaterial = material;
			glint.shadowCastingMode = ShadowCastingMode.Off;
			glint.receiveShadows = false;
			glint.enabled = false;
		}

		internal static float GlintRadius(float distance)
		{
			return Mathf.Clamp(distance * 0.01f, 0.12f, 2.5f);
		}

		private void LateUpdate()
		{
			int num;
			if (!(pickup != null))
			{
				num = ((item != null && item.IsSpawned && item.Tool == HayTool.Needle && !item.IsHeld) ? 1 : 0);
			}
			else if (pickup.IsSpawned && pickup.IsNeedle && !pickup.IsHeld)
			{
				HaystackDirector sourceDirector = pickup.SourceDirector;
				num = (((object)sourceDirector == null || !sourceDirector.IsImpossible) ? 1 : 0);
			}
			else
			{
				num = 0;
			}
			bool flag = (byte)num != 0;
			if (pickup != null && pickup.IsSpawned && pickup.IsNeedle && pickup.IsHeld && pickup.NetworkManager != null)
			{
				ulong localClientId = pickup.NetworkManager.LocalClientId;
				if (pickup.IsHeldBy(localClientId, HandSide.Left) || pickup.IsHeldBy(localClientId, HandSide.Right))
				{
					FirstNeedleAudio.NoteEquipped();
				}
			}
			Camera main = Camera.main;
			if (flag && main != null && Time.unscaledTime >= nextSightCheck)
			{
				nextSightCheck = Time.unscaledTime + 0.2f;
				HaystackDirector haystackDirector = ((pickup != null && pickup.SourceDirector != null) ? pickup.SourceDirector : HaystackDirector.ActiveLocalDirector);
				inHay = haystackDirector != null && haystackDirector.IsHayBetween(main.transform.position, base.transform.position + Vector3.up * 0.05f);
			}
			if (!flag)
			{
				inHay = false;
			}
			UpdateAngelLoop(flag && !inHay && !FirstNeedleAudio.HasPickedUpNeedle);
			if (glint == null)
			{
				return;
			}
			bool flag2 = flag && main != null && !inHay;
			glint.enabled = flag2;
			if (!flag2)
			{
				previousReveal = 0f;
				cuePlayed = false;
				return;
			}
			Vector3 vector = base.transform.position + Vector3.up * 0.08f;
			float num2 = RareHayRevealFeedbackPolicy.Reveal01(Vector3.Distance(main.transform.position, vector));
			if (!cuePlayed && previousReveal < 0.52f && num2 >= 0.52f)
			{
				cuePlayed = true;
				GameplayEventSfx.PlayAttached(GameplaySfxEvent.RareReveal, base.transform, 1.26f, 0.62f);
			}
			previousReveal = num2;
			float num3 = GlintRadius(Vector3.Distance(main.transform.position, vector));
			float num4 = (GameplayPresentationSettings.ReducedMotion ? 0.75f : (0.65f + 0.35f * Mathf.Pow(0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 3.5f), 4f)));
			num3 *= num4;
			glint.transform.SetPositionAndRotation(vector, main.transform.rotation);
			Vector3 lossyScale = base.transform.lossyScale;
			glint.transform.localScale = new Vector3(num3 / Mathf.Max(0.0001f, Mathf.Abs(lossyScale.x)), num3 / Mathf.Max(0.0001f, Mathf.Abs(lossyScale.y)), num3 / Mathf.Max(0.0001f, Mathf.Abs(lossyScale.z)));
		}

		private void UpdateAngelLoop(bool play)
		{
			if (!play)
			{
				if (angel != null && angel.isPlaying)
				{
					angel.Stop();
				}
				return;
			}
			if (angel == null)
			{
				AudioClip angelLoop = FirstNeedleAudio.AngelLoop;
				if (angelLoop == null)
				{
					return;
				}
				GameObject gameObject = new GameObject("First needle angel loop");
				gameObject.transform.SetParent(base.transform, worldPositionStays: false);
				angel = gameObject.AddComponent<AudioSource>();
				GameplaySfxPlayback.ConfigureSpatialLoopSource(angel, 2f, 45f);
				GameplaySfxLibrary gameplaySfxLibrary = GameplaySfxLibrary.ResolveActiveLibrary();
				angel.outputAudioMixerGroup = ((gameplaySfxLibrary != null) ? gameplaySfxLibrary.WorldOutput : null);
				angel.clip = global::RecoveryAudio.Resolve(angelLoop);
				angel.volume = 0.85f;
			}
			if (!angel.isPlaying)
			{
				angel.Play();
			}
		}

		private void OnDisable()
		{
			if (glint != null)
			{
				glint.enabled = false;
			}
			if (angel != null)
			{
				angel.Stop();
			}
		}

		private void OnDestroy()
		{
			if (mesh != null)
			{
				if (Application.isPlaying)
				{
					Object.Destroy(mesh);
				}
				else
				{
					Object.DestroyImmediate(mesh);
				}
			}
			if (material != null)
			{
				if (Application.isPlaying)
				{
					Object.Destroy(material);
				}
				else
				{
					Object.DestroyImmediate(material);
				}
			}
		}
	}
}
