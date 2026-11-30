using System;
using System.IO;
using NeedleInAHaystack;
using NeedleInAHaystack.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;

internal sealed class RecoveryHayCourier : MonoBehaviour
{
	private sealed class Model
	{
		internal readonly Vector3[] Pivots = new Vector3[5];

		internal (int Part, Mesh Mesh, Material Material)[] Batches;
	}

	internal RecoveryViewerGifts.Sender GiftSender;

	internal const string GiftName = "HayCourier";

	internal const float DeliveryTime = 5f;
	private const int HayPerDelivery = 6000;

	private const float RunTime = 4.4f;

	private const int HayPerBundle = 120;

	private static readonly System.Collections.Generic.HashSet<RecoveryHayCourier> activeCouriers = new System.Collections.Generic.HashSet<RecoveryHayCourier>();
	internal static int ActiveCount => activeCouriers.Count;
	internal static bool HasActiveCouriers => activeCouriers.Count > 0;

	private static PhysicsPlayerController strikingPlayer;

	private static HandSide strikingHand;

	private static float strikeStart;

	private AudioClip hitClip;

	private Vector3 hitOrigin;

	private Vector3 knockback;

	private Vector3 bundleOrigin;

	private const int RigParts = 5;

	private static Model[] models;

	private static int nextModel;

	private readonly Transform[] limbs = new Transform[5];

	private Transform body;

	

	private AudioClip whistle;

	private Vector3 tossOrigin;

	private Material strawMaterial;

	private Transform bundle;

	private HaystackDirector pile;

	private Vector3 start;

	private Vector3 end;

	private Vector3 landing;

	private float age;

	private bool down;

	private bool delivered;

	private float arrivesAt;

	private float tossedAt;

	private Vector3 Landing => landing;

	internal int ModelIndex { get; private set; }

	internal bool IsDelivering => !down && !delivered;
	internal bool CanBeStruck => !down && !canopy && Time.unscaledTime >= arrivesAt;

	internal float RunSwing => Quaternion.Angle(limbs[1].localRotation, Quaternion.identity);

	internal static float StrikePose(PhysicsPlayerController player, HandSide hand)
	{
		if (player != strikingPlayer || hand != strikingHand)
		{
			return 0f;
		}
		float num = Time.unscaledTime - strikeStart;
		if (num < 0.055f)
		{
			return Mathf.Lerp(0.35f, 1f, num / 0.055f);
		}
		if (num < 0.1f)
		{
			return 1f;
		}
		return 1f - Mathf.SmoothStep(0f, 1f, (num - 0.1f) / 0.19f);
	}

	internal static RecoveryHayCourier Spawn(PhysicsPlayerController player, HaystackDirector pile, bool parachute = false)
	{
		if (!pile.TryGetNearestHayPileServer(player.transform.position, out var center, out var radius))
		{
			Debug.LogWarning("[HayCourier] The current pile is not ready for delivery");
			return null;
		}
		Vector3 vector, vector2;
		if (!TryFindApproach(player.transform.position, center, radius, parachute, out vector, out vector2))
		{
			Debug.LogWarning($"[HayCourier] No walkable approach around pile {center} (radius {radius:F1}); player {player.transform.position}");
			return null;
		}
		if (!LoadModels())
		{
			return null;
		}
		RecoveryHayCourier recoveryHayCourier = new GameObject("Hay Courier").AddComponent<RecoveryHayCourier>();
		SceneManager.MoveGameObjectToScene(recoveryHayCourier.gameObject, pile.gameObject.scene);
		recoveryHayCourier.pile = pile;
		recoveryHayCourier.start = vector;
		recoveryHayCourier.end = vector2;
		recoveryHayCourier.landing = center + Vector3.ProjectOnPlane(vector2 - center, Vector3.up).normalized * (radius - 1.05f);
		recoveryHayCourier.landing.y = vector2.y;
		recoveryHayCourier.transform.SetPositionAndRotation(vector, Quaternion.LookRotation(Vector3.ProjectOnPlane(vector2 - vector, Vector3.up)));
		recoveryHayCourier.ModelIndex = nextModel;
		recoveryHayCourier.Build(models[nextModel]);
		nextModel = (nextModel + 1) % models.Length;
		if (parachute) recoveryHayCourier.BeginDescent();
        else RecoveryGiftSpawnSmoke.Play(recoveryHayCourier.transform, 1f);
		recoveryHayCourier.arrivesAt = Time.unscaledTime + 0.16f;
		recoveryHayCourier.PlayWhistle();
		if (player.IsOwner)
			player.GetComponent<FarmBroadcastView>()?.FrameCourierArrival(recoveryHayCourier.transform);
		Debug.Log($"[HayCourier] Spawned model {recoveryHayCourier.ModelIndex + 1} parachute={parachute} at {vector}; pile approach {vector2}; player {player.transform.position}");
		return recoveryHayCourier;
	}

	private const float RouteClearance = 1.8f;
	private static int nextSpawnSector;

	private static bool TryFindApproach(Vector3 player, Vector3 center, float radius, bool parachute, out Vector3 start, out Vector3 end)
	{
		const int sectors = 32;
		for (int ring = 0; ring < 3; ring++)
		{
			float distance = (parachute ? 4f : 10f) + ring * 3f;
			for (int i = 0; i < sectors; i++)
			{
				int sector = (nextSpawnSector + i) % sectors;
				float angle = sector * (2f * Mathf.PI / sectors);
				start = player + new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * distance;
				Vector3 radial = Vector3.ProjectOnPlane(start - center, Vector3.up);
				if (radial.sqrMagnitude < 0.01f) continue;
				end = center + radial.normalized * (radius + 0.35f);
				Vector2 from = new Vector2(start.x, start.z);
				Vector2 to = new Vector2(end.x, end.z);
				if ((from - to).sqrMagnitude < 1f || !RouteIsFree(from, to)) continue;

				FollowTerrain(ref start);
				FollowTerrain(ref end);
				nextSpawnSector = (sector + 9) % sectors;
				return true;
			}
		}
		start = end = default;
		return false;
	}

	private static bool RouteIsFree(Vector2 from, Vector2 to)
	{
		foreach (var courier in activeCouriers)
		{
			Vector2 a = new Vector2(courier.start.x, courier.start.z);
			Vector2 b = new Vector2(courier.end.x, courier.end.z);
			// Crossing segments have zero clearance even if all four endpoints are far apart.
			if (Side(to - from, a - from) * Side(to - from, b - from) < 0f &&
				Side(b - a, from - a) * Side(b - a, to - a) < 0f) return false;
			if (TooClose(from, a, b) || TooClose(to, a, b) ||
				TooClose(a, from, to) || TooClose(b, from, to)) return false;
		}
		return true;
	}

	private static float Side(Vector2 direction, Vector2 offset)
	{
		return direction.x * offset.y - direction.y * offset.x;
	}

	private static bool TooClose(Vector2 point, Vector2 a, Vector2 b)
	{
		Vector2 segment = b - a;
		float t = Mathf.Clamp01(Vector2.Dot(point - a, segment) / Mathf.Max(0.0001f, segment.sqrMagnitude));
		return (point - (a + t * segment)).sqrMagnitude < RouteClearance * RouteClearance;
	}

	private static void FollowTerrain(ref Vector3 point)
	{
		if (TerrainSandService.TryGetTerrainHeight(point, out var height))
			point.y = height + 0.02f;
	}

	private static bool LoadModels()
	{
		if (models != null)
		{
			return true;
		}
		string text = Path.Combine(Application.streamingAssetsPath, "hay-couriers.mesh");
		if (!File.Exists(text))
		{
			Debug.LogError("[HayCourier] Model payload missing: " + text);
			return false;
		}
		using BinaryReader binaryReader = new BinaryReader(File.OpenRead(text));
		Model[] array = new Model[binaryReader.ReadInt32()];
		Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
		for (int i = 0; i < array.Length; i++)
		{
			Model model = new Model();
			for (int j = 0; j < 5; j++)
			{
				model.Pivots[j] = ReadPoint(binaryReader);
			}
			model.Batches = new(int, Mesh, Material)[binaryReader.ReadInt32()];
			for (int k = 0; k < model.Batches.Length; k++)
			{
				int item = binaryReader.ReadInt32();
				Color color = new Color(binaryReader.ReadSingle(), binaryReader.ReadSingle(), binaryReader.ReadSingle());
				int num = binaryReader.ReadInt32();
				Vector3[] array2 = new Vector3[num];
				int[] array3 = new int[num];
				for (int l = 0; l < num; l++)
				{
					array2[l] = ReadPoint(binaryReader);
					array3[l] = l;
				}
				Mesh mesh = new Mesh
				{
					name = "Hay Courier",
					vertices = array2,
					triangles = array3
				};
				mesh.RecalculateNormals();
				Material material = new Material(shader);
				material.SetColor("_BaseColor", RecoveryWinterPalette.Saturate(color.gamma, 1.35f));
				model.Batches[k] = (Part: item, Mesh: mesh, Material: material);
			}
			array[i] = model;
		}
		models = array;
		return true;
	}

	private static Vector3 ReadPoint(BinaryReader reader)
	{
		return new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
	}

	internal Transform HeadAnchor { get; private set; }

	private void Build(Model model)
	{
		body = new GameObject($"Straw courier {ModelIndex + 1}").transform;
		body.SetParent(base.transform, worldPositionStays: false);
		limbs[0] = body;
		for (int i = 1; i < 5; i++)
		{
			Transform transform = new GameObject((i < 3) ? "Shoulder" : "Hip").transform;
			transform.SetParent(body, worldPositionStays: false);
			transform.localPosition = model.Pivots[i];
			limbs[i] = transform;
		}
		(int, Mesh, Material)[] batches = model.Batches;
		for (int j = 0; j < batches.Length; j++)
		{
			(int, Mesh, Material) tuple = batches[j];
			GameObject gameObject = new GameObject("Straw courier mesh");
			gameObject.transform.SetParent(limbs[tuple.Item1], worldPositionStays: false);
			gameObject.AddComponent<MeshFilter>().sharedMesh = tuple.Item2;
			gameObject.AddComponent<MeshRenderer>().sharedMaterial = tuple.Item3;
		}
		float top = 0f;
        foreach (var batch in batches)
            if (batch.Item1 == 0) top = Mathf.Max(top, batch.Item2.bounds.max.y);
        HeadAnchor = new GameObject("Courier nameplate").transform;
        HeadAnchor.SetParent(body, false);
        HeadAnchor.localPosition = Vector3.up * (top + .10f);
        CapsuleCollider capsuleCollider = base.gameObject.AddComponent<CapsuleCollider>();
		capsuleCollider.center = Vector3.up * 0.77f;
		capsuleCollider.height = 1.54f;
		capsuleCollider.radius = 0.4f;
		capsuleCollider.isTrigger = true;
		strawMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        strawMaterial.color = new Color(.87f,.62f,.23f);
        bundle = new GameObject("Bound hay bale").transform;
        bundle.SetParent(body,false);
        bundle.localPosition = new Vector3(0f,.82f,.42f);
        for (int part=0;part<11;part++)
        {
            bool rope=part>=9;
            var piece=GameObject.CreatePrimitive(PrimitiveType.Cube);
            piece.name=rope ? "Twine binding" : "Pressed straw";
            Destroy(piece.GetComponent<Collider>());
            piece.transform.SetParent(bundle,false);
            piece.transform.localPosition=rope ? Vector3.right*(part==9 ? -.32f : .32f)
                : new Vector3(0,(part/3-1)*.205f,(part%3-1)*.235f);
            piece.transform.localScale=rope ? new Vector3(.058f,.64f,.73f)
                : new Vector3(1.15f+.035f*Mathf.Sin(part*3f),.215f,.245f);
            var finish=piece.GetComponent<Renderer>();
            finish.sharedMaterial=strawMaterial;
            var tint=new MaterialPropertyBlock();
            tint.SetColor("_BaseColor",rope ? new Color(.28f,.15f,.05f)
                : Color.Lerp(new Color(.74f,.48f,.15f),new Color(.98f,.78f,.38f),(part*7%9)/8f));
            finish.SetPropertyBlock(tint);
        }
        Bounds bounds = new Bounds(bundle.position, Vector3.zero);
		Renderer[] componentsInChildren = bundle.GetComponentsInChildren<Renderer>();
		foreach (Renderer renderer in componentsInChildren)
		{
			bounds.Encapsulate(renderer.bounds);
		}
		bundle.localScale *= 1.02f * Mathf.Pow(2f, 1f / 3f) / Mathf.Max(0.01f, Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z));
	}

	private void PlayWhistle()
	{
		if (RecoveryArt.Ready)
		{
			RecoveryGiftSound.Play("courier-whistle", base.transform.position, base.transform);
			return;
		}
		float[] array = new float[4410];
		for (int i = 0; i < array.Length; i++)
		{
			float num = (float)i / 22050f;
			float num2 = Mathf.Sin(MathF.PI * (float)i / (float)array.Length);
			array[i] = Mathf.Sin(MathF.PI * 2f * (820f * num + 740f * num * num)) * num2 * 0.22f;
		}
		whistle = AudioClip.Create("Courier whistle", array.Length, 1, 22050, stream: false);
		whistle.SetData(array, 0);
		AudioSource audioSource = base.gameObject.AddComponent<AudioSource>();
		audioSource.spatialBlend = 1f;
		audioSource.minDistance = 5f;
		RecoveryLiveGiftAudioCheck.Observe(whistle, whistle);
		audioSource.PlayOneShot(whistle);
	}

	internal static bool TryHit(PhysicsPlayerController player, HandSide hand)
	{
		if (activeCouriers.Count == 0 || !player || !player.AcceptGameplayInput || !player.ViewCamera || !HaystackDirector.ActiveLocalDirector || !HaystackDirector.ActiveLocalDirector.IsServer)
		{
			return false;
		}
		Transform transform = player.ViewCamera.transform;
		RecoveryHayCourier recoveryHayCourier = null;
		Vector3 vector = default(Vector3);
		Vector3 vector2 = player.transform.position + Vector3.up;
		float num = Vector3.Distance(transform.position, vector2) + 3.4f;
		Physics.SyncTransforms();
		RaycastHit[] array = Physics.SphereCastAll(transform.position, 0.18f, transform.forward, num, -1, QueryTriggerInteraction.Collide);
		for (int i = 0; i < array.Length; i++)
		{
			RaycastHit raycastHit = array[i];
			if (!(raycastHit.distance >= num) && !raycastHit.transform.IsChildOf(player.transform) && !raycastHit.transform.IsChildOf(transform))
			{
				RecoveryHayCourier component = raycastHit.collider.GetComponent<RecoveryHayCourier>();
				if (!raycastHit.collider.isTrigger || ((bool)component && !(Time.unscaledTime < component.arrivesAt)))
				{
					num = raycastHit.distance;
					recoveryHayCourier = component;
					vector = raycastHit.point;
				}
			}
		}
		if (!recoveryHayCourier || recoveryHayCourier.down || Vector3.Distance(vector2, vector) > 3.4f)
		{
			return false;
		}
		strikingPlayer = player;
		strikingHand = hand;
		strikeStart = Time.unscaledTime;
		recoveryHayCourier.KnockDown(transform.forward, vector);
		Debug.Log("[HayCourier] Intercepted with " + hand);
		return true;
	}

	private void KnockDown(Vector3 direction, Vector3 contact)
	{
		down = true;
		age = 0f;
		GetComponent<Collider>().enabled = false;
		hitOrigin = base.transform.position;
		knockback = Vector3.ProjectOnPlane(direction, Vector3.up).normalized;
		if (knockback.sqrMagnitude < 0.01f)
		{
			knockback = -base.transform.forward;
		}
		if (!delivered && (bool)bundle)
		{
			bundle.SetParent(null, worldPositionStays: true);
			bundleOrigin = bundle.position;
		}
		body.localPosition = Vector3.zero;
		base.transform.rotation = Quaternion.LookRotation(-knockback);
		GameplayCameraShake.Impulse(contact, 4f, 0.36f, 0.16f);
		RecoveryHarvestGift.SpawnEffect("Impact", contact, Quaternion.identity, 0.55f, 1f);
		PlayHitSound();
		if (Physics.SphereCast(hitOrigin + Vector3.up * 0.42f, 0.2f, knockback, out var hitInfo, 0.75f, -1, QueryTriggerInteraction.Ignore))
		{
			knockback *= Mathf.Max(0f, hitInfo.distance - 0.06f) / 0.75f;
		}
	}

	private void PlayHitSound()
	{
		if (RecoveryArt.Ready)
		{
			RecoveryGiftSound.Play("courier-impact", base.transform.position, null, 0.82f);
			return;
		}
		float[] array = new float[4851];
		System.Random random = new System.Random(719);
		for (int i = 0; i < array.Length; i++)
		{
			float num = (float)i / 22050f;
			float num2 = Mathf.Sin(MathF.PI * 2f * (145f * num - 280f * num * num)) * Mathf.Exp(-25f * num);
			float num3 = (float)(random.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-95f * num);
			array[i] = Mathf.Min(1f, num * 1400f) * (0.72f * num2 + 0.3f * num3);
		}
		hitClip = AudioClip.Create("Courier impact", array.Length, 1, 22050, stream: false);
		hitClip.SetData(array, 0);
		AudioSource audioSource = GetComponent<AudioSource>();
		if (!audioSource)
		{
			audioSource = base.gameObject.AddComponent<AudioSource>();
		}
		RecoveryLiveGiftAudioCheck.Observe(hitClip, hitClip);
		audioSource.PlayOneShot(hitClip);
	}

	private Transform canopy;
    private float dropHeight;
    private bool arrivedByAir;
    private void BeginDescent()
    {
        arrivedByAir = true;
        start.y = Mathf.Max(start.y,pile.GiftHaySurfaceY(start));
        dropHeight = Mathf.Max(7f, pile.GiftHaySurfaceY(start) - start.y + 5f);
        transform.position = start + Vector3.up * dropHeight;
        canopy = CreateCanopy(transform);
    }

    private static Material parachuteMaterial;
    internal static Transform CreateCanopy(Transform actor)
    {
        var canopy = GameObject.CreatePrimitive(PrimitiveType.Sphere).transform;
        UnityEngine.Object.Destroy(canopy.GetComponent<Collider>());
        canopy.SetParent(actor,false);
        canopy.localPosition = Vector3.up * 3f;
        canopy.localScale = new Vector3(3.2f,.85f,3.2f);
        if (!parachuteMaterial) parachuteMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        canopy.GetComponent<Renderer>().sharedMaterial=parachuteMaterial;
        var cloth = new MaterialPropertyBlock();
        cloth.SetColor("_Color",new Color(.86f,.53f,.18f));
        cloth.SetColor("_BaseColor",new Color(.86f,.53f,.18f));
        canopy.GetComponent<Renderer>().SetPropertyBlock(cloth);
        for(int i=0;i<4;i++)
        {
            var top = new Vector3(i%2==0?-.96f:.96f,2.9f,i<2?-.85f:.85f);
            var bottom = new Vector3(top.x*.28f,1f,top.z*.2f);
            var cord = GameObject.CreatePrimitive(PrimitiveType.Cylinder).transform;
            UnityEngine.Object.Destroy(cord.GetComponent<Collider>());
            cord.GetComponent<Renderer>().sharedMaterial=parachuteMaterial;
            cord.SetParent(actor,false);
            cord.localPosition=(top+bottom)*.5f;
            cord.localRotation=Quaternion.FromToRotation(Vector3.up,top-bottom);
            cord.localScale=new Vector3(.032f,(top-bottom).magnitude*.5f,.032f);
            cord.SetParent(canopy,true);
        }
        return canopy;
    }

    private void Update()
	{
		if (!pile || pile != HaystackDirector.ActiveLocalDirector || !pile.TryGetNearestHayPileServer(end, out var _, out var _))
		{
			UnityEngine.Object.Destroy(base.gameObject);
		}
		else
		{
			if (Time.unscaledTime < arrivesAt)
			{
				return;
			}
			if(canopy)
            {
                float fraction = Mathf.Clamp01((Time.unscaledTime-arrivesAt)/1.8f);
                transform.position = start + Vector3.up * (dropHeight * (1f-fraction));
                if(fraction < 1f) return;
                Destroy(canopy.gameObject);
                canopy = null;
            }
            age += Time.deltaTime;
			if (delivered && (bool)bundle)
			{
				float num = Mathf.Clamp01((Time.time - tossedAt) / 0.38f);
				Vector3 vector = Landing;
				vector.y = pile.ClearingSurface(vector);
				bundle.position = Vector3.Lerp(tossOrigin, vector, num) + Vector3.up * (Mathf.Sin(num * MathF.PI) * 0.65f);
				bundle.Rotate(Vector3.right, 360f * Time.deltaTime);
				if (num >= 1f)
				{
					UnityEngine.Object.Destroy(bundle.gameObject);
				}
			}
			if (down)
			{
				float num2 = Mathf.Clamp01(age / 0.28f);
				float num3 = 1f - Mathf.Pow(1f - num2, 3f);
				Vector3 point = hitOrigin + knockback * (0.75f * num3);
				FollowTerrain(ref point);
				base.transform.position = point + Vector3.up * (0.14f * Mathf.Sin(num2 * MathF.PI));
				body.localRotation = Quaternion.Euler(-90f * num3, 0f, 12f * Mathf.Sin(num2 * MathF.PI));
				if (!delivered && (bool)bundle)
				{
					ScatterBundle(point);
				}
				if (age >= 1.8f)
				{
					Depart();
				}
				return;
			}
			if (age >= 5f && !delivered)
			{
				delivered = true;
				tossedAt = Time.time;
				int num4 = pile.AddCourierHayServer(Landing, HayPerDelivery);
				if (GiftSender != null)
				{
					GiftSender.Added += num4;
				}
				if (num4 > 0)
				{
					RecoveryHayCountHud.RecordCourierDelivery(pile, num4);
					RecoveryGiftSound.Play("airdrop-land", base.transform.position, null, 0.46f);
				}
				Debug.Log("[HayCourier] Delivered hay: " + num4);
				tossOrigin = bundle.position;
				bundle.SetParent(null, worldPositionStays: true);
				base.transform.rotation = Quaternion.LookRotation(start - end);
			}
			float num5 = (delivered ? (1f - (age - 5f) / 4.4f) : (age / 4.4f));
			Vector3 point2 = Vector3.Lerp(start, end, num5);
			FollowTerrain(ref point2);
			if (arrivedByAir) point2.y = Mathf.Max(point2.y,pile.GiftHaySurfaceY(point2));
			base.transform.position = point2;
			float num6 = ((!delivered && age >= 4.4f) ? 0f : (Mathf.Sin(age * 24f) * 38f));
			limbs[1].localRotation = Quaternion.Euler(delivered ? (0f-num6)*.63f : -40f-num6*.09f, 0f, 0f);
			limbs[2].localRotation = Quaternion.Euler(delivered ? num6*.63f : -40f+num6*.09f, 0f, 0f);
			limbs[3].localRotation = Quaternion.Euler(num6, 0f, 0f);
			limbs[4].localRotation = Quaternion.Euler(0f - num6, 0f, 0f);
			body.localRotation = Quaternion.Euler((num6 == 0f) ? 0f : 6f, num6 * 0.18f, num6 * 0.27f);
			body.localPosition = Vector3.up * (Mathf.Abs(num6) * 0.0045f);
			if (!delivered && age >= 4.4f)
			{
				float num7 = Mathf.InverseLerp(4.4f, 5f, age);
				Transform obj = limbs[1];
				Quaternion localRotation = (limbs[2].localRotation = Quaternion.Euler(-40f-28f*num7, 0f, 0f));
				obj.localRotation = localRotation;
				bundle.localPosition = new Vector3(0f, .82f + num7 * .35f, .42f + num7 * .14f);
			}
			if (delivered && num5 <= 0f)
			{
				Depart();
			}
		}
	}

	private void ScatterBundle(Vector3 root)
	{
		float num = Mathf.Clamp01(age / 0.34f);
		Vector3 position = bundleOrigin + knockback * (0.55f * num);
		position.y = Mathf.Lerp(bundleOrigin.y, root.y + 0.12f, num) + 0.28f * Mathf.Sin(num * MathF.PI);
		bundle.position = position;
		bundle.rotation = Quaternion.Euler(30f*num,0f,65f*num);
	}

	private void Depart()
	{
		RecoveryGiftSpawnSmoke.Depart(base.transform, 1f);
		UnityEngine.Object.Destroy(base.gameObject);
	}

	private void OnEnable()
	{
		activeCouriers.Add(this);
	}

	private void OnDisable()
	{
		activeCouriers.Remove(this);
	}

	private void OnDestroy()
	{
		if ((bool)bundle)
		{
			UnityEngine.Object.Destroy(bundle.gameObject);
		}
		if ((bool)whistle && !RecoveryGiftSound.IsShared(whistle))
		{
			UnityEngine.Object.Destroy(whistle);
		}
		if ((bool)hitClip && !RecoveryGiftSound.IsShared(hitClip))
		{
			UnityEngine.Object.Destroy(hitClip);
		}
		
		if ((bool)strawMaterial)
		{
			UnityEngine.Object.Destroy(strawMaterial);
		}
	}
}
