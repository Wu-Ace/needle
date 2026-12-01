using NeedleInAHaystack;
using NeedleInAHaystack.Gameplay;
using UnityEngine;

public sealed class RecoveryHaystackDrop : MonoBehaviour
{
    internal RecoveryViewerGifts.Sender GiftSender;
    const float FallSeconds = 1.05f;
    const float DropHeight = 4.2f;
    public const float ImpactSeconds = .5f;
    const int TuftCount = 24;
    readonly Transform[] tufts = new Transform[TuftCount];
    readonly Vector3[] offsets = new Vector3[TuftCount];
    PhysicsPlayerController player;
    HaystackDirector director;
    int generation;
    internal System.Action Applied;
    static Mesh straw, pileMesh;
    public int DepositedHay { get; private set; }
    GameObject pileBody;
    static Material material;
    AudioClip impactClip;
    Vector3 impactPoint;
    float age;
    public void DismissOverlay() => Destroy(gameObject);
    public float ImpactAge { get; private set; } = -1f;

    internal static void PrepareGeometry()
    {
        if (pileMesh) return;
        straw = RecoveryDroneSuction.BuildHandful();
        material = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default"));
        material.color = new Color(.77f, .52f, .19f);
        // Build both piles from the same loose-straw geometry.
        var randomPile = new System.Random(392);
        var bladesInPile = new CombineInstance[1100];
        var sourceVertices = straw.vertices;
        var sourceColors = new Color[sourceVertices.Length];
        for (int i = 0; i < sourceColors.Length; i++)
            sourceColors[i] = Color.Lerp(new Color(.50f, .27f, .055f), new Color(1f, .74f, .18f), (i % 5) / 4f);
        straw.colors = sourceColors;
        for (int i = 0; i < bladesInPile.Length; i++)
        {
            float angle = (float)randomPile.NextDouble() * Mathf.PI * 2f;
            float radius = Mathf.Sqrt((float)randomPile.NextDouble());
            float height = Mathf.Sqrt(1f - radius * radius) * (float)randomPile.NextDouble();
            Vector3 position = new Vector3(Mathf.Cos(angle) * radius, height, Mathf.Sin(angle) * radius);
            Quaternion rotation = Quaternion.Euler(65f, angle * Mathf.Rad2Deg, i * 137.5f);
            bladesInPile[i] = new CombineInstance { mesh = straw, transform = Matrix4x4.TRS(position, rotation, Vector3.one * .52f) };
        }
        pileMesh = new Mesh { name = "Clustered haystack straw" };
        pileMesh.CombineMeshes(bladesInPile);
    }

    internal static void ReleaseGeometry()
    {
        Destroy(pileMesh);
        Destroy(straw);
        Destroy(material);
    }

    public void Begin(PhysicsPlayerController target, HaystackDirector pile)
    {
        player = target;
        director = pile;
        generation = pile.GiftPileGeneration;
        var random = new System.Random(216);
        PrepareGeometry();
        for (int i = 0; i < tufts.Length; i++)
        {
            var tuft = new GameObject("Dropping hay tuft");
            tufts[i] = tuft.transform;
            tuft.transform.SetParent(transform, false);
            Vector2 ring = new Vector2(Mathf.Cos(i * 2.4f), Mathf.Sin(i * 2.4f)) * Mathf.Sqrt((i + .5f) / tufts.Length);
            offsets[i] = new Vector3(ring.x * .92f, (float)random.NextDouble() * .65f, ring.y * .92f);
            tuft.transform.localPosition = offsets[i];
            tuft.transform.localRotation = Quaternion.Euler(0, i * 137.5f, 50f + i % 5 * 17f);
            tuft.transform.localScale = Vector3.one * 2.3f;
            tuft.AddComponent<MeshFilter>().sharedMesh = straw;
            tuft.AddComponent<MeshRenderer>().sharedMaterial = material;
        }

        pileBody = new GameObject("Falling haystack body");
        pileBody.transform.SetParent(transform, false);
        pileBody.AddComponent<MeshFilter>().sharedMesh = pileMesh;
        pileBody.AddComponent<MeshRenderer>().sharedMaterial = material;
        if (RecoveryArt.Ready)
            impactClip = RecoveryGiftSound.Clip("haystack-impact");
        else
        {
            const int sampleRate = 22050;
            var samples = new float[sampleRate / 4];
            for (int i = 0; i < samples.Length; i++)
            {
                float t = (float)i / sampleRate;
                float thud = Mathf.Sin(2 * Mathf.PI * (91f * t - 72f * t * t)) * Mathf.Exp(-26 * t);
                float rustle = (float)(random.NextDouble() * 2 - 1) * Mathf.Exp(-21 * t);
                samples[i] = Mathf.Min(1, t * 450) * (.42f * thud + .16f * rustle);
            }
            impactClip = AudioClip.Create("Haystack thump", samples.Length, 1, sampleRate, false);
            impactClip.SetData(samples, 0);
        }
        transform.position = player.transform.position + Vector3.up * (1.4f + DropHeight);
    }

    void LateUpdate()
    {
        if (!player || !player.ViewCamera || !director || director != HaystackDirector.ActiveLocalDirector || CampaignVanHub.ResettingGiftWorld || director.GiftPileGeneration != generation || director.IsPileResetting || director.IsVictory)
        {
            Destroy(gameObject);
            return;
        }

        if (ImpactAge < 0f)
        {
            age += Time.deltaTime;
            float fall = Mathf.Clamp01(age / FallSeconds);
            Vector3 head = player.transform.position + Vector3.up * 1.4f;
            transform.position = head + Vector3.up * (DropHeight * (1f - fall * fall));
            if (fall < 1f) return;
            impactPoint = head - Vector3.up * 1.15f;
            ImpactAge = 0f;
            pileBody.SetActive(false);
            Vector3 ground = player.transform.position;
            if (Physics.Raycast(head + Vector3.up * .1f, Vector3.down, out var hit, 12f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                !hit.collider.transform.IsChildOf(player.transform))
                ground = hit.point;
            RecoveryHarvestGift.SpawnEffect("Shockwave", ground + Vector3.up * .06f, Quaternion.identity, .8f, 1.6f);
            DepositedHay = RecoveryYeetCannon.Deposit(director, GiftSender, () => director.AddHaystackImpactHayServer(ground));
            if (GiftSender != null) GiftSender.Added += DepositedHay;
            Debug.Log($"[HaystackDrop] Impact hay={DepositedHay}");
            Applied?.Invoke();
            Applied = null;
            var audio = gameObject.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.spatialBlend = 0f;

            RecoveryLiveGiftAudioCheck.Observe(impactClip, impactClip);
            audio.PlayOneShot(impactClip, .8f);
        }
        else
        {
            ImpactAge += Time.deltaTime;
        }

        float progress = Mathf.Clamp01(ImpactAge / ImpactSeconds);
        transform.position = impactPoint;
        for (int i = 0; i < tufts.Length; i++)
        {
            Vector3 scatter = new Vector3(offsets[i].x, 0, offsets[i].z);
            tufts[i].localPosition = scatter * (1 + progress * 2.3f) + Vector3.up * (offsets[i].y * .26f + progress * (.4f - 2.1f * progress));
            tufts[i].localScale = Vector3.one * (2.1f * (1 - progress * progress));
        }
        if (progress >= 1f) Destroy(gameObject);
    }

    void OnDestroy()
    {
        if (impactClip && !RecoveryGiftSound.IsShared(impactClip)) Destroy(impactClip);
    }
}
