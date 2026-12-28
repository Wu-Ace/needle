using System.Collections;
using NeedleInAHaystack;
using NeedleInAHaystack.Gameplay;
using UnityEngine;

internal sealed class RecoveryHotPotatoCombo : MonoBehaviour
{
    internal static int Tier(int count) => count >= 100 ? 100 : count >= 50 ? 50 : count >= 10 ? 10 : 1;
    internal static bool Flying { get; private set; }
    const int PursuitBombCount = 12;
    const float PursuitWarningSeconds = .8f;
    internal const float PursuitDuration = 10f;
    const float PursuitDropInterval = .8f;

    HaystackDirector pile;
    PhysicsPlayerController player;
    RecoveryViewerGifts.Sender sender;
    PlayerVitals passengerVitals;
    Camera shot;
    Rigidbody body;
    bool wasKinematic;
    Vector3 safeGround;
    bool ownsFlight;
    bool overhead;
    int blasts;
    int tier;

    internal void Begin(HaystackDirector director, PhysicsPlayerController target, RecoveryViewerGifts.Sender owner, int count)
    {
        pile = director;
        player = target;
        passengerVitals = target.GetComponent<PlayerVitals>();
        sender = owner;
        tier = count;
        StartCoroutine(Run());
    }

    IEnumerator Run()
    {
        if (tier == 100 && player.TryGetComponent(out body))
            yield return Flight();
        else if (tier >= 50)
        {
            OpenCamera();
            overhead = shot;
            double started = Time.timeAsDouble;
            for (int i = 0; i < PursuitBombCount && Valid; i++)
            {
                double warningAt = started + i * PursuitDropInterval;
                while (Valid && Time.timeAsDouble < warningAt) yield return null;
                if (!Valid) break;
                Vector3 spot = Ring(player.transform.position, i % 5 == 0 ? 0f : 2.5f + i % 4, i * 137.5f);
                StartCoroutine(Drop(spot, warningAt + PursuitWarningSeconds, PursuitWarningSeconds, 2.8f, false));
            }
            while (Valid && (blasts < PursuitBombCount || Time.timeAsDouble < started + PursuitDuration))
                yield return null;
            Debug.Log($"[HotPotatoPursuit] blasts={blasts} seconds={Time.timeAsDouble - started:F3}");
        }
        else
        {
            Vector3 center = player.transform.position;
            for (int i = 0; i < 10; i++)
            {
                float fuse = 3f + i * .105f;
                StartCoroutine(Drop(Ring(center, 5f, i * 36f), Time.timeAsDouble + fuse, fuse, 2.55f, true));
            }
            yield return new WaitForSeconds(4.2f);
        }
        Debug.Log($"[HotPotatoCombo] x{tier} blasts={blasts} cleared={sender.Removed}");
        if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tiktok-recovery-classic-smoke") >= 0)
            Debug.Log($"[HotPotatoTT] x{tier} blasts={blasts} event={sender.Event} viewer={sender.Id}");
        Destroy(gameObject);
    }

    bool Valid => pile && player && !pile.IsVictory && !pile.IsPileResetting && !CampaignVanHub.ResettingGiftWorld;

    static Vector3 Ring(Vector3 center, float radius, float angle) =>
        PotatoWarning.Ground(center + Quaternion.Euler(0, angle, 0) * Vector3.forward * radius);

    IEnumerator Drop(Vector3 point, double explodeAt, float delay, float radius, bool visible)
    {
        var warning = new GameObject("Hot Potato combo warning");
        warning.transform.SetParent(transform);
        warning.transform.position = point;
        var marker = warning.AddComponent<PotatoWarning>();
        var bomb = Bomb(point);
        Vector3 rest = bomb.position;
        while (Valid && Time.timeAsDouble < explodeAt)
        {
            float fraction = Mathf.Clamp01(1f - (float)(explodeAt - Time.timeAsDouble) / delay);
            marker.Draw(bomb, fraction, radius);
            if (!visible)
            {
                bomb.gameObject.SetActive(fraction >= .76f);
                bomb.position = rest + Vector3.up * Mathf.Lerp(4.5f, 0f, Mathf.InverseLerp(.76f, 1f, fraction));
            }
            yield return null;
        }
        Destroy(warning);
        Destroy(bomb.gameObject);
        if (!Valid) yield break;
        Explode(point, radius, false, true);
    }

    Transform Bomb(Vector3 point)
    {
        var prefab = RecoveryArt.LoadModel("BuriedFinds/Bomb");
        var visual = prefab ? prefab.transform.Find("Visual") : null;
        var root = new GameObject("Hot Potato original bomb visual").transform;
        root.SetParent(transform);
        root.position = point;
        if (visual)
        {
            var model = Instantiate(visual.gameObject, root, false);
            model.SetActive(true);
            foreach (var collider in model.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            PotatoWarning.MatchBombDiameter(root, player);
            float bottom = float.PositiveInfinity;
            foreach (var renderer in model.GetComponentsInChildren<MeshRenderer>())
                if (renderer.enabled) bottom = Mathf.Min(bottom, renderer.bounds.min.y);
            if (float.IsFinite(bottom)) root.position += Vector3.up * (point.y - bottom);
        }
        return root;
    }

    void OpenCamera()
    {
        if (!player || !player.IsOwner || !player.ViewCamera) return;
        Camera source = player.ViewCamera;
        shot = new GameObject("Hot Potato combo camera").AddComponent<Camera>();
        shot.CopyFrom(source);
        shot.depth = source.depth + 12;
        shot.cullingMask &= ~LayerMask.GetMask("OwnerViewmodel", "OwnerFirstPerson", "OwnerFirstPersonFeet");
        shot.fieldOfView = 70f;
        shot.transform.SetParent(transform);
        player.SetYeetShotBodyVisible(true);
    }

    void LateUpdate()
    {
        if (!overhead || !shot || !player) return;
        Vector3 forward = Quaternion.Euler(0, player.OwnerYaw, 0) * Vector3.forward;
        shot.transform.SetPositionAndRotation(player.transform.position + Vector3.up * 15f,
            Quaternion.LookRotation(Vector3.down, forward));
    }

    IEnumerator Flight()
    {
        var source = player.ViewCamera;
        if (!source || body.isKinematic) yield break;
        Vector3 origin = body.position;
        safeGround = origin;
        wasKinematic = body.isKinematic;
        body.linearVelocity = Vector3.zero;
        body.isKinematic = true;
        ownsFlight = true;
        Flying = true;
        Vector3 forward = Vector3.ProjectOnPlane(source.transform.forward, Vector3.up).normalized;
        if (forward.sqrMagnitude < .1f) forward = Vector3.forward;
        Vector3 right = Vector3.Cross(Vector3.up, forward);
        Vector3 firstBlast = PotatoWarning.Ground(origin);
        var firstBomb = Bomb(firstBlast);
        firstBomb.gameObject.AddComponent<PotatoWarning>().Draw(firstBomb, 1f, 5f);
        yield return null;
        if (!Valid) yield break;
        Explode(firstBlast, 5f, true, true);
        Destroy(firstBomb.gameObject);
        Drum(.95f);
        OpenCamera();
        float[] intervals = { 1.45f, 1.25f, 1.05f, .9f, .75f, .61f, .5f, .42f, .37f, .27f };
        float elapsed = 0;
        float flightStart = Time.time;
        Vector3 current = origin;
        for (int i = 0; i < intervals.Length + 14 && Valid; i++)
        {
            bool fast = i >= intervals.Length;
            int index = i - intervals.Length;
            float duration = fast ? Mathf.Lerp(.094f, .049f, index / 13f) : intervals[i];
            float phase = i * 2.43f;
            Vector3 flat = origin + (right * Mathf.Cos(phase) + forward * Mathf.Sin(phase)) * (fast ? 4f + i % 3 : 8f + i % 4);
            Vector3 ground = PotatoWarning.Ground(flat);
            Vector3 destination = ground + Vector3.up * (fast ? 2.8f + i % 3 : i % 2 == 0 ? 7f + i % 3 : 2.1f);
            float targetTime = elapsed + duration;
            while (Valid && Time.time - flightStart < targetTime)
            {
                float t = Mathf.Clamp01((Time.time - flightStart - elapsed) / duration);
                PutPlayer(Vector3.Lerp(current, destination, t));
                Frame(origin, body.position, right, forward, fast ? 3 + i % 2 : i % 3);
                yield return null;
            }
            if (!Valid) break;
            PutPlayer(destination);
            current = destination;
            elapsed = targetTime;
            bool groundBeat = !fast && i % 2 == 1;
            Explode(groundBeat ? ground : destination, groundBeat ? 5.5f : fast ? .8f : 1.8f, false, groundBeat, onGround: groundBeat);
            Drum(fast ? .28f : .65f);
        }
        if (!Valid) yield break;
        float finale = Time.time;
        Vector3 finish = PotatoWarning.Ground(origin + forward * 3f);
        var finalBomb = Bomb(finish);
        var finalWarning = finalBomb.gameObject.AddComponent<PotatoWarning>();
        while (Valid && Time.time - finale < .6f)
        {
            float t = (Time.time - finale) / .6f;
            PutPlayer(Vector3.Lerp(current, finish + Vector3.up * 2f, t));
            finalWarning.Draw(finalBomb, t, 10f);
            Frame(finish, body.position, right, forward, 5);
            yield return null;
        }
        if (!Valid) yield break;
        safeGround = finish + Vector3.up * Mathf.Max(.25f, origin.y - PotatoWarning.Ground(origin).y);
        Destroy(finalBomb.gameObject);
        body.isKinematic = wasKinematic;
        Explode(finish, 10f, true, true, lethalFinale: true);
        Drum(1f);
        if (passengerVitals && (passengerVitals.IsDowned || passengerVitals.IsDead))
        {
            ReleaseFlight(restoreGround: false);
            yield return new WaitForSeconds(.9f);
            yield break;
        }
        body.isKinematic = true;
        float landing = Time.time;
        Vector3 lift = body.position;
        while (Valid && Time.time - landing < .9f)
        {
            float t = (Time.time - landing) / .9f;
            PutPlayer(Vector3.Lerp(lift, safeGround, t) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * 3.5f));
            Frame(finish, body.position, right, forward, 5);
            yield return null;
        }
    }

    void Frame(Vector3 center, Vector3 subject, Vector3 right, Vector3 forward, int cut)
    {
        if (!shot) return;
        Vector3 focus = cut == 0 ? Vector3.Lerp(center, subject, .55f) : center + Vector3.up * 2.4f;
        Vector3 offset = cut switch
        {
            0 => right * 13f + Vector3.up * 6f,
            1 => -forward * 19f + Vector3.up * 17f,
            2 => -right * 13f - forward * 9f + Vector3.up * 8f,
            3 => -forward * 19f + right * 2f + Vector3.up * 17f,
            4 => -forward * 19f - right * 2f + Vector3.up * 17f,
            _ => -forward * 15f + right * 6f + Vector3.up * 3.5f
        };
        shot.transform.SetPositionAndRotation(focus + offset, Quaternion.LookRotation(-offset));
    }

    void PutPlayer(Vector3 point)
    {
        body.position = point;
        player.transform.position = point;
    }

    void Explode(Vector3 point, float radius, bool large, bool clears, bool onGround = true, bool lethalFinale = false)
    {
        blasts++;
        if (clears)
        {
            int cleared = pile.RemoveGiftBombHayServer(point, radius, player.OwnerClientId);
            sender.Removed += cleared;
            if (cleared > 0) DigOddity.OnBlastClear(point);
        }
        PotatoWarning.PlayDetonation(point, radius, 1f, onGround, mushroomCloud: tier == 10);
        PlayerVitals.ApplyLethalBlastServer(player.gameObject.scene, point, radius,
            ownsFlight && !lethalFinale ? passengerVitals : null, giftBlast: true);
        if (clears || large)
            RecoveryGiftSound.Play("bomb-impact", point, null, large ? .85f : .42f);
    }

    void Drum(float volume) => RecoveryGiftSound.Play("hot-potato-combo-drum", player.transform.position, transform, volume);

    void OnDestroy()
    {
        if (shot && player) player.SetYeetShotBodyVisible(false);
        ReleaseFlight(restoreGround: true);
    }

    void ReleaseFlight(bool restoreGround)
    {
        if (!ownsFlight) return;
        ownsFlight = false;
        Flying = false;
        if (!body) return;
        if (restoreGround && player) PutPlayer(safeGround);
        if (!restoreGround) return;
        body.isKinematic = wasKinematic;
        if (!body.isKinematic) body.linearVelocity = Vector3.zero;
    }
}
