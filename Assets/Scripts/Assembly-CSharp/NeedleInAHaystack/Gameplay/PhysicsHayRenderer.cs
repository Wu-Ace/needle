using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack.Gameplay
{
	[DisallowMultipleComponent]
	public sealed class PhysicsHayRenderer : MonoBehaviour, IHayHeights
	{
		private const string ShaderName = "Needle in a Haystack/Physics Hay";

		private const int ChunkCellCount = 1024;

		internal const int NearStrawsPerCell = 28;

		internal const int MidStrawsPerCell = 10;

		internal const int FarStrawsPerCell = 4;

		private const float FallSeconds = 0.08f;

		private const float RiseSeconds = 0.22f;

		private const float MinimumSpeed = 0.25f;

		private const float FlowFadeSeconds = 0.4f;

		private const float FlowHeight = 0.06f;

		private const int VerticesPerStraw = 6;

		private static readonly int HeightsId = Shader.PropertyToID("_PhysHayHeights");

		private static readonly int GroundId = Shader.PropertyToID("_PhysHayGround");

		private static readonly int ChunksId = Shader.PropertyToID("_PhysHayChunks");

		private static readonly int OriginId = Shader.PropertyToID("_PhysHayOrigin");

		private static readonly int GridId = Shader.PropertyToID("_PhysHayGrid");

		private static readonly int StrawId = Shader.PropertyToID("_PhysHayStraw");

		private static readonly int LodId = Shader.PropertyToID("_PhysHayLod");

		private static readonly int BaseColorId = Shader.PropertyToID("_HayBaseColor");

		private static readonly int TipColorId = Shader.PropertyToID("_HayTipColor");

		private static readonly int DarkColorId = Shader.PropertyToID("_HayDarkColor");

		private static readonly int NeedlesId = Shader.PropertyToID("_PhysHayNeedles");

		private HayHeightfield field;

		private GraphicsBuffer heights;

		private GraphicsBuffer groundHeights;
        private GraphicsBuffer broadcastHeights;
        private readonly List<int> clippedChunks = new List<int>();
        private readonly Vector2[] clippedCells = new Vector2[1024];
        private GraphicsBuffer cameraHeights;
        private int displayRevision, cachedRevision = -1, cachedCamera;
        private Vector3 cachedEye;
        private Vector4 cachedWindow;
        private bool windowCached;
        private Camera[] activeCameras = new Camera[8];
        private readonly List<Plane[]> animationViews = new List<Plane[]>();
        private int animationViewCount;
        private PhysicsPlayerController[] interactionPlayers;
        private float nextInteractionScan;

        private GraphicsBuffer SelectCameraHeights(Camera camera)
        {
            Vector4 window = Shader.GetGlobalVector("_BroadcastHayWindow");
            if (window.w <= 0f || camera.cameraType != CameraType.Game) return heights;
            Vector3 subject = window;
            Vector3 eye = camera.transform.position;
            Vector2 start = new Vector2(eye.x, eye.z);
            Vector2 arm = new Vector2(subject.x, subject.z) - start;
            float lengthSquared = arm.sqrMagnitude;
            if (lengthSquared < .04f || lengthSquared > 900f) return heights;
            float radius = Mathf.Min(window.w, 3f);
            if (windowCached && cachedCamera == camera.GetInstanceID() && cachedRevision == displayRevision &&
                cachedEye.Equals(eye) && cachedWindow.Equals(window)) return broadcastHeights;
            windowCached = true;
            cachedCamera = camera.GetInstanceID(); cachedRevision = displayRevision;
            cachedEye = eye; cachedWindow = window;
            Vector3 margin = new Vector3(radius,0,radius);
            field.TryCellAt(Vector3.Min(eye,subject)-margin,out int left,out int bottom);
            field.TryCellAt(Vector3.Max(eye,subject)+margin,out int right,out int top);
            if (broadcastHeights == null) {
                broadcastHeights = new GraphicsBuffer(GraphicsBuffer.Target.Structured,shown.Length,8);
                broadcastHeights.SetData(shown);
            }
            foreach(int chunk in clippedChunks) broadcastHeights.SetData(shown,chunk*1024,chunk*1024,1024);
            clippedChunks.Clear();
            for(int cz=Mathf.Max(0,bottom)/32;cz<=Mathf.Min(field.Width-1,top)/32;cz++)
            for(int cx=Mathf.Max(0,left)/32;cx<=Mathf.Min(field.Width-1,right)/32;cx++) {
                int chunk = cz*field.ChunksPerSide+cx;
                bool changed=false;
                System.Array.Copy(shown,chunk*1024,clippedCells,0,1024);
                for(int cell=0;cell<1024;cell++) {
                    if (clippedCells[cell].x <= 0f) continue;
                    Vector3 point=field.CellCenter(cx*32+cell%32,cz*32+cell/32);
                    Vector2 delta=new Vector2(point.x,point.z)-start;
                    float t=Vector2.Dot(delta,arm)/lengthSquared;
                    if(t < -.25f || t > 1.04f) continue;
                    float lateral=(delta-arm*t).magnitude;
                    if(lateral>=radius) continue;
                    float ground=point.y;
                    float visible=Mathf.Max(0,Mathf.Lerp(eye.y,subject.y,t)-ground-1.25f);
                    float original=clippedCells[cell].x;
                    if(original<=visible) continue;
                    float blend=Mathf.SmoothStep(0,1,Mathf.InverseLerp(radius,radius*.65f,lateral));
                    clippedCells[cell].x=Mathf.Lerp(original,visible,blend);
                    changed=true;
                }
                if(changed){broadcastHeights.SetData(clippedCells,0,chunk*1024,1024);clippedChunks.Add(chunk);}
            }
            return broadcastHeights;
        }

		private GraphicsBuffer surfaceChunks;

		private GraphicsBuffer nearChunks;

		private GraphicsBuffer midChunks;

		private GraphicsBuffer farChunks;

		private float[] chunkGroundLow;

		private float[] chunkGroundHigh;

		private int uploadedGroundVersion = -1;

		private float[] target;

		private Vector2[] shown;

		private bool[] chunkHasHay;

		private bool[] chunkMoving;
        private ushort[] movingCellOffsets;
        private int[] movingCellCounts;
        private float[] settledCellTop;

		private float[] chunkTop;

		private readonly HayVisualBudget.Flights visualMotion = new();
        private readonly List<int> movingChunks = new List<int>();

		private readonly List<uint> surfaceList = new List<uint>();

		private readonly List<uint> nearList = new List<uint>();

		private readonly List<uint> midList = new List<uint>();

		private readonly List<uint> farList = new List<uint>();

		private readonly Plane[] frustum = new Plane[6];

		private Material surfaceMaterial;
        private Material aerialSurface;

		private Material boreSurface,boreStraws; private Material nearStrawMaterial;

		private Material midStrawMaterial;

		private Material farStrawMaterial;

		private MaterialPropertyBlock properties;

		private Color baseColor = new Color(0.72f, 0.43f, 0.09f);

		private Color tipColor = new Color(1f, 0.76f, 0.25f);

		private Color darkColor = new Color(0.25f, 0.12f, 0.025f);

		private float colourHeight = 10f;

		private float strandScale = 1f;

		private int seed;

		private bool allDirty;

		internal const float SnapDistance = 40f;

		private Vector3 animationEye;

		private bool animationEyeKnown;

		public bool Bound
		{
			get
			{
				if (field != null)
				{
					return heights != null;
				}
				return false;
			}
		}

		public PhysicsHayStraws.Look Look => new PhysicsHayStraws.Look(PhysicsHayStraws.StrawParameters(strandScale, seed), baseColor, tipColor, darkColor, colourHeight);

		public void Bind(HayHeightfield heap, Color hayBase, Color hayTip, Color hayDark, float pileHeight, float strawScale, int layoutSeed)
		{
			Release();
			field = heap;
			if (field != null)
			{

				baseColor = hayBase;
				tipColor = hayTip;
				darkColor = hayDark;
                colourHeight = Mathf.Max(0.5f, pileHeight);
				strandScale = Mathf.Max(0.25f, strawScale);
				seed = layoutSeed;
				int cellCount = field.CellCount;
				int num = field.ChunksPerSide * field.ChunksPerSide;
				target = new float[cellCount];
				shown = new Vector2[cellCount];
				chunkHasHay = new bool[num];
				chunkMoving = new bool[num];
                movingCellOffsets = new ushort[cellCount];
                movingCellCounts = new int[num];
                settledCellTop = new float[num];
				chunkTop = new float[num];
				movingChunks.Clear();
				chunkGroundLow = new float[num];
				chunkGroundHigh = new float[num];
				uploadedGroundVersion = -1;
				if (SystemInfo.supportsComputeShaders)
				{
					heights = new GraphicsBuffer(GraphicsBuffer.Target.Structured, cellCount, 8);
					groundHeights = new GraphicsBuffer(GraphicsBuffer.Target.Structured, cellCount, 4);
					surfaceChunks = new GraphicsBuffer(GraphicsBuffer.Target.Structured, num, 4);
					nearChunks = new GraphicsBuffer(GraphicsBuffer.Target.Structured, num, 4);
					midChunks = new GraphicsBuffer(GraphicsBuffer.Target.Structured, num, 4);
					farChunks = new GraphicsBuffer(GraphicsBuffer.Target.Structured, num, 4);
					allDirty = true;
				}
			}
		}

		public float HeightOrZero(int x, int z)
		{
			if (field == null || x < 0 || z < 0 || x >= field.Width || z >= field.Width)
			{
				return 0f;
			}
			int num = 32;
			return shown[(z / num * field.ChunksPerSide + x / num) * 1024 + z % num * num + x % num].x;
		}

		readonly HashSet<int> exposedChunks=new HashSet<int>();
        internal void ShowExposedCuts(HayHeightfield source)
        {
            if(field!=source || heights==null || source.exposedCuts.Count==0)return;
            exposedChunks.Clear();
            foreach(int cell in source.exposedCuts){
                int x=cell%field.Width,z=cell/field.Width;
                int chunk=(z/32)*field.ChunksPerSide+x/32;
                int index=chunk*1024+(z%32)*32+x%32;
                target[index]=field.FloorDepth(cell);
                shown[index]=new Vector2(target[index],0);
                exposedChunks.Add(chunk);
            }
            foreach(int chunk in exposedChunks){
                int offset=chunk*1024;
                heights.SetData(shown,offset,offset,1024);
                broadcastHeights?.SetData(shown,offset,offset,1024);
                RefreshChunkBounds(chunk);
            }
            displayRevision++;
        }

        public void UploadChunks(List<int> dirtyChunks)
		{
            displayRevision++;
			if (field == null || heights == null)
			{
				return;
			}
			if (uploadedGroundVersion != field.GroundVersion)
			{
				UploadGround();
			}
			if (allDirty)
			{
				for (int i = 0; i < chunkHasHay.Length; i++)
				{
					ReadChunk(i);
					int num = i * 1024;
					for (int j = 0; j < 1024; j++)
					{
						shown[num + j] = new Vector2(target[num + j], 0f);
					}
				}
				heights.SetData(shown); broadcastHeights?.SetData(shown);
				allDirty = false;
			}
			else
			{
				if (dirtyChunks == null)
				{
					return;
				}
				foreach (int dirtyChunk in dirtyChunks)
				{
					if ((uint)dirtyChunk < (uint)chunkHasHay.Length)
					{
						ReadChunk(dirtyChunk);
						if (!chunkMoving[dirtyChunk])
						{
							chunkMoving[dirtyChunk] = true;
							movingChunks.Add(dirtyChunk);
						}
					}
				}
			}
		}

		private void UploadGround()
		{
            displayRevision++;
			uploadedGroundVersion = field.GroundVersion;
			int num = 32;
			int chunksPerSide = field.ChunksPerSide;
			float[] array = new float[field.CellCount];
			for (int i = 0; i < chunkGroundLow.Length; i++)
			{
				int num2 = i % chunksPerSide * num;
				int num3 = i / chunksPerSide * num;
				int num4 = i * 1024;
				float num5 = float.MaxValue;
				float num6 = float.MinValue;
				for (int j = 0; j < num; j++)
				{
					for (int k = 0; k < num; k++)
					{
						float b = (array[num4 + j * num + k] = field.GroundAt(field.CellIndex(num2 + k, num3 + j)));
						num5 = Mathf.Min(num5, b);
						num6 = Mathf.Max(num6, b);
					}
				}
				chunkGroundLow[i] = num5;
				chunkGroundHigh[i] = num6;
			}
			groundHeights.SetData(array);
		}

		private void ReadChunk(int chunk)
		{
			field.CopyChunkHeights(chunk, target, chunk * 1024);
			RefreshChunkBounds(chunk);
		}

		private void RefreshChunkBounds(int chunk)
		{
			int num = chunk * 1024;
			int num2 = num + 1024;
			float[] array = target;
			Vector2[] array2 = shown;
			float num3 = 0f;
            int movingCount = 0;
            float fixedTop = 0f;
            for (int i = num; i < num2; i++)
			{
				float num4 = array[i];
				float x = array2[i].x;
                if (x != num4 || array2[i].y != 0f)
                    movingCellOffsets[num + movingCount++] = (ushort)(i - num);
                else if (x > fixedTop) fixedTop = x;
				if (x > num4)
				{
					num4 = x;
				}
				if (num4 > num3)
				{
					num3 = num4;
				}
			}
			movingCellCounts[chunk] = movingCount;
            settledCellTop[chunk] = fixedTop;
            chunkHasHay[chunk] = num3 > 0f;
			chunkTop[chunk] = num3;
		}

		private void OnEnable()
		{
			RenderPipelineManager.beginCameraRendering += DrawForCamera;
		}

		private void OnDisable()
		{
			visualMotion.Clear();
            RenderPipelineManager.beginCameraRendering -= DrawForCamera;
		}

		private float ChunkDistanceSqr(int chunk, Vector3 eye)
		{
			int chunksPerSide = field.ChunksPerSide;
			float num = 6.4f;
			float num2 = field.Origin.x + (float)(chunk % chunksPerSide) * num;
			float num3 = field.Origin.z + (float)(chunk / chunksPerSide) * num;
			float num4 = Mathf.Max(0f, Mathf.Max(num2 - eye.x, eye.x - (num2 + num)));
			float num5 = Mathf.Max(0f, Mathf.Max(num3 - eye.z, eye.z - (num3 + num)));
			return num4 * num4 + num5 * num5;
		}

		private void LateUpdate()
		{
			if (field == null || heights == null)
			{
				return;
			}
			if (allDirty)
			{
				UploadChunks(null);
				return;
			}
			if (uploadedGroundVersion != field.GroundVersion)
			{
				UploadGround();
			}
			Animate(Time.deltaTime);
		}

		private void Animate(float deltaTime)
		{
			if (movingChunks.Count == 0) visualMotion.Clear();
            if (movingChunks.Count == 0 || deltaTime <= 0f)
			{
				return;
			}
			float num = 1f - Mathf.Exp((0f - deltaTime) / 0.08f);
            var shot = global::RecoveryMeteorLasso.Active;
            bool sweeping = shot && shot.Sweeping(HaystackDirector.ActiveLocalDirector);
            PrepareAnimationViews();
            displayRevision++;
			float num2 = 1f - Mathf.Exp((0f - deltaTime) / 0.22f);
			float b = 0.25f * deltaTime;
			float num3 = Mathf.Exp((0f - deltaTime) / 0.4f);
			visualMotion.Begin(this);
            for (int num4 = movingChunks.Count - 1; num4 >= 0; num4--)
			{
				int num5 = movingChunks[num4];
				int num6 = num5 * 1024;
				if ((!sweeping && animationEyeKnown && ChunkDistanceSqr(num5, animationEye) > 1600f) || CanFinishHiddenAnimation(num5))
				{
					for (int i = num6; i < num6 + 1024; i++)
					{
						shown[i] = new Vector2(target[i], 0f);
					}
					heights.SetData(shown, num6, num6, 1024); broadcastHeights?.SetData(shown,num6,num6,1024);
					RefreshChunkBounds(num5);
					chunkMoving[num5] = false;
					movingChunks.RemoveAt(num4);
				}
				else
				{
					int survivors = 0;
                    float num7 = settledCellTop[num5];
                    bool nearPlayer = animationEyeKnown && ChunkDistanceSqr(num5, animationEye) < 16f;
                    int movingCount = movingCellCounts[num5];
                    for (int n = 0; n < movingCount; n++)
                    {
                        ushort offset = movingCellOffsets[num6 + n];
                        int j = num6 + offset;
                        // Smooth the falling surface even when the decorative motion
                        // budget is full. No particles or extra draw calls are needed.
                        if (sweeping && shown[j].x > target[j])
                        {
                            float height = Mathf.Lerp(shown[j].x, target[j], Mathf.Min(1f, deltaTime / .065f));
                            if (height - target[j] < .01f) height = target[j];
                            shown[j] = new Vector2(height, 0f);
                            if (height > target[j]) movingCellOffsets[num6 + survivors++] = offset;
                            else settledCellTop[num5] = Mathf.Max(settledCellTop[num5], height);
                            num7 = Mathf.Max(num7, height);
                            continue;
                        }
                        if (!visualMotion.Show(j, local: nearPlayer))
                        {
                            shown[j] = new Vector2(target[j], 0f);
                            settledCellTop[num5] = Mathf.Max(settledCellTop[num5], target[j]);
                            num7 = Mathf.Max(num7, target[j]);
                            continue;
                        }
						Vector2 vector = shown[j];
						float num8 = target[j] - vector.x;
						if (num8 != 0f)
						{
							float f = num8 * ((num8 < 0f) ? num : num2);
							f = Mathf.Sign(num8) * Mathf.Min(Mathf.Abs(num8), Mathf.Max(Mathf.Abs(f), b));
							vector.x += f;
							if (Mathf.Abs(target[j] - vector.x) < 0.0005f)
							{
								vector.x = target[j];
							}
						}
						vector.y = Mathf.Max(vector.y * num3, Mathf.Clamp01(Mathf.Abs(target[j] - vector.x) / 0.06f));
						if (vector.y < 0.02f)
						{
							vector.y = 0f;
						}
						if (vector.x != target[j] || vector.y > 0f)
                            movingCellOffsets[num6 + survivors++] = offset;
                        else if (vector.x > settledCellTop[num5]) settledCellTop[num5] = vector.x;
						shown[j] = vector;
						float num9 = ((target[j] > vector.x) ? target[j] : vector.x);
						if (num9 > num7)
						{
							num7 = num9;
						}
					}
					heights.SetData(shown, num6, num6, 1024); broadcastHeights?.SetData(shown,num6,num6,1024);
					chunkHasHay[num5] = num7 > 0f;
					chunkTop[num5] = num7;
					movingCellCounts[num5] = survivors;
                    if (survivors == 0)
					{
						chunkMoving[num5] = false;
						movingChunks.RemoveAt(num4);
					}
				}
			}
            visualMotion.End();
		}

        private void PrepareAnimationViews()
        {
            int count = Camera.allCamerasCount;
            if (activeCameras.Length < count) activeCameras = new Camera[count];
            count = Camera.GetAllCameras(activeCameras);
            animationViewCount = 0;
            for (int i = 0; i < count; i++) {
                var camera = activeCameras[i];
                if (!camera || !camera.isActiveAndEnabled || (camera.cullingMask & (1 << gameObject.layer)) == 0) continue;
                if (animationViews.Count <= animationViewCount) animationViews.Add(new Plane[6]);
                GeometryUtility.CalculateFrustumPlanes(camera, animationViews[animationViewCount++]);
            }
            if (interactionPlayers == null || Time.unscaledTime >= nextInteractionScan) {
                interactionPlayers = Object.FindObjectsByType<PhysicsPlayerController>(FindObjectsSortMode.None);
                nextInteractionScan = Time.unscaledTime + .25f;
            }
        }

        private bool CanFinishHiddenAnimation(int chunk)
        {
            // HeightOrZero is also used for interaction: never snap near a player.
            if (animationViewCount == 0 || interactionPlayers == null || interactionPlayers.Length == 0) return false;
            foreach (var player in interactionPlayers)
                if (player && ChunkDistanceSqr(chunk, player.transform.position) < 256f) return false;
            float size = 6.4f;
            var corner = field.Origin + new Vector3(chunk % field.ChunksPerSide * size,
                chunkGroundLow[chunk], chunk / field.ChunksPerSide * size);
            float top = chunkTop[chunk] + chunkGroundHigh[chunk] - chunkGroundLow[chunk];
            var bounds = new Bounds(corner + new Vector3(size * .5f, top * .5f, size * .5f),
                new Vector3(size + 2f, top + 2f, size + 2f));
            for (int i = 0; i < animationViewCount; i++)
                if (GeometryUtility.TestPlanesAABB(animationViews[i], bounds)) return false;
            // Queries use shown heights too. Only discard the purely visual motion tail;
            // do not accelerate a hidden height transition and change gift sampling.
            int start = chunk * 1024;
            for (int i = start; i < start + 1024; i++)
                if (shown[i].x != target[i]) return false;
            return true;
        }

		private void DrawForCamera(ScriptableRenderContext context, Camera camera)
		{
			if (field == null || heights == null || camera == null || (camera.cullingMask & (1 << gameObject.layer)) == 0 || (camera.cameraType != CameraType.Game && camera.cameraType != CameraType.SceneView))
			{
				return;
			}
			if (allDirty)
			{
				UploadChunks(null);
			}
			if (!EnsureMaterials())
			{
				return;
			}
			if(FarmBroadcastView.LocalView)FarmBroadcastView.LocalView.PrepareHayCamera(context,camera);
            cameraHeights=SelectCameraHeights(camera);
            Vector4 fade = new Vector4(12f, 18f, 32f, 40f);
            Vector3 position = camera.transform.position;
            if (camera.cameraType == CameraType.Game)
			{
				animationEye = position;
				animationEyeKnown = true;
			}
			GeometryUtility.CalculateFrustumPlanes(camera, frustum);
			surfaceList.Clear();
            float lowestGround = float.PositiveInfinity, highestHay = float.NegativeInfinity;
			nearList.Clear();
			midList.Clear();
			farList.Clear();
			int chunksPerSide = field.ChunksPerSide;
			float num = 6.4f;
			for (int i = 0; i < chunkHasHay.Length; i++)
			{
				if (!chunkHasHay[i] && !NeighbourHasHay(i, chunksPerSide))
				{
					continue;
				}
				surfaceList.Add((uint)i);
                lowestGround = Mathf.Min(lowestGround, chunkGroundLow[i]);
                highestHay = Mathf.Max(highestHay, chunkGroundHigh[i] + chunkTop[i]);
				if (chunkHasHay[i])
				{
					Vector3 vector = field.Origin + new Vector3((float)(i % chunksPerSide) * num, chunkGroundLow[i], (float)(i / chunksPerSide) * num);
					float num2 = chunkTop[i] + chunkGroundHigh[i] - chunkGroundLow[i];
					Bounds bounds = new Bounds(vector + new Vector3(num * 0.5f, num2 * 0.5f, num * 0.5f), new Vector3(num + 0.7f, num2 + 0.7f, num + 0.7f));
					if (GeometryUtility.TestPlanesAABB(frustum, bounds))
					{
						float distanceSquared = bounds.SqrDistance(position);
                        if (distanceSquared < fade.y * fade.y) nearList.Add((uint)i);
                        else if (distanceSquared < fade.w * fade.w) midList.Add((uint)i);
                        else farList.Add((uint)i);
					}
				}
			}
			if (surfaceList.Count != 0)
			{
                // Camera culling must include raised terrain, animated piles and projecting straw tips.
                float margin = Mathf.Max(1f, Mathf.Abs(PhysicsHayStraws.StrawParameters(strandScale, seed).y) + .35f);
                float span = field.Width * .2f + 2f * margin;
                Bounds bounds2 = new Bounds(field.Center + Vector3.up * ((lowestGround + highestHay) * .5f),
                    new Vector3(span, highestHay - lowestGround + 2f * margin, span));
                Draw(camera, surfaceMaterial, surfaceChunks, surfaceList, 0, ShadowCastingMode.On, bounds2, fade);
                Draw(camera, nearStrawMaterial, nearChunks, nearList, NearStrawsPerCell, ShadowCastingMode.Off, bounds2, fade);
                Draw(camera, midStrawMaterial, midChunks, midList, MidStrawsPerCell, ShadowCastingMode.Off, bounds2, fade);
                Draw(camera, farStrawMaterial, farChunks, farList, FarStrawsPerCell, ShadowCastingMode.Off, bounds2, fade);
			}
		}

		private bool NeighbourHasHay(int chunk, int chunks)
		{
			int num = chunk % chunks;
			int num2 = chunk / chunks;
			for (int i = 0; i <= 1; i++)
			{
				for (int j = 0; j <= 1; j++)
				{
					int num3 = num + j;
					int num4 = num2 + i;
					if ((j != 0 || i != 0) && num3 < chunks && num4 < chunks && chunkHasHay[num4 * chunks + num3])
					{
						return true;
					}
				}
			}
			return false;
		}

		private void Draw(Camera camera, Material material, GraphicsBuffer chunkList, List<uint> chunks, int strawsPerCell, ShadowCastingMode shadows, Bounds bounds, Vector4 fade)
        {
            if (chunks.Count == 0) return;
            chunkList.SetData(chunks);
            int vertices = ChunkCellCount * VerticesPerStraw * Mathf.Max(1, strawsPerCell);
			if (properties == null)
			{
				properties = new MaterialPropertyBlock();
			}
			properties.Clear();
			// The player shader reads these URP globals from its per-draw buffer.
            var sun = RenderSettings.sun;
            bool menuHay = gameObject.scene.name == MenuPhysicsHeap.MenuSceneName;
            if (sun && (menuHay || gameObject.scene.name == "NeedleInAHaystack"))
            {
                Vector3 direction = -sun.transform.forward;
                properties.SetVector("_MainLightPosition", new Vector4(direction.x, direction.y, direction.z, 0f));
                Color light = sun.color.linear * sun.intensity;
                properties.SetVector("_MainLightColor", new Vector4(light.r, light.g, light.b, 1f));
            }
            properties.SetBuffer(HeightsId, cameraHeights);
			properties.SetBuffer(GroundId, groundHeights);
			properties.SetBuffer(ChunksId, chunkList);
			properties.SetVector(OriginId, new Vector4(field.Origin.x, field.Origin.y, field.Origin.z, 0.2f));
			properties.SetVector(GridId, new Vector4(field.Width, field.ChunksPerSide, strawsPerCell, colourHeight));
			properties.SetVector(StrawId, PhysicsHayStraws.StrawParameters(strandScale, seed));
			properties.SetVector(LodId, fade);
			float firelight=0f;
            foreach(var fire in RecoveryHarvestGift.Burning)
                if(fire && fire.Pile && fire.Pile.PhysicsHay==field)
                    firelight=Mathf.Max(firelight,.065f*fire.Firelight);
            properties.SetColor(BaseColorId, baseColor + new Color(1.85f,.77f,.13f,0)*firelight);
			properties.SetColor(TipColorId, tipColor + new Color(2.25f,1.28f,.30f,0)*firelight);
			properties.SetColor(DarkColorId, darkColor + new Color(.98f,.36f,.055f,0)*firelight);
			properties.SetFloat(NeedlesId, NeedleStackLook.Active ? 1f : 0f);
			if(RecoverySling.TunnelVisible && !menuHay){
                // Copy the already converted shader values without another colour-space conversion.
                // Use the same interpolated surface as the pile, including during settlement.
                Shader.SetGlobalBuffer("_BoreHeights",cameraHeights);
                Shader.SetGlobalBuffer("_BoreGround",groundHeights);
                Shader.SetGlobalVector("_BoreOrigin",properties.GetVector(OriginId));
                Shader.SetGlobalVector("_BoreGrid",properties.GetVector(GridId));
                Shader.SetGlobalFloat("_TunnelColourHeight",colourHeight);
                Shader.SetGlobalVector("_TunnelStraw",properties.GetVector(StrawId));
                Shader.SetGlobalVector("_TunnelBase",properties.GetVector(BaseColorId));
                Shader.SetGlobalVector("_TunnelTip",properties.GetVector(TipColorId));
                Shader.SetGlobalVector("_TunnelDark",properties.GetVector(DarkColorId));
            }
            if((RecoverySling.GateVisible || RecoverySling.TunnelVisible) && !menuHay){if(!boreSurface){var sh=Resources.Load<Shader>("physicshay");boreSurface=new Material(sh);boreStraws=new Material(sh);boreStraws.EnableKeyword("_PHYS_HAY_STRAWS");}material=strawsPerCell==0?boreSurface:boreStraws;} RenderParams renderParams = new RenderParams(material);
			renderParams.worldBounds = bounds;
			renderParams.camera = camera;
			renderParams.matProps = properties;
            if (menuHay || (gameObject.scene.name == "NeedleInAHaystack" && !(CampaignProgressService.Instance?.ActiveDayNightCycle ?? true)))
            {
                renderParams.lightProbeUsage = LightProbeUsage.CustomProvided;
                properties.CopySHCoefficientArraysFrom(farmDaylightProbe);
            }
			renderParams.shadowCastingMode = shadows;
			renderParams.receiveShadows = false;
			renderParams.layer = base.gameObject.layer;
			RenderParams rparams = renderParams;
			Graphics.RenderPrimitives(in rparams, MeshTopology.Triangles, vertices, chunks.Count);

			// Back the bundled surface with the live heightfield at altitude.
            // Reuse camera-specific heights so excavated cells and camera openings stay clear.
            if (strawsPerCell == 0 && aerialSurface && camera.transform.position.y > field.Origin.y + 6f)
            {
                var underlay = rparams;
                underlay.material = aerialSurface;
                underlay.shadowCastingMode = ShadowCastingMode.Off;
                var origin = field.Origin;
                properties.SetVector(OriginId, new Vector4(origin.x, origin.y - .015f, origin.z, .2f));
                Graphics.RenderPrimitives(in underlay, MeshTopology.Triangles, vertices, chunks.Count);
                properties.SetVector(OriginId, new Vector4(origin.x, origin.y, origin.z, .2f));
            }

            var letters = GetComponent<RecoveryHayLetterDraw>();
			if (!letters && RecoveryEngravingMark.Active.Count > 0) letters = gameObject.AddComponent<RecoveryHayLetterDraw>();
			if (letters) letters.Draw(field, camera, material, properties, chunkList, strawsPerCell,
				chunks, bounds);
		}

		private static AssetBundle playerHayBundle;
        // Packed probe coefficients of the original clear-day farm, captured at the hay draw.
        private static readonly SphericalHarmonicsL2[] farmDaylightProbe = CreateFarmDaylightProbe();

        private static SphericalHarmonicsL2[] CreateFarmDaylightProbe()
        {
            var probe = new SphericalHarmonicsL2();
            Vector3 constant = new Vector3(.18744305f, .31031269f, .49200642f);
            Vector3 vertical = new Vector3(.0013486184f, .04334484f, .14495502f);
            Vector3 quadratic = new Vector3(.031320751f, .035740089f, .026100185f);
            Vector3 horizontal = new Vector3(.031320773f, .035740115f, .026100203f);
            for (int channel = 0; channel < 3; channel++)
            {
                probe[channel, 6] = quadratic[channel] / 3f;
                probe[channel, 0] = constant[channel] + probe[channel, 6];
                probe[channel, 1] = vertical[channel];
                probe[channel, 8] = horizontal[channel];
            }
            return new[] { probe };
        }

        private static Shader playerHayShader;
        private static bool checkedPlayerHay;
        private static Shader ResolveHayShader()
        {
            if (!checkedPlayerHay)
            {
                checkedPlayerHay = true;
                string path = System.IO.Path.Combine(Application.streamingAssetsPath, "physics-hay-player");
                if (System.IO.File.Exists(path)) playerHayBundle = AssetBundle.LoadFromFile(path);
                if (playerHayBundle) playerHayShader = System.Array.Find(playerHayBundle.LoadAllAssets<Shader>(), s => s.name == "Needle in a Haystack/Physics Hay");
            }
            return playerHayShader && playerHayShader.isSupported ? playerHayShader : Shader.Find("Needle in a Haystack/Physics Hay");
        }

        private bool EnsureMaterials()
		{
			if (surfaceMaterial != null)
			{
				return true;
			}
			Shader shader = ResolveHayShader();
			if (shader == null || !shader.isSupported || !SystemInfo.supportsComputeShaders)
			{
				return false;
			}
			var solid = Resources.Load<Shader>("physicshay");
            if (solid && solid.isSupported && solid != shader)
                aerialSurface = new Material(solid) { hideFlags = HideFlags.HideAndDontSave };
            surfaceMaterial = new Material(shader)
			{
				name = "Physics Hay Surface",
				hideFlags = HideFlags.HideAndDontSave
			};
			nearStrawMaterial = new Material(shader)
			{
				name = "Physics Hay Straws",
				hideFlags = HideFlags.HideAndDontSave
			};
			nearStrawMaterial.EnableKeyword("_PHYS_HAY_STRAWS");
			midStrawMaterial = new Material(nearStrawMaterial)
			{
				name = "Physics Hay Mid Straws",
				hideFlags = HideFlags.HideAndDontSave
			};
			farStrawMaterial = new Material(nearStrawMaterial)
			{
				name = "Physics Hay Far Straws",
				hideFlags = HideFlags.HideAndDontSave
			};
			Material[] array = new Material[3] { nearStrawMaterial, midStrawMaterial, farStrawMaterial };
			foreach (Material obj in array)
			{
				obj.SetShaderPassEnabled("DepthNormals", enabled: false);
				obj.SetShaderPassEnabled("DepthOnly", enabled: false);
			}
			return true;
		}

		private void Release()
		{
            visualMotion.Clear();
            windowCached = false; cachedRevision = -1;
			broadcastHeights?.Dispose(); broadcastHeights=null; clippedChunks.Clear();
            heights?.Dispose();
			heights = null;
			groundHeights?.Dispose();
			groundHeights = null;
			surfaceChunks?.Dispose();
			surfaceChunks = null;
			nearChunks?.Dispose();
			nearChunks = null;
			midChunks?.Dispose();
			midChunks = null;
			farChunks?.Dispose();
			farChunks = null;
			movingChunks.Clear();
			field = null;
		}

		private void OnDestroy()
		{
			Release();
			if (surfaceMaterial != null)
			{
				Object.Destroy(surfaceMaterial);if(boreSurface)Object.Destroy(boreSurface);if(boreStraws)Object.Destroy(boreStraws);
                if (aerialSurface) Object.Destroy(aerialSurface);
			}
			if (nearStrawMaterial != null)
			{
				Object.Destroy(nearStrawMaterial);
			}
			if (midStrawMaterial != null)
			{
				Object.Destroy(midStrawMaterial);
			}
			if (farStrawMaterial != null)
			{
				Object.Destroy(farStrawMaterial);
			}
		}
	}
}


