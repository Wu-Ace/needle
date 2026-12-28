using NeedleInAHaystack;
using UnityEngine;
using UnityEngine.InputSystem;

namespace NeedleInAHaystack.Gameplay
{
    public sealed partial class HaystackDirector
    {
        // The supplied Cut clip covers frames 350 through 403.
        #if UNITY_EDITOR
        static readonly int[][] KnightImpacts={new[]{44},new[]{46},new[]{42},new[]{49}};
        static readonly Vector2[] KnightStrokes={new Vector2(1,-.32f).normalized,Vector2.down,Vector2.up,Vector2.right};
        int knightStep=-1;
        float chainUntil=-1;
        internal string KnightMove=>KayKnightTrial.Combo[Mathf.Max(0,knightStep)];
#endif
        static readonly int[] KatanaImpactFrames = { 9, 28, 46 };
        // RunningCut covers frames 420 through 446.
        static readonly int[] KatanaRunningImpactFrames = { 13 };
        const int KatanaComboFrames = 53;
        const int KatanaRunningFrames = 26;
        const float KatanaRunningSpeed = 2.2f;
        const float KatanaAttackSpeed = 3f;
        const float KatanaHitStop = .03f;
        const float KatanaSlashLifetime = .22f;
        const float KatanaSlashThickness = .28f;
        const int KatanaSlashFirstVisibleFrame = 10;
        // The atlas arc spans 204 visible pixels in its widest 256-pixel frame.
        const float KatanaSlashVisibleFraction = 204f / 256f;
        static Material katanaSlashMaterial;
        static readonly Sprite[] katanaSlashFrames = new Sprite[48];
        internal const string KatanaComboMotion = "Cut";
        internal const string KatanaRunningMotion = "RunningCut";
        const float KatanaReach = 2.6f;
        const int KatanaStrokeSamples = 13;
        const float KatanaStrokeLength = 9.6f;
        const float KatanaGrooveRadius = .68f;
        const float KatanaGrooveDepth = 4.5f;
        const int KatanaHayPerSample = 11000;
        const int KatanaCutsPerFrame = 4;
        static AnimationClip katanaClip, katanaRunningClip;
        static AudioClip katanaGrassSound;
        static readonly System.Random katanaStrawRandom = new System.Random();
        static readonly Vector2[] katanaStrokeDirections = new Vector2[KatanaImpactFrames.Length];
        static readonly Vector2[] katanaRunningDirections = new Vector2[KatanaRunningImpactFrames.Length];
        bool katanaRunningAttack;
        bool katanaCutInProgress;
        float katanaComboLength;
        float katanaComboElapsed;
        float katanaPauseUntil;
        int katanaImpact;
        Vector3? katanaCutAnchor;
        SpriteRenderer activeKatanaSlash;

        internal float KnightAttackDuration=>katanaComboLength;
        internal string KatanaAttackMotion => katanaRunningAttack ? KatanaRunningMotion : KatanaComboMotion;

        internal float KatanaComboPhase => katanaComboLength > 0f && katanaComboElapsed < katanaComboLength
            ? katanaComboElapsed / katanaComboLength : -1f;

        const float KatanaBurstSeconds = 10f;
        float energy,reserve,burstEnd; float handWorkUntil, handWorkAt;
        bool fullCarry;
        float pausedBurst;
        bool revealMole;
        float moleShownSince;
        internal void BeginMoleReveal() { revealMole = !Application.isBatchMode; moleShownSince = -1f; }
        internal bool WaitingForMoleReveal => GiftPausedKatana && revealMole;
        internal void RenderedMoleReveal() {
            if (moleShownSince < 0f) moleShownSince = Time.unscaledTime;
            else if (Time.unscaledTime - moleShownSince >= .5f) revealMole = false;
        }
        internal bool GiftPausedKatana => pausedBurst > 0f;
        internal bool PauseKatanaForGift() {
            if (!Bursting) return false;
            revealMole = false;
            pausedBurst = burstEnd - Time.time;
            burstEnd = 0;
            katanaComboLength = 0;
            return true;
        }
        internal void ResumeKatanaAfterGift() {
            if (!GiftPausedKatana) return;
            burstEnd = Time.time + pausedBurst;
            pausedBurst = 0;
            BeginKatanaApproach();
        }
        internal bool KatanaBurstActive => Bursting;
        internal float KatanaWideBlend => Bursting ? Mathf.SmoothStep(0f, 1f, Mathf.Min((KatanaBurstSeconds - (burstEnd - Time.time)) / .32f, (burstEnd - Time.time) / .5f)) : 0f;
        bool Bursting => Time.time < burstEnd;
        void SettleBurst(){
            if(burstEnd<=0 || Bursting)return;
            energy=reserve;reserve=0;burstEnd=0;fullCarry=energy>=1000; if(fullCarry) StartBurst();
        }
        void TickHandEnergy(){
            SettleBurst();
            float now=Time.time;
            float dt=Mathf.Max(0,Mathf.Min(now,handWorkUntil)-handWorkAt);
            handWorkAt=now;
            if(GiftPausedKatana || Bursting || dt<=0 || fullCarry)return;
            energy=Mathf.Min(1000,energy+10*dt);
            if(energy>=1000)StartBurst();
        }
        void ConfirmHandWork(ulong client){
            if(!ClearingFarm || !IsServer || client!=NetworkManager.LocalClientId || IsVictory || IsPileResetting || GetEquippedTool(client)!=HayTool.Hands)return;
            TickHandEnergy();
            if(GiftPausedKatana || Bursting)return;
            if(fullCarry){StartBurst();return;}
            handWorkUntil=Time.time+NormalHandGrabInterval;
        }
        void StartBurst(){
            handWorkUntil=0;energy=0;burstEnd=Time.time+KatanaBurstSeconds;fullCarry=false;
            BeginKatanaApproach();
        }
        int katanaApproachVersion;
        void BeginKatanaApproach(){
            if (!IsServer || !NetworkManager || !NetworkManager.LocalClient.PlayerObject) return;
            int version = ++katanaApproachVersion;
            var player = NetworkManager.LocalClient.PlayerObject.GetComponent<PhysicsPlayerController>();
            int generation = GiftPileGeneration;
            StartCoroutine(RecoveryGiftPanel.MoveToWorkPile(player, this,
                () => version == katanaApproachVersion && Bursting && ActiveLocalDirector == this && GiftPileGeneration == generation, null, true));
        }
        string meterGift; float meterAdded, meterStored, meterNoticeLeft; int meterNoticeFrame;
        internal void SamuraiGift(string name,int copies){
            SettleBurst();
            int unit=name=="PigParade"?399:name=="MeteorLasso"?3000:name=="StrawAscension"?1000:name=="RapidSweep"?10:name=="HayVacuum"?30:name=="HayRover"?100:name=="HarvestFlamethrower"?299:name=="StreamerClones"?399:name=="HayEngraving"?500:0;
            if(unit==0)return;
            bool reserveOnly = GiftPausedKatana || Bursting;
            float received=0, amount=(long)unit*copies;
            if(!reserveOnly && !fullCarry){
                float add=Mathf.Min(amount,1000-energy);energy+=add;received=add;
                if(energy>=1000)StartBurst();
            }
            float stored=reserveOnly?Mathf.Min(1000-reserve,amount):0; reserve+=stored;
            if(meterGift!=name || meterNoticeLeft<=0){meterAdded=0;meterStored=0;}
            meterGift=name; meterAdded+=received; meterStored+=stored; meterNoticeLeft=2.2f;
        }
        void TickKatana(PhysicsPlayerController player)
        {
#if UNITY_EDITOR
            if (EquipmentFieldTrial.GunSelected) { katanaComboLength = 0f; chainUntil=-1; return; }
#endif
            if (!player.AcceptGameplayInput || player.IsRagdollActive || !player.ViewCamera || PhysicsHay == null ||
                RescueActive || saveRecoveryRequired || restoringRun || !CompetitiveCanExcavate(player.OwnerClientId))
            {
                katanaComboLength = 0f;
                return;
            }

            if (Bursting) OpenKatanaContacts(player, Vector3.zero, false);
            if (katanaComboLength == 0f)
            {
                bool manual = Mouse.current != null && (Mouse.current.leftButton.wasPressedThisFrame || Mouse.current.leftButton.isPressed);
                if (!manual && !LocalGameSettings.AutoHayClearing)
                    return;

                var aim = new Ray(player.ServerEyePosition, player.ServerViewRotation * Vector3.forward);
                bool hasContact = TryKatanaContact(player, aim, out var contact);
                if (!manual && !hasContact && !AnimalToolCombat.FindTarget(player, HayTool.Katana, aim, out _, out _, snakeMelee: true)) return;
                if (!katanaClip && !LoadKatanaStrokeDirections()) return;
                katanaRunningAttack = katanaRunningClip && player.IsGrounded &&
                    player.TryGetComponent<Rigidbody>(out var body) &&
                    Vector3.ProjectOnPlane(body.linearVelocity, Vector3.up).sqrMagnitude >= KatanaRunningSpeed * KatanaRunningSpeed;
                katanaComboLength = katanaRunningAttack ? katanaRunningClip.length : katanaClip.length;
                katanaComboElapsed = 0f;
                katanaPauseUntil = 0f;
                katanaImpact = 0;
                katanaCutAnchor = hasContact ? contact : (Vector3?)null;
                return;
            }

            if ((!Bursting && katanaCutInProgress) || Time.unscaledTime < katanaPauseUntil) return;

            SettleBurst();
            katanaComboElapsed += Mathf.Min(Time.deltaTime, .08f) * KatanaAttackSpeed*(Bursting?1.35f:1f);
            int[] impacts = katanaRunningAttack ? KatanaRunningImpactFrames : KatanaImpactFrames;
            int frames = katanaRunningAttack ? KatanaRunningFrames : KatanaComboFrames;
            if (katanaImpact < impacts.Length &&
                katanaComboElapsed >= katanaComboLength * impacts[katanaImpact] / frames)
            {
                var directions = katanaRunningAttack ? katanaRunningDirections : katanaStrokeDirections;
                katanaComboElapsed = katanaComboLength * impacts[katanaImpact] / frames;
                if (katanaCutInProgress) return; // Finish the previous cut before applying another impact.
                katanaPauseUntil = Time.unscaledTime + KatanaHitStop;
                Vector2 direction = directions[katanaImpact++];
                PlayKatanaSlash(player, direction);
                CutKatanaGroove(player, direction);
            }

            if (katanaComboElapsed >= katanaComboLength){
#if UNITY_EDITOR
                chainUntil=Time.time+.8f;
#endif
                katanaComboLength = 0f;
            }
        }

        void PlayKatanaSlash(PhysicsPlayerController player, Vector2 stroke)
        {
            Quaternion view = player.ServerViewRotation;
            Vector3 position = player.ViewCamera.transform.position + view * new Vector3(0f, -.24f, 2.6f);
            GameplayCameraShake.Impulse(position, 8f, .36f, .14f);

            if (!katanaSlashFrames[0])
            {
                var sheet = Resources.Load<Texture2D>("CycloneHero/SwordSlash");
                if (!sheet) return;
                int cell = sheet.width / 8;
                for (int frame = 0; frame < katanaSlashFrames.Length; frame++)
                {
                    var rect = new Rect(frame % 8 * cell, sheet.height - (frame / 8 + 1) * cell, cell, cell);
                    katanaSlashFrames[frame] = Sprite.Create(sheet, rect, new Vector2(.5f, .5f), cell, 0, SpriteMeshType.FullRect);
                }
            }

            if (!katanaSlashMaterial)
            {
                var shader = Resources.Load<Shader>("CycloneHero/KatanaSlash");
                if (shader) katanaSlashMaterial = new Material(shader);
            }

            if (activeKatanaSlash)
            {
                activeKatanaSlash.enabled = false;
                Destroy(activeKatanaSlash.gameObject);
            }
            var effect = new GameObject("Katana Slash");
            effect.transform.SetParent(transform, true);
            float roll = Mathf.Atan2(stroke.y, stroke.x) * Mathf.Rad2Deg;
            effect.transform.SetPositionAndRotation(position, view * Quaternion.AngleAxis(roll, Vector3.forward));
            float size = KatanaStrokeLength / KatanaSlashVisibleFraction;
            effect.transform.localScale = Vector3.Scale(effect.transform.localScale,
                new Vector3(size, size * KatanaSlashThickness, 1f));
            var renderer = effect.AddComponent<SpriteRenderer>();
            activeKatanaSlash = renderer;
            renderer.sprite = katanaSlashFrames[KatanaSlashFirstVisibleFrame];
            if (katanaSlashMaterial) renderer.sharedMaterial = katanaSlashMaterial;
            renderer.sortingOrder = 24;
            renderer.color = new Color(1f, .89f, .68f);
            StartCoroutine(AnimateKatanaSlash(renderer));
            Destroy(effect, .6f);
        }

        static System.Collections.IEnumerator AnimateKatanaSlash(SpriteRenderer renderer)
        {
            float started = Time.unscaledTime;
            while (renderer)
            {
                float phase = (Time.unscaledTime - started) / KatanaSlashLifetime;
                if (phase >= 1f) break;
                int frame = KatanaSlashFirstVisibleFrame +
                    (int)(phase * (katanaSlashFrames.Length - KatanaSlashFirstVisibleFrame));
                renderer.sprite = katanaSlashFrames[frame];
                yield return null;
            }
            if (renderer) Destroy(renderer.gameObject);
        }

        static bool LoadKatanaStrokeDirections()
        {
            var prefab = Resources.Load<GameObject>("CycloneHero/Hero");
            if (!prefab || !prefab.TryGetComponent<Animation>(out var animation)) return false;
            var clip = animation.GetClip(KatanaComboMotion);
            if (!clip || clip.length <= 0f) return false;

            var sample = Instantiate(prefab);
            sample.SetActive(false);
            try
            {
                var bones = sample.GetComponentsInChildren<Transform>(true);
                var tip = System.Array.Find(bones, bone => bone.name == "sword_end")
                    ?? System.Array.Find(bones, bone => bone.name == "sword")
                    ?? System.Array.Find(bones, bone => bone.name == "DEF-hand.R");
                if (!tip) return false;

                SampleKatanaDirections(sample, tip, clip, KatanaComboFrames, KatanaImpactFrames, katanaStrokeDirections);
                var running = animation.GetClip(KatanaRunningMotion);
                if (running && running.length > 0f)
                {
                    SampleKatanaDirections(sample, tip, running, KatanaRunningFrames, KatanaRunningImpactFrames, katanaRunningDirections);
                    katanaRunningClip = running;
                }
                katanaClip = clip;
                return true;
            }
            finally
            {
                Destroy(sample);
            }
        }

        static void SampleKatanaDirections(GameObject sample, Transform tip, AnimationClip clip, int frames,
            int[] impacts, Vector2[] directions)
        {
            for (int strike = 0; strike < impacts.Length; strike++)
            {
                int impact = impacts[strike];
                clip.SampleAnimation(sample, clip.length * (impact - 4) / frames);
                Vector3 before = sample.transform.InverseTransformPoint(tip.position);
                clip.SampleAnimation(sample, clip.length * (impact + 4) / frames);
                Vector3 after = sample.transform.InverseTransformPoint(tip.position);
                var stroke = new Vector2(after.x - before.x, after.y - before.y);
                directions[strike] = stroke.sqrMagnitude > .00001f ? stroke.normalized : Vector2.right;
            }
        }

        bool TryKatanaContact(PhysicsPlayerController player, Ray aim, out Vector3 contact)
        {
            if (TryResolveAimedStrand(aim, KatanaReach, out _, out float distance,
                requireDirectHit: true, ignoredRoot: player.transform, ignoreLooseHay: true, extendedToolRange: true))
            {
                contact = aim.GetPoint(distance);
                return true;
            }

            contact = default;
            return false;
        }

        bool TryStrikeSnake(PhysicsPlayerController player, HayTool tool, Ray aim)
        {
            return IsServer && AnimalToolCombat.FindTarget(player, tool, aim, out var target, out var point, snakeMelee: true)
                && target.ReceiveToolStrikeServer(tool, point, aim.direction, aim.origin);
        }

        void OpenKatanaContacts(PhysicsPlayerController player, Vector3 along, bool swing)
        {
            Check(buriedChests, false);
            Check(farmNeedleChests, true);

            void Check(System.Collections.Generic.List<BuriedLikeChest> chests, bool objective)
            {
                for (int i = chests.Count - 1; i >= 0; i--)
                {
                    var chest = chests[i];
                    if (!chest.model || chest.opening || chest.descending) continue;
                    var center = chest.model.position + Vector3.up * .43f;
                    if (swing)
                    {
                        var forward = player.ServerViewRotation * Vector3.forward;
                        var delta = center - player.ServerEyePosition;
                        float depth = Vector3.Dot(delta, forward);
                        if (depth < 0 || depth > KatanaReach) continue;
                        var across = Mathf.Clamp(Vector3.Dot(delta, along), -KatanaStrokeLength * .5f, KatanaStrokeLength * .5f);
                        if ((delta - forward * depth - along * across).sqrMagnitude > .65f * .65f) continue;
                    }
                    else if ((center - player.transform.position).sqrMagnitude > 1.1f * 1.1f) continue;
                    chest.opening = true;
                    if (!objective && chest.result != 2 && UnityEngine.Random.value < .75f) chest.result = 2;
                    if (nearestChest == chest) nearestChest = null;
                    StartCoroutine(OpenBuriedChest(player, chest));
                }
            }
        }
        void CutKatanaGroove(PhysicsPlayerController player, Vector2 stroke)
        {
            Quaternion view = player.ServerViewRotation;
            Vector3 forward = view * Vector3.forward;
            var aim = new Ray(player.ServerEyePosition, forward);
            TryStrikeSnake(player, HayTool.Katana, aim);
            if (TryKatanaContact(player, aim, out var contact))
                katanaCutAnchor = contact;

            // A preceding strike can remove the surface under the crosshair.
            // Retain that contact while it is still inside this swing's reach.
            float cutDistance = 0f;
            if (katanaCutAnchor is Vector3 anchor)
            {
                var toAnchor = anchor - aim.origin;
                float depth = Vector3.Dot(toAnchor, forward);
                var lateral = toAnchor - forward * depth;
                if (depth > 0f && depth <= KatanaReach + KatanaGrooveRadius &&
                    lateral.sqrMagnitude <= KatanaGrooveRadius * KatanaGrooveRadius)
                    cutDistance = depth;
            }

            Vector3 along = view * new Vector3(stroke.x, stroke.y, 0f);
            if (Bursting) OpenKatanaContacts(player, along.normalized, true);
            float grooveDepth = KatanaGrooveDepth;
            var points = new Vector3[KatanaStrokeSamples];
            int hitCount = 0;
            var heap = PhysicsHay;
            for (int sample = 0; sample < KatanaStrokeSamples; sample++)
            {
                float offset = ((float)sample / (KatanaStrokeSamples - 1) - .5f) * KatanaStrokeLength;
                var ray = new Ray(aim.origin + along * offset, forward);
                if (cutDistance > 0f)
                {
                    float range = cutDistance + KatanaGrooveRadius + grooveDepth;
                    if (heap.Raycast(ray, range, out var surface))
                        points[hitCount++] = surface;
                }
                else if (TryKatanaContact(player, ray, out var edge))
                {
                    points[hitCount++] = edge;
                }
            }

            if (hitCount > 0)
                StartCoroutine(ApplyKatanaCuts(heap, points, hitCount, forward, along, grooveDepth));
        }

        System.Collections.IEnumerator ApplyKatanaCuts(HayHeightfield heap, Vector3[] points, int hitCount,
            Vector3 forward, Vector3 along, float grooveDepth)
        {
            katanaCutInProgress = true;
            bool playedSound = false;
#if UNITY_EDITOR
            int checkedRemoval=0;
#endif
            try
            {
                for (int sample = 0; sample < hitCount;)
                {
                    if (PhysicsHay != heap || IsPileResetting || restoringRun || saveRecoveryRequired)
                        yield break;

                    int removed = 0;
                    int end = Mathf.Min(sample + (Bursting ? 2 : KatanaCutsPerFrame), hitCount);
                    for (; sample < end; sample++)
                    {
                        Vector3 point = points[sample];
                        BlastPhysicsHayServer(point, point + forward * grooveDepth,
                            KatanaGrooveRadius*(Bursting?1.45f:1f), KatanaHayPerSample*(Bursting?2:1), loosen: false);
                        if (physicsBlastCommonTaken <= 0) continue;

                        removed += physicsBlastCommonTaken;
                        GravityStrawBurst(point, 8, 2.6f, along);
                        if (!playedSound)
                        {
                            if (!katanaGrassSound)
                                katanaGrassSound = Resources.Load<AudioClip>("CycloneHero/DryGrassCut");
                            if (katanaGrassSound)
                                AudioSource.PlayClipAtPoint(katanaGrassSound, point, .48f);
                            RecordSlingWork(removed);
                            playedSound = true;
                        }
                    }

#if UNITY_EDITOR
                    checkedRemoval+=removed;
#endif
                    if (removed > 0)
                    {
                        RecoveryHayCountHud.RecordPlayerRemoval(this, removed);
                        CreditPlayerClearing(removed);
                        MarkRunDirty();
                    }

                    if (sample < hitCount) yield return null;
                }
            }
            finally
            {
                katanaCutInProgress = false;
#if UNITY_EDITOR
                if(checkedRemoval>0 && UnityEditor.SessionState.GetBool("Needle.KatanaCutProof",false))
                    System.IO.File.AppendAllText("Logs/KatanaCutProof.txt",$"removed={checkedRemoval} samples={hitCount} clip={katanaGrassSound?.name} volume=0.48\n");
#endif
            }
        }

        static void EmitKatanaStraw(ParticleSystem emitter, Vector3 at, int count, float speed, Vector3 stroke)
        {
            for (int i = 0; i < count; i++)
            {
                float angle = KatanaStrawRange(0f, Mathf.PI * 2f);
                var scatter = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                var offset = scatter * (.44f * Mathf.Sqrt(KatanaStrawRange(0f, 1f))) +
                    Vector3.up * KatanaStrawRange(-.04f, .33f);
                var velocity = scatter * KatanaStrawRange(.15f, speed) +
                    stroke * KatanaStrawRange(.4f, speed) +
                    Vector3.up * KatanaStrawRange(1.4f, 4.1f);
                HayVisualBudget.Emit(emitter, new ParticleSystem.EmitParams
                {
                    position = at + offset,
                    velocity = velocity,
                    startSize = KatanaStrawRange(.25f, .9f),
                    startLifetime = KatanaStrawRange(.4f, .95f),
                    rotation3D = new Vector3(KatanaStrawRange(0f, 360f), KatanaStrawRange(0f, 360f),
                        KatanaStrawRange(0f, 360f))
                }, 1);
            }
        }

        static float KatanaStrawRange(float min, float max) =>
            Mathf.Lerp(min, max, (float)katanaStrawRandom.NextDouble());
    }
}
