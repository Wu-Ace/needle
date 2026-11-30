using System;
using System.Collections.Generic;
using NeedleInAHaystack.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace NeedleInAHaystack
{
	internal sealed class LaserTreeCutView : MonoBehaviour
	{
		private sealed class Felling
		{
			public double At;

			public Vector3 Base;

			public Vector3 Fall;

			public Vector3 Axis;

			public Vector3 CutPoint;

			public Vector3 Hinge;

			public Vector3 HingeRest;

			public Matrix4x4 TopStanding;

			public float CutHeight;

			public float Radius;

			public float TopRadius;

			public float Length;

			public float FallSeconds;

			public float RestAngle;

			public bool Landed;

			public Mesh Stump;

			public Material Bark;

			public MaterialPropertyBlock Ember;

			public readonly List<ProceduralNatureRenderer.TreePiece> Pieces = new List<ProceduralNatureRenderer.TreePiece>();
		}

		private const int StumpSegments = 14;

		private const int FaceSegments = 20;

		private const float StumpEmbed = 0.3f;

		private const int MaximumFellings = 16;

		private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

		private static readonly Color EmberColor = new Color(4.2f, 1.1f, 0.25f, 1f);

		private Scene scene;

		private bool presents;

		private Func<double> clock;

		private LaserTreeForest forest;

		private readonly List<Felling> fellings = new List<Felling>();

		private readonly List<int> bulkScratch = new List<int>();

		private readonly HashSet<int> targetScratch = new HashSet<int>();

		private readonly List<ProceduralNatureRenderer.TreePiece> pieceScratch = new List<ProceduralNatureRenderer.TreePiece>();

		private readonly Dictionary<Material, Material> materialCopies = new Dictionary<Material, Material>();

		private Material cutFace;

		private Material barkFallback;

		private Texture2D cutFaceTexture;

		private Mesh face;

		internal LaserTreeForest Forest => forest ?? (forest = new LaserTreeForest(scene));

		private double Now
		{
			get
			{
				if (clock == null)
				{
					return Time.timeAsDouble;
				}
				return clock();
			}
		}

		internal void Configure(Scene owner, bool presentsVisuals, Func<double> serverClock)
		{
			scene = owner;
			presents = presentsVisuals;
			clock = serverClock;
		}

		internal void Apply(LaserTreeCut cut)
		{
			if (Forest.Cut(cut.Tree, out var first, out var drawnBy))
			{
				float num = (float)(Now - cut.At);
				if (presents && !(cut.At <= 0.0) && !(num >= 4f) && (!(drawnBy == null) || forest.DrawsOwnTrees(first.Terrain)))
				{
					StartFelling(first, cut, Mathf.Max(0f, num), (drawnBy != null) ? drawnBy : forest.AnyRenderer);
				}
			}
		}

		internal void Reconcile(IReadOnlyList<LaserTreeCut> cuts)
		{
			if (cuts == null || (cuts.Count == 0 && forest == null))
			{
				return;
			}
			targetScratch.Clear();
			foreach (LaserTreeCut cut in cuts)
			{
				targetScratch.Add(cut.Tree);
			}
			if (Forest.HasCutOutside(targetScratch))
			{
				ClearFellings();
				forest.RestoreAll();
			}
			bulkScratch.Clear();
			double now = Now;
			foreach (LaserTreeCut cut2 in cuts)
			{
				if (!forest.IsCut(cut2.Tree))
				{
					if (presents && cut2.At > 0.0 && now - cut2.At < 4.0)
					{
						Apply(cut2);
					}
					else
					{
						bulkScratch.Add(cut2.Tree);
					}
				}
			}
			forest.CutMany(bulkScratch);
		}

		private void Update()
		{
			forest?.Sync();
		}

		private void LateUpdate()
		{
			if (fellings.Count == 0)
			{
				return;
			}
			double now = Now;
			for (int num = fellings.Count - 1; num >= 0; num--)
			{
				Felling felling = fellings[num];
				float num2 = (float)(now - felling.At);
				if (num2 >= 5.2f)
				{
					Release(felling);
					fellings.RemoveAt(num);
				}
				else
				{
					Draw(felling, Mathf.Max(0f, num2));
				}
			}
		}

		private void StartFelling(LaserTreeForest.Tree tree, LaserTreeCut cut, float age, ProceduralNatureRenderer source)
		{
			if (source == null)
			{
				return;
			}
			EnsureSharedResources();
			Felling felling = new Felling
			{
				At = cut.At,
				Ember = new MaterialPropertyBlock()
			};
			pieceScratch.Clear();
			source.CollectTreePieces(tree.Prefab, tree.Position, pieceScratch);
			foreach (ProceduralNatureRenderer.TreePiece item in pieceScratch)
			{
				if (item.Cast == ShadowCastingMode.ShadowsOnly)
				{
					continue;
				}
				Material material = Copy(item.Material);
				if (!(material == null))
				{
					felling.Pieces.Add(new ProceduralNatureRenderer.TreePiece(item.Mesh, item.Submesh, material, item.Relative, ShadowCastingMode.On));
					if (felling.Bark == null && IsWoody(item.Material))
					{
						felling.Bark = material;
					}
				}
			}
			pieceScratch.Clear();
			if (felling.Pieces.Count != 0)
			{
				if (felling.Bark == null)
				{
					felling.Bark = barkFallback;
				}
				if (fellings.Count >= 16)
				{
					Release(fellings[0]);
					fellings.RemoveAt(0);
				}
				float num = LaserTreeCutPolicy.ClampCutHeight(cut.Height, tree.TrunkTop);
				float num2 = Mathf.Max(num + 1f, tree.Height);
				Vector3 vector = LaserTreeCutPolicy.FallDirection(cut.FallYaw);
				float num3 = tree.TrunkRadiusAt(num);
				felling.Base = tree.TrunkCenter;
				felling.Fall = vector;
				felling.Axis = Vector3.Cross(Vector3.up, vector);
				felling.CutHeight = num;
				felling.Radius = num3;
				felling.TopRadius = tree.TrunkRadiusAt(0f);
				felling.Length = num2 - num;
				felling.CutPoint = tree.TrunkCenterAt(num);
				felling.Hinge = felling.CutPoint + vector * num3;
				float num4 = Mathf.Clamp(felling.Length / num2, 0.5f, 1f);
				Vector3 vector2 = felling.CutPoint - (tree.TrunkCenter + Vector3.up * num);
				felling.TopStanding = Matrix4x4.TRS(tree.Position + Vector3.up * num + vector2, tree.Rotation, new Vector3(tree.Scale.x, tree.Scale.y * num4, tree.Scale.z));
				float fallback = forest.GroundHeight(tree.Position, tree.Position.y);
				Vector3 vector3 = tree.TrunkCenter + vector * (num3 * 2.2f);
				vector3.y = forest.GroundHeight(vector3, fallback) + 0.45f;
				felling.HingeRest = vector3;
				float crownGroundHeight = forest.GroundHeight(vector3 + vector * felling.Length, fallback) + 0.9f;
				felling.RestAngle = LaserTreeCutPolicy.RestAngle(vector3.y, crownGroundHeight, felling.Length);
				felling.FallSeconds = LaserTreeCutPolicy.FallSeconds(felling.Length);
				felling.Landed = age >= felling.FallSeconds;
				felling.Stump = BuildStump(tree, num, felling.Base);
				fellings.Add(felling);
				if (age < 0.3f)
				{
					GameplayVfxRouter.Play(GameplayVfxEvent.FuseSparks, felling.CutPoint, -vector);
					GameplayVfxRouter.Play(GameplayVfxEvent.ContactPuff, felling.CutPoint, Vector3.up, 0.8f);
				}
			}
		}

		private void Draw(Felling felling, float age)
		{
			float num = LaserTreeCutPolicy.FallAngle(age, felling.FallSeconds, felling.RestAngle);
			float num2 = Mathf.Max(0.001f, LaserTreeCutPolicy.FadeScale(age));
			float num3 = (1f - num2) * 0.6f;
			float t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1f, num / Mathf.Max(1f, felling.RestAngle)));
			Vector3 vector = Vector3.Lerp(felling.Hinge, felling.HingeRest, t) + Vector3.down * num3;
			Matrix4x4 matrix4x = Matrix4x4.TRS(vector, Quaternion.AngleAxis(num, felling.Axis), Vector3.one * num2) * Matrix4x4.Translate(-felling.Hinge);
			Matrix4x4 matrix4x2 = matrix4x * felling.TopStanding;
			foreach (ProceduralNatureRenderer.TreePiece piece in felling.Pieces)
			{
				Render(piece.Material, piece.Mesh, piece.Submesh, matrix4x2 * piece.Relative, piece.Cast, null);
			}
			felling.Ember.SetColor(EmissionColorId, EmberColor * LaserTreeCutPolicy.EmberGlow(age));
			Vector3 s = new Vector3(felling.Radius, 1f, felling.Radius);
			Vector3 s2 = new Vector3(felling.TopRadius, 1f, felling.TopRadius);
			Render(cutFace, face, 0, matrix4x * Matrix4x4.TRS(felling.CutPoint, Quaternion.Euler(180f, 0f, 0f), s2), ShadowCastingMode.Off, felling.Ember);
			Matrix4x4 matrix4x3 = Matrix4x4.TRS(felling.Base + Vector3.down * num3, Quaternion.identity, Vector3.one * num2);
			Render(felling.Bark, felling.Stump, 0, matrix4x3, ShadowCastingMode.On, null);
			Render(cutFace, face, 0, matrix4x3 * Matrix4x4.TRS(felling.CutPoint - felling.Base, Quaternion.identity, s), ShadowCastingMode.Off, felling.Ember);
			if (!felling.Landed && age >= felling.FallSeconds)
			{
				Land(felling, vector);
			}
		}

		private static void Land(Felling felling, Vector3 hinge)
		{
			felling.Landed = true;
			Vector3 vector = Quaternion.AngleAxis(felling.RestAngle, felling.Axis) * Vector3.up;
			for (int i = 1; i <= 3; i++)
			{
				GameplayVfxRouter.Play(GameplayVfxEvent.PlacementDust, hinge + vector * (felling.Length * (float)i / 4f), Vector3.up);
			}
			GameplayEventSfx.PlayWorld(GameplaySfxEvent.BodyImpact, hinge + vector * (felling.Length * 0.4f), 0.55f, 1.3f);
		}

		private void Render(Material material, Mesh mesh, int submesh, Matrix4x4 matrix, ShadowCastingMode cast, MaterialPropertyBlock properties)
		{
			if (!(material == null) && !(mesh == null))
			{
				RenderParams renderParams = new RenderParams(material);
				renderParams.shadowCastingMode = cast;
				renderParams.receiveShadows = cast != ShadowCastingMode.ShadowsOnly;
				renderParams.layer = base.gameObject.layer;
				renderParams.lightProbeUsage = LightProbeUsage.Off;
				renderParams.matProps = properties;
				renderParams.worldBounds = WorldBounds(mesh.bounds, matrix);
				RenderParams rparams = renderParams;
				Graphics.RenderMesh(in rparams, mesh, submesh, matrix);
			}
		}

		private static Bounds WorldBounds(Bounds local, Matrix4x4 matrix)
		{
			Vector3 extents = local.extents;
			return new Bounds(size: new Vector3(Mathf.Abs(matrix.m00) * extents.x + Mathf.Abs(matrix.m01) * extents.y + Mathf.Abs(matrix.m02) * extents.z, Mathf.Abs(matrix.m10) * extents.x + Mathf.Abs(matrix.m11) * extents.y + Mathf.Abs(matrix.m12) * extents.z, Mathf.Abs(matrix.m20) * extents.x + Mathf.Abs(matrix.m21) * extents.y + Mathf.Abs(matrix.m22) * extents.z) * 2f + Vector3.one, center: matrix.MultiplyPoint3x4(local.center));
		}

		private Material Copy(Material source)
		{
			if (source == null)
			{
				return null;
			}
			if (materialCopies.TryGetValue(source, out var value) && value != null)
			{
				return value;
			}
			value = new Material(source)
			{
				name = source.name + " (laser-cut tree)",
				hideFlags = HideFlags.DontSave
			};
			materialCopies[source] = value;
			return value;
		}

		internal static bool IsWoody(Material material)
		{
			if (material == null)
			{
				return false;
			}
			if (((material.shader != null) ? material.shader.name : string.Empty).IndexOf("Trunk", StringComparison.OrdinalIgnoreCase) < 0 && material.name.IndexOf("Trunk", StringComparison.OrdinalIgnoreCase) < 0 && material.name.IndexOf("Bark", StringComparison.OrdinalIgnoreCase) < 0)
			{
				return material.name.IndexOf("Wood", StringComparison.OrdinalIgnoreCase) >= 0;
			}
			return true;
		}

		private void EnsureSharedResources()
		{
			if (face == null)
			{
				face = BuildFace();
			}
			if (cutFace != null)
			{
				return;
			}
			cutFaceTexture = BuildCutFaceTexture();
			Material material = global::RecoveryArt.LoadMaterial("MachineRemakes/Materials/MachineLampLit");
			Shader shader = ((material == null) ? Shader.Find("Universal Render Pipeline/Lit") : null);
			if (!(material == null) || !(shader == null))
			{
				cutFace = ((material != null) ? new Material(material) : new Material(shader));
				cutFace.name = "Laser-cut wood face";
				cutFace.hideFlags = HideFlags.DontSave;
				cutFace.SetTexture("_BaseMap", cutFaceTexture);
				cutFace.SetTextureScale("_BaseMap", Vector2.one);
				cutFace.SetTextureOffset("_BaseMap", Vector2.zero);
				cutFace.SetColor("_BaseColor", Color.white);
				cutFace.SetFloat("_Metallic", 0f);
				cutFace.SetFloat("_Smoothness", 0.08f);
				if (cutFace.HasProperty("_SpecularStrength"))
				{
					cutFace.SetFloat("_SpecularStrength", 0.3f);
				}
				cutFace.EnableKeyword("_EMISSION");
				cutFace.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
				cutFace.SetColor(EmissionColorId, Color.black);
				barkFallback = new Material(cutFace)
				{
					name = "Laser-cut stump bark",
					hideFlags = HideFlags.DontSave
				};
				barkFallback.SetTexture("_BaseMap", Texture2D.whiteTexture);
				barkFallback.SetColor("_BaseColor", new Color(0.36f, 0.25f, 0.17f, 1f));
			}
		}

		private static Texture2D BuildCutFaceTexture()
		{
			Texture2D texture2D = new Texture2D(64, 64, TextureFormat.RGBA32, mipChain: true)
			{
				name = "Laser-cut end grain",
				wrapMode = TextureWrapMode.Clamp,
				filterMode = FilterMode.Bilinear,
				hideFlags = HideFlags.DontSave
			};
			Color a = new Color(0.78f, 0.62f, 0.4f, 1f);
			Color b = new Color(0.63f, 0.47f, 0.29f, 1f);
			Color b2 = new Color(0.16f, 0.11f, 0.08f, 1f);
			Color color = new Color(0.33f, 0.23f, 0.15f, 1f);
			Color32[] array = new Color32[4096];
			for (int i = 0; i < 64; i++)
			{
				for (int j = 0; j < 64; j++)
				{
					float num = ((float)j + 0.5f) / 64f * 2f - 1f;
					float num2 = ((float)i + 0.5f) / 64f * 2f - 1f;
					float num3 = Mathf.Sqrt(num * num + num2 * num2);
					float num4 = Mathf.PerlinNoise((float)j * 0.21f + 3.7f, (float)i * 0.21f + 9.1f);
					float t = Mathf.SmoothStep(0.55f, 1f, Mathf.Abs(Mathf.Sin(num3 * 21f + num4 * 1.4f))) * 0.55f;
					Color a2 = Color.Lerp(a, b, t) * (0.93f + 0.1f * num4);
					if (num3 < 0.08f)
					{
						a2 = Color.Lerp(a2, b, 0.7f);
					}
					a2 = Color.Lerp(a2, b2, Mathf.SmoothStep(0.7f, 0.9f, num3 + (num4 - 0.5f) * 0.08f) * 0.85f);
					if (num3 > 0.93f)
					{
						a2 = color;
					}
					a2.a = 1f;
					array[i * 64 + j] = a2;
				}
			}
			texture2D.SetPixels32(array);
			texture2D.Apply(updateMipmaps: true, makeNoLongerReadable: true);
			return texture2D;
		}

		private static Mesh BuildFace()
		{
			Vector3[] array = new Vector3[22];
			Vector3[] array2 = new Vector3[array.Length];
			Vector2[] array3 = new Vector2[array.Length];
			int[] array4 = new int[60];
			array2[0] = Vector3.up;
			array3[0] = new Vector2(0.5f, 0.5f);
			for (int i = 0; i <= 20; i++)
			{
				float f = (float)i * MathF.PI * 2f / 20f;
				float num = Mathf.Cos(f);
				float num2 = Mathf.Sin(f);
				array[i + 1] = new Vector3(num, 0f, num2);
				array2[i + 1] = Vector3.up;
				array3[i + 1] = new Vector2(0.5f + 0.5f * num, 0.5f + 0.5f * num2);
			}
			for (int j = 0; j < 20; j++)
			{
				array4[j * 3] = 0;
				array4[j * 3 + 1] = j + 2;
				array4[j * 3 + 2] = j + 1;
			}
			Mesh mesh = new Mesh();
			mesh.name = "Laser-cut face";
			mesh.hideFlags = HideFlags.DontSave;
			mesh.vertices = array;
			mesh.normals = array2;
			mesh.uv = array3;
			mesh.triangles = array4;
			mesh.RecalculateTangents();
			mesh.RecalculateBounds();
			return mesh;
		}

		private static Mesh BuildStump(LaserTreeForest.Tree tree, float height, Vector3 foot)
		{
			int num = Mathf.Clamp(Mathf.CeilToInt(height / 0.1f), 1, 40) + 2;
			float[] array = new float[num];
			array[0] = -0.3f;
			for (int i = 1; i < num; i++)
			{
				array[i] = Mathf.Min(height, (float)(i - 1) * height / (float)(num - 2));
			}
			int num2 = 15;
			Vector3[] array2 = new Vector3[num2 * num];
			Vector3[] array3 = new Vector3[array2.Length];
			Vector2[] array4 = new Vector2[array2.Length];
			Color[] array5 = new Color[array2.Length];
			int[] array6 = new int[84 * (num - 1)];
			float b = MathF.PI * 2f * Mathf.Max(0.05f, tree.TrunkRadiusAt(height));
			for (int j = 0; j < num; j++)
			{
				float num3 = array[j];
				float height2 = Mathf.Max(0f, num3);
				Vector3 vector = tree.TrunkCenterAt(height2) - foot;
				vector.y = num3;
				float num4 = tree.TrunkRadiusAt(height2) * ((j == 0) ? 1.05f : 1f);
				float num5 = tree.TrunkRadiusAt(Mathf.Max(0f, num3 - 0.1f));
				float num6 = tree.TrunkRadiusAt(num3 + 0.1f);
				float y = (num5 - num6) / 0.2f;
				for (int k = 0; k < num2; k++)
				{
					float f = (float)k * MathF.PI * 2f / 14f;
					float num7 = Mathf.Cos(f);
					float num8 = Mathf.Sin(f);
					int num9 = j * num2 + k;
					array2[num9] = vector + new Vector3(num7 * num4, 0f, num8 * num4);
					array3[num9] = new Vector3(num7, y, num8).normalized;
					array4[num9] = new Vector2((float)k / 14f, (num3 + 0.3f) / Mathf.Max(0.05f, b));
					array5[num9] = new Color(0f, 1f, 0f, 1f);
				}
			}
			for (int l = 0; l + 1 < num; l++)
			{
				for (int m = 0; m < 14; m++)
				{
					int num10 = (l * 14 + m) * 6;
					int num11 = l * num2 + m;
					int num12 = num11 + num2;
					array6[num10] = num11;
					array6[num10 + 1] = num12;
					array6[num10 + 2] = num12 + 1;
					array6[num10 + 3] = num11;
					array6[num10 + 4] = num12 + 1;
					array6[num10 + 5] = num11 + 1;
				}
			}
			Mesh mesh = new Mesh();
			mesh.name = "Laser-cut stump";
			mesh.hideFlags = HideFlags.DontSave;
			mesh.vertices = array2;
			mesh.normals = array3;
			mesh.uv = array4;
			mesh.colors = array5;
			mesh.triangles = array6;
			mesh.RecalculateTangents();
			mesh.RecalculateBounds();
			return mesh;
		}

		private static void Release(Felling felling)
		{
			Discard(felling.Stump);
			felling.Stump = null;
			felling.Pieces.Clear();
		}

		private static void Discard(UnityEngine.Object owned)
		{
			if (!(owned == null))
			{
				if (Application.isPlaying)
				{
					UnityEngine.Object.Destroy(owned);
				}
				else
				{
					UnityEngine.Object.DestroyImmediate(owned);
				}
			}
		}

		private void ClearFellings()
		{
			foreach (Felling felling in fellings)
			{
				Release(felling);
			}
			fellings.Clear();
		}

		private void OnDestroy()
		{
			ClearFellings();
			forest?.Dispose();
			forest = null;
			foreach (Material value in materialCopies.Values)
			{
				Discard(value);
			}
			materialCopies.Clear();
			Discard(cutFace);
			Discard(barkFallback);
			Discard(cutFaceTexture);
			Discard(face);
		}
	}
}
