using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class GnomeTributeStatue : MonoBehaviour
	{
		private sealed class WarningVisual
		{
			public MeshRenderer Source;

			public MeshRenderer Display;

			public bool WasForcedOff;
		}

		internal const float EyeLaserElevationDegrees = 45f;

		internal const float EyeLaserRange = 150f;

		internal const float EyeLaserMinimumDiameter = 0.3f;

		internal const float EyeLaserDiameterPerHeight = 0.035f;

		private readonly List<Vector3> eyeLaserOrigins = new List<Vector3>();

		private LineRenderer[] eyeLaserLines;

		private Material[] eyeLaserMaterials;

		private readonly RaycastHit[] eyeLaserHits = new RaycastHit[16];

		internal const float EyeLaserSoundMinimumDistance = 12f;

		internal const float EyeLaserSoundMaximumDistance = 180f;

		internal const float EyeLaserSoundVolume = 0.8f;

		private AudioSource eyeLaserSound;

		private GameObject eyeRoot;

		private Material eyeMaterial;

		private Material eyeSideMaterial;

		private Mesh eyeMesh;

		private float eyeGlow;

		private static readonly int GlowId = Shader.PropertyToID("_Glow");

		internal const float DisappearSeconds = 0.75f;

		internal const float RelocationSeconds = 1.6f;

		internal const float MinimumHaystackClearance = 25f;

		internal const float MinimumFenceClearance = 3f;

		internal const float MaximumFenceClearance = 15f;

		private readonly Collider[] placementHits = new Collider[128];

		private Collider[] relocationColliders;

		private Renderer[] relocationRenderers;

		private bool[] rendererForcedOff;

		internal const float SmokeHideAt = 0.18f;

		internal const float SmokeRevealAt = 1.12f;

		private bool[] colliderEnabled;

		private Vector3 authoredScale;

		private Vector3 departurePosition;

		private Quaternion departureRotation;

		private int shownDay;

		private double shownChangedAt = double.NaN;

		private bool appearanceBurstPlayed;

		private bool awaitingCollisionClear;

		private readonly List<PhysicsPlayerController> nearbyPlayers = new List<PhysicsPlayerController>(8);

		private Terrain[] relocationTerrains;

		private Bounds[] placementStaticBounds;

		private BirdFlightSpace placementVegetation;

		private WildlifePlayArea relocationArea;

		private float footprintRadius = 4.5f;

		private float statueHeight = 9f;

		private int relocationSearchDay = -1;

		private int relocationSearchAttempt;

		private FinalTornadoNature edgeClearing;

		internal const float LeaveAfterOfferingSeconds = 1.3f;

		private bool goneShown;

		private int[] relocationOrder = Array.Empty<int>();

		private float[] relocationDistance = Array.Empty<float>();

		internal const float PaymentWarningSeconds = 25f;

		private readonly List<WarningVisual> warningVisuals = new List<WarningVisual>();

		private AudioSource warningRumble;

		private bool warningVisible;

		private static readonly RaycastHit[] Hits = new RaycastHit[128];

		private const float ApproachSoundRadius = 12f;

		private bool playedApproachSound;

		private float nextApproachCheck;

		internal const float CarriedOfferingReach = 3.5f;

		internal const float GroundOfferingReach = 6f;

		internal const float ThrownOfferingSeconds = 30f;

		private void UpdateEyeLaserSound(float glow)
		{
			if (glow <= 0f)
			{
				if (eyeLaserSound != null && eyeLaserSound.isPlaying)
				{
					eyeLaserSound.volume = Mathf.MoveTowards(eyeLaserSound.volume, 0f, Time.deltaTime * 2f);
					if (eyeLaserSound.volume <= 0.001f)
					{
						eyeLaserSound.Stop();
					}
				}
				return;
			}
			if (eyeLaserSound == null)
			{
				AudioClip audioClip = Resources.Load<AudioClip>("Audio/September2026/GnomeLaserEyesLoop");
				if (audioClip == null)
				{
					return;
				}
				eyeLaserSound = base.gameObject.AddComponent<AudioSource>();
				GameplaySfxPlayback.ConfigureSpatialLoopSource(eyeLaserSound, 12f, 180f);
				eyeLaserSound.clip = global::RecoveryAudio.Resolve(audioClip);
				eyeLaserSound.loop = true;
				eyeLaserSound.volume = 0f;
			}
			eyeLaserSound.volume = GameplaySfxPlayback.ResolveSfxVolume(0.8f) * Mathf.Clamp01(glow);
			if (!eyeLaserSound.isPlaying)
			{
				eyeLaserSound.Play();
			}
		}

		private void UpdateEyeLasers(float glow, float clock)
		{
			UpdateEyeLaserSound((FullGameFeatures.Enabled && eyeLaserOrigins.Count > 0) ? glow : 0f);
			if (!FullGameFeatures.Enabled || glow <= 0f || eyeLaserOrigins.Count == 0)
			{
				SetEyeLasersVisible(visible: false);
			}
			else
			{
				if (eyeLaserLines == null && !BuildEyeLasers())
				{
					return;
				}
				Vector3 vector = Quaternion.AngleAxis(-45f, base.transform.right) * base.transform.forward;
				float num = Mathf.Max(0.3f, statueHeight * 0.035f) * glow * (1f + 0.06f * (Mathf.PerlinNoise(clock * 20f, 0f) - 0.5f));
				for (int i = 0; i < eyeLaserOrigins.Count && i * 3 + 2 < eyeLaserLines.Length; i++)
				{
					Vector3 vector2 = base.transform.TransformPoint(eyeLaserOrigins[i]);
					Vector3 position = vector2 + vector * EyeLaserDistance(vector2, vector);
					float[] array = new float[3] { 1.15f, 1f, 0.4f };
					for (int j = 0; j < 3; j++)
					{
						LineRenderer obj = eyeLaserLines[i * 3 + j];
						obj.enabled = true;
						obj.SetPosition(0, vector2);
						obj.SetPosition(1, position);
						obj.widthMultiplier = num * array[j];
					}
				}
			}
		}

		private float EyeLaserDistance(Vector3 start, Vector3 direction)
		{
			int num = Physics.RaycastNonAlloc(start, direction, eyeLaserHits, 150f, -1, QueryTriggerInteraction.Ignore);
			float num2 = 150f;
			for (int i = 0; i < num; i++)
			{
				Collider collider = eyeLaserHits[i].collider;
				if (!(collider == null) && !collider.transform.IsChildOf(base.transform) && !(collider.attachedRigidbody != null) && eyeLaserHits[i].distance < num2)
				{
					num2 = eyeLaserHits[i].distance;
				}
			}
			return num2;
		}

		private bool BuildEyeLasers()
		{
			Material material = global::RecoveryArt.LoadMaterial("FullGameTools/Laser Beam");
			if (material == null)
			{
				return false;
			}
			eyeLaserMaterials = new Material[3]
			{
				CreateEyeLaserGlow(material, new Color(2.2f, 0.05f, 0.03f, 0.45f)),
				CreateEyeLaserGlow(material, new Color(9f, 0.25f, 0.12f, 1f)),
				CreateEyeLaserGlow(material, new Color(12f, 6f, 4.5f, 1f))
			};
			string[] array = new string[3] { "halo", "beam", "core" };
			eyeLaserLines = new LineRenderer[eyeLaserOrigins.Count * 3];
			for (int i = 0; i < eyeLaserOrigins.Count; i++)
			{
				for (int j = 0; j < 3; j++)
				{
					GameObject obj = new GameObject($"Tribute eye laser {i} {array[j]}");
					obj.transform.SetParent(base.transform, worldPositionStays: false);
					LineRenderer lineRenderer = obj.AddComponent<LineRenderer>();
					lineRenderer.sharedMaterial = eyeLaserMaterials[j];
					lineRenderer.useWorldSpace = true;
					lineRenderer.positionCount = 2;
					lineRenderer.numCapVertices = 0;
					Color startColor = (lineRenderer.endColor = Color.white);
					lineRenderer.startColor = startColor;
					lineRenderer.shadowCastingMode = ShadowCastingMode.Off;
					lineRenderer.receiveShadows = false;
					lineRenderer.enabled = false;
					eyeLaserLines[i * 3 + j] = lineRenderer;
				}
			}
			return true;
		}

		private static Material CreateEyeLaserGlow(Material authored, Color hdr)
		{
			Material material = new Material(authored);
			material.name = "Tribute eye laser";
			material.hideFlags = HideFlags.DontSave;
			material.SetColor("_BaseColor", hdr);
			material.SetFloat("_Surface", 1f);
			material.SetInt("_SrcBlend", 5);
			material.SetInt("_DstBlend", 1);
			material.SetInt("_ZWrite", 0);
			material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
			material.renderQueue = 3005;
			return material;
		}

		private void SetEyeLasersVisible(bool visible)
		{
			if (eyeLaserLines == null)
			{
				return;
			}
			LineRenderer[] array = eyeLaserLines;
			foreach (LineRenderer lineRenderer in array)
			{
				if (lineRenderer != null && lineRenderer.enabled != visible)
				{
					lineRenderer.enabled = visible;
				}
			}
		}

		private void DestroyEyeLasers()
		{
			if (eyeLaserMaterials == null)
			{
				return;
			}
			Material[] array = eyeLaserMaterials;
			foreach (Material material in array)
			{
				if (material != null)
				{
					if (Application.isPlaying)
					{
						UnityEngine.Object.Destroy(material);
					}
					else
					{
						UnityEngine.Object.DestroyImmediate(material);
					}
				}
			}
			eyeLaserMaterials = null;
		}

		internal void UpdateEyePresentation(bool waiting, float deltaTime, float clock)
		{
			eyeGlow = Mathf.MoveTowards(eyeGlow, waiting ? 1f : 0f, Mathf.Max(0f, deltaTime) * 2.5f);
			if (eyeGlow <= 0f)
			{
				if (eyeRoot != null)
				{
					eyeRoot.SetActive(value: false);
				}
				SetEyeLasersVisible(visible: false);
			}
			else if (!(eyeRoot == null) || BuildEyes())
			{
				if (!eyeRoot.activeSelf)
				{
					eyeRoot.SetActive(value: true);
				}
				float num = 1f + Mathf.Sin(clock * 2.1f) * 0.07f;
				eyeMaterial.SetFloat(GlowId, eyeGlow * num);
				eyeSideMaterial.SetColor("_EmissionColor", new Color(0.65f, 0.006f, 0.008f) * eyeGlow * num);
				UpdateEyeLasers(eyeGlow, clock);
			}
		}

		private bool BuildEyes()
		{
			Transform transform = base.transform.Find("Gnome statue visual");
			if (transform == null)
			{
				return false;
			}
			MeshCollider[] componentsInChildren = transform.GetComponentsInChildren<MeshCollider>(includeInactive: true);
			Renderer[] componentsInChildren2 = transform.GetComponentsInChildren<Renderer>(includeInactive: true);
			if (componentsInChildren.Length == 0 || componentsInChildren2.Length == 0)
			{
				return false;
			}
			Shader shader = Resources.Load<Shader>("NeedleInAHaystack/Shaders/GnomeTributeEyes");
			if (shader == null)
			{
				return false;
			}
			Bounds bounds = default;
			bool flag = true;
			Renderer[] array = componentsInChildren2;
			foreach (Renderer renderer in array)
			{
				Bounds localBounds = renderer.localBounds;
				for (int j = 0; j < 8; j++)
				{
					Vector3 position = localBounds.center + Vector3.Scale(localBounds.extents, new Vector3(((j & 1) != 0) ? 1 : (-1), ((j & 2) != 0) ? 1 : (-1), ((j & 4) != 0) ? 1 : (-1)));
					position = base.transform.InverseTransformPoint(renderer.transform.TransformPoint(position));
					if (flag)
					{
						bounds = new Bounds(position, Vector3.zero);
						flag = false;
					}
					else
					{
						bounds.Encapsulate(position);
					}
				}
			}
			List<Vector3> vertices = new List<Vector3>();
			List<Vector2> uv = new List<Vector2>();
			List<int> list = new List<int>();
			eyeLaserOrigins.Clear();
			List<int> sides = new List<int>();
			float height = bounds.size.y;
			float num = bounds.min.y + height * 0.535f;
			for (int k = -1; k <= 1; k += 2)
			{
				int count = vertices.Count;
				for (int l = 0; l <= 8; l++)
				{
					for (int m = 0; m <= 16; m++)
					{
						float num2 = (float)m / 16f;
						float num3 = (float)l / 8f;
						float x = bounds.center.x + (float)k * height * 0.14f + (num2 - 0.5f) * height * 0.075f;
						float y = num + (num3 - 0.5f) * height * 0.038f;
						Vector3 origin = base.transform.TransformPoint(new Vector3(x, y, bounds.max.z + height * 0.1f));
						Ray ray = new Ray(origin, -base.transform.forward);
						float num4 = float.PositiveInfinity;
						Vector3 item = default;
						MeshCollider[] array2 = componentsInChildren;
						for (int i = 0; i < array2.Length; i++)
						{
							if (array2[i].Raycast(ray, out var hitInfo, height * 2f) && !(hitInfo.distance >= num4))
							{
								num4 = hitInfo.distance;
								item = base.transform.InverseTransformPoint(hitInfo.point);
							}
						}
						if (!float.IsFinite(num4))
						{
							return false;
						}
						vertices.Add(item);
						uv.Add(new Vector2(num2, num3));
					}
				}
				float z = vertices[count + 68].z;
				float z2 = vertices[count + 68 + 16].z;
				float num5 = 0f;
				for (int n = 0; n <= 8; n++)
				{
					for (int num6 = 0; num6 <= 16; num6++)
					{
						num5 = Mathf.Max(num5, vertices[count + n * 17 + num6].z - Mathf.Lerp(z, z2, (float)num6 / 16f));
					}
				}
				for (int num7 = 0; num7 <= 8; num7++)
				{
					for (int num8 = 0; num8 <= 16; num8++)
					{
						int index = count + num7 * 17 + num8;
						Vector3 value = vertices[index];
						value.z = Mathf.Lerp(z, z2, (float)num8 / 16f) + num5 + height * 0.006f;
						vertices[index] = value;
					}
				}
				eyeLaserOrigins.Add(vertices[count + 68 + 8]);
				for (int num9 = 0; num9 < 8; num9++)
				{
					for (int num10 = 0; num10 < 16; num10++)
					{
						int num11 = count + num9 * 17 + num10;
						list.Add(num11);
						list.Add(num11 + 1);
						list.Add(num11 + 16 + 2);
						list.Add(num11);
						list.Add(num11 + 16 + 2);
						list.Add(num11 + 16 + 1);
					}
				}
				for (int num12 = 0; num12 < 16; num12++)
				{
					AddSide(count + num12 + 1, count + num12);
					AddSide(count + 136 + num12, count + 136 + num12 + 1);
				}
				for (int num13 = 0; num13 < 8; num13++)
				{
					AddSide(count + num13 * 17, count + (num13 + 1) * 17);
					AddSide(count + (num13 + 1) * 17 + 16, count + num13 * 17 + 16);
				}
				int count2 = vertices.Count;
				int[] array3 = new int[4]
				{
					count,
					count + 16,
					count + 136 + 16,
					count + 136
				};
				foreach (int index2 in array3)
				{
					vertices.Add(vertices[index2] - Vector3.forward * (height * 0.016f));
					uv.Add(Vector2.zero);
				}
				sides.Add(count2);
				sides.Add(count2 + 2);
				sides.Add(count2 + 1);
				sides.Add(count2);
				sides.Add(count2 + 3);
				sides.Add(count2 + 2);
			}
			eyeRoot = new GameObject("Tribute eye glow");
			eyeRoot.transform.SetParent(base.transform, worldPositionStays: false);
			eyeMesh = new Mesh
			{
				name = "Surface fitted tribute eyes"
			};
			eyeMesh.SetVertices(vertices);
			eyeMesh.SetUVs(0, uv);
			eyeMesh.subMeshCount = 2;
			eyeMesh.SetTriangles(list, 0);
			eyeMesh.SetTriangles(sides, 1);
			eyeMesh.RecalculateBounds();
			eyeMesh.RecalculateNormals();
			eyeRoot.AddComponent<MeshFilter>().sharedMesh = eyeMesh;
			MeshRenderer meshRenderer = eyeRoot.AddComponent<MeshRenderer>();
			eyeMaterial = new Material(shader)
			{
				name = "Tribute red eye glow"
			};
			eyeSideMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit"))
			{
				name = "Tribute eye block edges"
			};
			eyeSideMaterial.SetColor("_BaseColor", new Color(0.25f, 0.008f, 0.01f));
			eyeSideMaterial.SetFloat("_Smoothness", 0f);
			eyeSideMaterial.EnableKeyword("_EMISSION");
			meshRenderer.sharedMaterials = new Material[2] { eyeMaterial, eyeSideMaterial };
			meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
			meshRenderer.receiveShadows = false;
			return true;
			void AddSide(int a, int b)
			{
				int count3 = vertices.Count;
				vertices.Add(vertices[a]);
				vertices.Add(vertices[b]);
				vertices.Add(vertices[a] - Vector3.forward * (height * 0.016f));
				vertices.Add(vertices[b] - Vector3.forward * (height * 0.016f));
				uv.Add(Vector2.zero);
				uv.Add(Vector2.right);
				uv.Add(Vector2.up);
				uv.Add(Vector2.one);
				sides.Add(count3);
				sides.Add(count3 + 1);
				sides.Add(count3 + 2);
				sides.Add(count3 + 1);
				sides.Add(count3 + 3);
				sides.Add(count3 + 2);
			}
		}

		private void OnDestroy()
		{
			edgeClearing?.Restore();
			DestroyEyeLasers();
			if (eyeMaterial != null)
			{
				if (Application.isPlaying)
				{
					UnityEngine.Object.Destroy(eyeMaterial);
				}
				else
				{
					UnityEngine.Object.DestroyImmediate(eyeMaterial);
				}
			}
			if (eyeSideMaterial != null)
			{
				if (Application.isPlaying)
				{
					UnityEngine.Object.Destroy(eyeSideMaterial);
				}
				else
				{
					UnityEngine.Object.DestroyImmediate(eyeSideMaterial);
				}
			}
			if (eyeMesh != null)
			{
				if (Application.isPlaying)
				{
					UnityEngine.Object.Destroy(eyeMesh);
				}
				else
				{
					UnityEngine.Object.DestroyImmediate(eyeMesh);
				}
			}
		}

		internal static bool HasHaystackClearance(Vector3 point, Vector3 center, float radius, float footprint)
		{
			float num = Mathf.Max(0f, radius) + Mathf.Max(0f, footprint) + 25f;
			return Vector3.ProjectOnPlane(point - center, Vector3.up).sqrMagnitude >= num * num;
		}

		internal static float FenceInsetForCandidate(int candidate, float footprint)
		{
			float t = (float)Mathf.Abs(candidate % 9) / 8f;
			return Mathf.Max(0f, footprint) + Mathf.Lerp(3f, 15f, t);
		}

		internal static Quaternion FacePlayArea(Vector3 point, Vector3 center, Quaternion fallback)
		{
			Vector3 vector = Vector3.ProjectOnPlane(center - point, Vector3.up);
			if (!(vector.sqrMagnitude > 0.001f))
			{
				return fallback;
			}
			return Quaternion.LookRotation(vector.normalized, Vector3.up);
		}

		internal static bool VisibleDuringRelocation(float age)
		{
			if (!(age < 0.18f))
			{
				return age >= 1.12f;
			}
			return true;
		}

		private void CacheRelocationGeometry()
		{
			if (relocationColliders != null)
			{
				return;
			}
			authoredScale = base.transform.localScale;
			relocationRenderers = GetComponentsInChildren<Renderer>(includeInactive: true);
			rendererForcedOff = new bool[relocationRenderers.Length];
			for (int i = 0; i < relocationRenderers.Length; i++)
			{
				rendererForcedOff[i] = relocationRenderers[i].forceRenderingOff;
			}
			relocationColliders = GetComponentsInChildren<Collider>(includeInactive: true);
			colliderEnabled = new bool[relocationColliders.Length];
			Bounds bounds = new Bounds(base.transform.position, Vector3.zero);
			for (int j = 0; j < relocationColliders.Length; j++)
			{
				colliderEnabled[j] = relocationColliders[j].enabled;
				if (colliderEnabled[j])
				{
					bounds.Encapsulate(relocationColliders[j].bounds);
				}
			}
			footprintRadius = Mathf.Max(3f, Mathf.Max(bounds.extents.x, bounds.extents.z));
			statueHeight = Mathf.Max(5f, bounds.size.y);
		}

		internal bool TickRelocation(HaystackDirector director)
		{
			if (director == null || director.gameObject.scene != base.gameObject.scene || director.TributeGnome.Day <= 0)
			{
				return false;
			}
			CacheRelocationGeometry();
			TributeGnomeState tributeGnome = director.TributeGnome;
			if (shownDay != tributeGnome.Day || shownChangedAt != tributeGnome.ChangedAt)
			{
				shownDay = tributeGnome.Day;
				shownChangedAt = tributeGnome.ChangedAt;
				departurePosition = base.transform.position;
				departureRotation = base.transform.rotation;
				appearanceBurstPlayed = false;
				if (edgeClearing == null)
				{
					edgeClearing = new FinalTornadoNature(base.gameObject.scene);
				}
				edgeClearing.ClearVolume(new Bounds(tributeGnome.Position + Vector3.up * (statueHeight * 0.5f), new Vector3((footprintRadius + 1f) * 2f, statueHeight + 1f, (footprintRadius + 1f) * 2f)));
				awaitingCollisionClear = true;
				playedApproachSound = false;
				if (director.DailyQuotaNow - tributeGnome.ChangedAt < 0.75)
				{
					PlayRelocationBurst(departurePosition, appearing: false);
				}
			}
			float num = (float)(director.DailyQuotaNow - tributeGnome.ChangedAt);
			bool flag = num >= 0.75f;
			base.transform.SetPositionAndRotation(flag ? tributeGnome.Position : departurePosition, flag ? Quaternion.Euler(0f, tributeGnome.Yaw, 0f) : departureRotation);
			base.transform.localScale = authoredScale;
			bool flag2 = VisibleDuringRelocation(num);
			for (int i = 0; i < relocationRenderers.Length; i++)
			{
				if (relocationRenderers[i] != null)
				{
					relocationRenderers[i].forceRenderingOff = !flag2 || rendererForcedOff[i];
				}
			}
			bool flag3 = num < 1.6f;
			if (!flag3 && awaitingCollisionClear)
			{
				awaitingCollisionClear = PlayerOverlapsStatue();
			}
			for (int j = 0; j < relocationColliders.Length; j++)
			{
				if (relocationColliders[j] != null)
				{
					relocationColliders[j].enabled = !flag3 && !awaitingCollisionClear && colliderEnabled[j];
				}
			}
			if (flag && !appearanceBurstPlayed)
			{
				appearanceBurstPlayed = true;
				if (num < 1.85f)
				{
					PlayRelocationBurst(tributeGnome.Position, appearing: true);
				}
			}
			return flag3;
		}

		private bool TickGone(HaystackDirector director)
		{
			if (!(director != null) || !(director.gameObject.scene == base.gameObject.scene) || !director.TributeGnome.Gone)
			{
				if (goneShown)
				{
					goneShown = false;
					ShowAfterGone();
				}
				return false;
			}
			CacheRelocationGeometry();
			float num = (float)(director.DailyQuotaNow - director.TributeGnome.ChangedAt);
			if (num < 1.3f)
			{
				return false;
			}
			if (!goneShown)
			{
				goneShown = true;
				if (num < 2.3f)
				{
					PlayRelocationBurst(base.transform.position, appearing: false);
				}
				StopPaymentWarning();
			}
			bool flag = num < 1.48f;
			for (int i = 0; i < relocationRenderers.Length; i++)
			{
				if (relocationRenderers[i] != null)
				{
					relocationRenderers[i].forceRenderingOff = !flag || rendererForcedOff[i];
				}
			}
			for (int j = 0; j < relocationColliders.Length; j++)
			{
				if (relocationColliders[j] != null)
				{
					relocationColliders[j].enabled = false;
				}
			}
			return true;
		}

		private void ShowAfterGone()
		{
			for (int i = 0; i < relocationRenderers.Length; i++)
			{
				if (relocationRenderers[i] != null)
				{
					relocationRenderers[i].forceRenderingOff = rendererForcedOff[i];
				}
			}
			for (int j = 0; j < relocationColliders.Length; j++)
			{
				if (relocationColliders[j] != null)
				{
					relocationColliders[j].enabled = colliderEnabled[j];
				}
			}
		}

		private bool PlayerOverlapsStatue()
		{
			PhysicsPlayerController.CopySpawnedPlayers(nearbyPlayers);
			foreach (PhysicsPlayerController nearbyPlayer in nearbyPlayers)
			{
				if (nearbyPlayer == null || nearbyPlayer.IsDeveloperSpectator)
				{
					continue;
				}
				CapsuleCollider component = nearbyPlayer.GetComponent<CapsuleCollider>();
				if (component == null || !component.enabled)
				{
					continue;
				}
				for (int i = 0; i < relocationColliders.Length; i++)
				{
					Collider collider = relocationColliders[i];
					if (!(collider == null) && colliderEnabled[i] && !collider.isTrigger && Physics.ComputePenetration(component, component.transform.position, component.transform.rotation, collider, collider.transform.position, collider.transform.rotation, out var _, out var _))
					{
						return true;
					}
				}
			}
			return false;
		}

		private void PlayRelocationBurst(Vector3 position, bool appearing)
		{
			GameObject gameObject = global::RecoveryArt.LoadModel("VFX/Special/GnomeRelocationSmoke");
			if (!(gameObject == null))
			{
				GameObject obj = UnityEngine.Object.Instantiate(gameObject);
				AuthoredParticleBurst component = obj.GetComponent<AuthoredParticleBurst>();
				if (component != null)
				{
					component.Play(position + Vector3.up * (statueHeight * 0.5f), Vector3.up, statueHeight, 1f);
				}
				UnityEngine.Object.Destroy(obj, 3f);
			}
		}

		internal bool TryChooseLocation(HaystackDirector director, int day, out Pose pose)
		{
			pose = default;
			CacheRelocationGeometry();
			if (relocationTerrains == null)
			{
				relocationTerrains = Array.FindAll(Terrain.activeTerrains, (Terrain t) => t.gameObject.scene == base.gameObject.scene);
			}
			if (placementVegetation == null)
			{
				placementVegetation = new BirdFlightSpace(director, relocationTerrains);
			}
			placementVegetation.Refresh();
			CachePlacementObstacles();
			relocationArea = WildlifePlayArea.Capture(director.DomeCenterWorld, 70f);
			if (!relocationArea.HasFence)
			{
				return false;
			}
			if (relocationSearchDay != day)
			{
				relocationSearchDay = day;
				relocationSearchAttempt = 0;
			}
			float num = (float)new System.Random((director.LayoutSeed * 397) ^ (day * 7919) ^ (relocationSearchAttempt++ * 104729)).NextDouble() * MathF.PI * 2f;
			Vector3 vector = ((director.TributeGnome.Day > 0) ? director.TributeGnome.Position : base.transform.position);
			if (relocationOrder.Length != 1024)
			{
				relocationOrder = new int[1024];
			}
			if (relocationDistance.Length != 1024)
			{
				relocationDistance = new float[1024];
			}
			for (int num2 = 0; num2 < 1024; num2++)
			{
				Vector3 vector2 = relocationArea.PointNearBoundary(num + (float)num2 * 2.3999631f, FenceInsetForCandidate(num2, footprintRadius));
				relocationOrder[num2] = num2;
				relocationDistance[num2] = Vector3.ProjectOnPlane(vector2 - vector, Vector3.up).sqrMagnitude;
			}
			float[] distances = relocationDistance;
			Array.Sort(relocationOrder, (int a, int b) => distances[b].CompareTo(distances[a]));
			for (int num3 = 0; num3 < 3072; num3++)
			{
				int num4 = relocationOrder[num3 % 1024];
				int num5 = num3 / 1024;
				float inset = FenceInsetForCandidate(num4, footprintRadius);
				Vector3 vector3 = relocationArea.PointNearBoundary(num + (float)num4 * 2.3999631f, inset);
				if (!relocationArea.Contains(vector3, footprintRadius + 1f) || !HasHaystackClearance(vector3, director.DomeCenterWorld, director.DomeRadius, footprintRadius) || (director.TributeGnome.Day > 0 && Vector3.ProjectOnPlane(vector3 - director.TributeGnome.Position, Vector3.up).sqrMagnitude < ((num5 < 2) ? 576f : 25f)) || !TryGround(vector3, out var height, out var slope) || slope > 16f)
				{
					continue;
				}
				vector3.y = height;
				bool flag = true;
				for (int num6 = 0; num6 < 8; num6++)
				{
					float f = (float)num6 * MathF.PI / 4f;
					Vector3 point = vector3 + new Vector3(Mathf.Sin(f), 0f, Mathf.Cos(f)) * footprintRadius;
					if (!TryGround(point, out var height2, out var _) || Mathf.Abs(height2 - height) > 0.55f)
					{
						flag = false;
						break;
					}
				}
				if (flag && !BirdFlightSpace.IntersectsDome(vector3, vector3 + Vector3.up * statueHeight, director.DomeCenterWorld, director.DomeRadius, director.DomeHeight, footprintRadius + 2f) && ClearPlacement(vector3 + Vector3.up * (statueHeight * 0.5f + 0.1f), new Vector3(footprintRadius + 1f, statueHeight * 0.5f, footprintRadius + 1f), num5 > 0))
				{
					pose = new Pose(vector3, FacePlayArea(vector3, relocationArea.Center, base.transform.rotation));
					return true;
				}
			}
			return false;
		}

		private bool ClearPlacement(Vector3 center, Vector3 halfSize, bool allowTreeClearing = false)
		{
			Bounds bounds = new Bounds(center, halfSize * 2f);
			if (!allowTreeClearing && placementVegetation != null && placementVegetation.IntersectsVegetation(bounds))
			{
				return false;
			}
			if (placementStaticBounds != null)
			{
				Bounds[] array = placementStaticBounds;
				foreach (Bounds bounds2 in array)
				{
					if (bounds2.Intersects(bounds))
					{
						return false;
					}
				}
			}
			int num = Physics.OverlapBoxNonAlloc(center, halfSize, placementHits, Quaternion.identity, -1, QueryTriggerInteraction.Ignore);
			if (num == placementHits.Length)
			{
				return false;
			}
			for (int j = 0; j < num; j++)
			{
				Collider collider = placementHits[j];
				if (!(collider == null) && !(collider is TerrainCollider) && !collider.transform.IsChildOf(base.transform) && (!allowTreeClearing || !IsClearableEdgeTree(collider)))
				{
					return false;
				}
			}
			return true;
		}

		private static bool IsClearableEdgeTree(Collider collider)
		{
			if (collider.GetComponentInParent<ProceduralNatureColliderCuller>() == null)
			{
				return false;
			}
			Transform parent = collider.transform;
			while (parent != null)
			{
				if (FinalTornadoNature.IsTree(parent.name))
				{
					return true;
				}
				parent = parent.parent;
			}
			return false;
		}

		private void CachePlacementObstacles()
		{
			List<Bounds> list = new List<Bounds>();
			MeshRenderer[] array = UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None);
			foreach (MeshRenderer meshRenderer in array)
			{
				if (!(meshRenderer.gameObject.scene != base.gameObject.scene) && !meshRenderer.transform.IsChildOf(base.transform) && !(meshRenderer.GetComponentInParent<Rigidbody>() != null) && !(meshRenderer.bounds.size.y < 0.8f) && !(meshRenderer.bounds.size.y > 70f) && !(Mathf.Max(meshRenderer.bounds.size.x, meshRenderer.bounds.size.z) > 40f))
				{
					list.Add(meshRenderer.bounds);
				}
			}
			Collider[] array2 = UnityEngine.Object.FindObjectsByType<Collider>(FindObjectsSortMode.None);
			foreach (Collider collider in array2)
			{
				if (collider.gameObject.scene != base.gameObject.scene || collider.isTrigger || collider is TerrainCollider || collider.attachedRigidbody != null || collider.transform.IsChildOf(base.transform) || IsClearableEdgeTree(collider))
				{
					continue;
				}
				Bounds local;
				if (collider is BoxCollider boxCollider)
				{
					local = new Bounds(boxCollider.center, boxCollider.size);
				}
				else if (collider is CapsuleCollider capsuleCollider)
				{
					Vector3 size = Vector3.one * (capsuleCollider.radius * 2f);
					size[capsuleCollider.direction] = Mathf.Max(capsuleCollider.height, capsuleCollider.radius * 2f);
					local = new Bounds(capsuleCollider.center, size);
				}
				else if (collider is SphereCollider sphereCollider)
				{
					local = new Bounds(sphereCollider.center, Vector3.one * sphereCollider.radius * 2f);
				}
				else
				{
					if (!(collider is MeshCollider meshCollider) || !(meshCollider.sharedMesh != null))
					{
						if (collider.enabled)
						{
							list.Add(collider.bounds);
						}
						continue;
					}
					local = meshCollider.sharedMesh.bounds;
				}
				list.Add(BirdFlightSpace.TransformBounds(local, collider.transform.localToWorldMatrix));
			}
			placementStaticBounds = list.ToArray();
		}

		internal bool TryCompanionPose(TributeGnomeState state, int slot, out Pose pose)
		{
			pose = default;
			Quaternion quaternion = Quaternion.Euler(0f, state.Yaw, 0f);
			for (int i = 0; i < 3; i++)
			{
				float f = (-65f + (float)slot * 26f) * (MathF.PI / 180f);
				Vector3 vector = state.Position + quaternion * new Vector3(Mathf.Sin(f), 0f, Mathf.Cos(f)) * (footprintRadius + 1.7f + (float)i * 0.8f);
				if ((relocationArea == null || relocationArea.Contains(vector, 3f)) && TryGround(vector, out var height, out var slope) && !(slope > 25f))
				{
					vector.y = height;
					if (ClearPlacement(vector + Vector3.up * 0.7f, new Vector3(0.45f, 0.6f, 0.45f)))
					{
						pose = new Pose(vector + Vector3.up * 0.35f, quaternion);
						return true;
					}
				}
			}
			return false;
		}

		private bool TryGround(Vector3 point, out float height, out float slope)
		{
			if (relocationTerrains == null)
			{
				relocationTerrains = Array.FindAll(Terrain.activeTerrains, (Terrain t) => t.gameObject.scene == base.gameObject.scene);
			}
			Terrain[] array = relocationTerrains;
			foreach (Terrain terrain in array)
			{
				if (!(terrain == null) && !(terrain.terrainData == null))
				{
					Vector3 vector = point - terrain.transform.position;
					Vector3 size = terrain.terrainData.size;
					if (!(vector.x < 0f) && !(vector.z < 0f) && !(vector.x > size.x) && !(vector.z > size.z))
					{
						height = terrain.SampleHeight(point) + terrain.transform.position.y;
						slope = terrain.terrainData.GetSteepness(vector.x / size.x, vector.z / size.z);
						return true;
					}
				}
			}
			height = (slope = 0f);
			return false;
		}

		internal static float PaymentWarningAmount(DailyQuotaState quota, double now, bool eligible)
		{
			if (!eligible || !quota.Started || quota.Failed || quota.Rate <= 0f)
			{
				return 0f;
			}
			double num = quota.Remaining(now);
			if (num <= 0.0 || num >= 25.0)
			{
				return 0f;
			}
			return Mathf.SmoothStep(0f, 1f, 1f - (float)num / 25f);
		}

		private void UpdatePaymentWarning(HaystackDirector director, bool relocating)
		{
			float num = ((director != null) ? PaymentWarningAmount(director.DailyQuota, director.DailyQuotaNow, !relocating && director.gameObject.scene == base.gameObject.scene && director.DailyQuotaVisible) : 0f);
			if (num <= 0f)
			{
				StopPaymentWarning();
				return;
			}
			GameplayCameraShake.Sustain(GetInstanceID(), base.transform.position, 35f, num * 0.6f);
			if (!warningVisible)
			{
				CacheWarningVisuals();
				foreach (WarningVisual warningVisual in warningVisuals)
				{
					if (warningVisual.Source != null)
					{
						warningVisual.WasForcedOff = warningVisual.Source.forceRenderingOff;
					}
				}
				warningVisible = true;
			}
			float num2 = (float)(director.DailyQuotaNow % 1000.0);
			Vector3 vector = new Vector3(Mathf.Sin(num2 * 37f), Mathf.Sin(num2 * 43f) * 0.35f, Mathf.Sin(num2 * 31f + 1.3f)) * (0.055f * num);
			foreach (WarningVisual warningVisual2 in warningVisuals)
			{
				if (!(warningVisual2.Source == null) && !(warningVisual2.Display == null))
				{
					warningVisual2.Display.transform.localPosition = warningVisual2.Source.transform.InverseTransformVector(vector);
					warningVisual2.Display.enabled = warningVisual2.Source.enabled && !warningVisual2.WasForcedOff;
					warningVisual2.Source.forceRenderingOff = true;
				}
			}
			if (warningRumble == null)
			{
				GameplaySfxLibrary gameplaySfxLibrary = GameplaySfxLibrary.ResolveActiveLibrary();
				AudioClip[] array = ((gameplaySfxLibrary != null) ? gameplaySfxLibrary.GetEventBank(GameplaySfxEvent.TornadoRumble) : null);
				if (array == null || array.Length == 0)
				{
					return;
				}
				warningRumble = base.gameObject.AddComponent<AudioSource>();
				warningRumble.outputAudioMixerGroup = gameplaySfxLibrary.WorldOutput;
				GameplaySfxPlayback.ConfigureSpatialLoopSource(warningRumble, 3f, 45f);
				warningRumble.clip = global::RecoveryAudio.Resolve(array[0]);
			}
			GameplaySfxPlayback.ApplyLoopVolume(warningRumble, 0.7f * num);
			if (!warningRumble.isPlaying)
			{
				warningRumble.Play();
			}
		}

		private void CacheWarningVisuals()
		{
			if (warningVisuals.Count != 0)
			{
				return;
			}
			CacheRelocationGeometry();
			Transform transform = base.transform.Find("Gnome statue visual");
			if (transform == null)
			{
				return;
			}
			MeshRenderer[] componentsInChildren = transform.GetComponentsInChildren<MeshRenderer>(includeInactive: true);
			foreach (MeshRenderer meshRenderer in componentsInChildren)
			{
				MeshFilter component = meshRenderer.GetComponent<MeshFilter>();
				if (!(component == null) && !(component.sharedMesh == null))
				{
					GameObject obj = new GameObject("Payment warning visual");
					obj.layer = meshRenderer.gameObject.layer;
					obj.transform.SetParent(meshRenderer.transform, worldPositionStays: false);
					obj.AddComponent<MeshFilter>().sharedMesh = component.sharedMesh;
					MeshRenderer meshRenderer2 = obj.AddComponent<MeshRenderer>();
					meshRenderer2.sharedMaterials = meshRenderer.sharedMaterials;
					meshRenderer2.shadowCastingMode = meshRenderer.shadowCastingMode;
					meshRenderer2.receiveShadows = meshRenderer.receiveShadows;
					meshRenderer2.lightProbeUsage = meshRenderer.lightProbeUsage;
					meshRenderer2.reflectionProbeUsage = meshRenderer.reflectionProbeUsage;
					meshRenderer2.renderingLayerMask = meshRenderer.renderingLayerMask;
					meshRenderer2.enabled = false;
					warningVisuals.Add(new WarningVisual
					{
						Source = meshRenderer,
						Display = meshRenderer2
					});
				}
			}
		}

		private void RestorePaymentWarningVisuals()
		{
			if (warningVisible)
			{
				foreach (WarningVisual warningVisual in warningVisuals)
				{
					if (warningVisual.Source != null)
					{
						warningVisual.Source.forceRenderingOff = warningVisual.WasForcedOff;
					}
					if (warningVisual.Display != null)
					{
						warningVisual.Display.enabled = false;
					}
				}
			}
			warningVisible = false;
		}

		private void StopPaymentWarning()
		{
			RestorePaymentWarningVisuals();
			if (warningRumble != null && warningRumble.isPlaying)
			{
				warningRumble.Stop();
			}
		}

		private void OnDisable()
		{
			StopPaymentWarning();
		}

		private void Awake()
		{
			if (GetComponent<QuotaGroundTrail>() == null)
			{
				base.gameObject.AddComponent<QuotaGroundTrail>();
			}
		}

		internal bool IsWithinOfferingReach(Vector3 position)
		{
			return IsWithinOfferingReach(position, 2.4f);
		}

		internal bool IsWithinOfferingReach(Vector3 position, float reach)
		{
			CacheRelocationGeometry();
			Collider[] array = relocationColliders;
			foreach (Collider collider in array)
			{
				if (collider != null && collider.enabled && !collider.isTrigger && (((collider is MeshCollider { convex: false }) ? collider.bounds.ClosestPoint(position) : collider.ClosestPoint(position)) - position).sqrMagnitude <= reach * reach)
				{
					return true;
				}
			}
			return false;
		}

		private void Update()
		{
			RestorePaymentWarningVisuals();
			HaystackDirector activeLocalDirector = HaystackDirector.ActiveLocalDirector;
			if (TickGone(activeLocalDirector))
			{
				return;
			}
			bool flag = TickRelocation(activeLocalDirector);
			bool flag2 = activeLocalDirector != null && activeLocalDirector.gameObject.scene == base.gameObject.scene && activeLocalDirector.DailyQuotaVisible && activeLocalDirector.DailyQuota.IsPaymentWindow(activeLocalDirector.DailyQuotaNow);
			UpdateEyePresentation(flag2 && !flag, Time.unscaledDeltaTime, Time.unscaledTime);
			UpdatePaymentWarning(activeLocalDirector, flag);
			if (flag || playedApproachSound || Time.unscaledTime < nextApproachCheck)
			{
				return;
			}
			nextApproachCheck = Time.unscaledTime + 0.2f;
			NetworkManager singleton = NetworkManager.Singleton;
			if (!(singleton == null) && singleton.IsClient)
			{
				PhysicsPlayerController physicsPlayerController = ((singleton.LocalClient?.PlayerObject != null) ? singleton.LocalClient.PlayerObject.GetComponent<PhysicsPlayerController>() : null);
				if (!(physicsPlayerController == null) && physicsPlayerController.IsSpawned && physicsPlayerController.IsOwner && !physicsPlayerController.IsCollapsed && !physicsPlayerController.IsDeveloperSpectator && !((physicsPlayerController.transform.position - base.transform.position).sqrMagnitude > 144f))
				{
					playedApproachSound = true;
					GameplayEventSfx.PlayWorld(GameplaySfxEvent.GnomeDiscovery, base.transform.position + Vector3.up * 2f, 1f, 0.86f);
				}
			}
		}

		public static bool TryGetAimed(PhysicsPlayerController player, out GnomeTributeStatue statue)
		{
			statue = null;
			if (player != null && player.AcceptGameplayInput && player.ViewCamera != null)
			{
				return TryHit(player, new Ray(player.ViewCamera.transform.position, player.ViewCamera.transform.forward), 4.5f, out statue);
			}
			return false;
		}

		internal static bool TryHit(PhysicsPlayerController player, Ray ray, float range, out GnomeTributeStatue statue)
		{
			statue = null;
			int num = Physics.RaycastNonAlloc(ray, Hits, range, -1, QueryTriggerInteraction.Ignore);
			if (num == Hits.Length)
			{
				return false;
			}
			float num2 = float.PositiveInfinity;
			for (int i = 0; i < num; i++)
			{
				RaycastHit raycastHit = Hits[i];
				if (!(raycastHit.collider == null) && !raycastHit.collider.transform.IsChildOf(player.transform) && !(raycastHit.distance >= num2))
				{
					num2 = raycastHit.distance;
					statue = raycastHit.collider.GetComponentInParent<GnomeTributeStatue>();
				}
			}
			if (statue != null)
			{
				return statue.isActiveAndEnabled;
			}
			return false;
		}
	}
}
