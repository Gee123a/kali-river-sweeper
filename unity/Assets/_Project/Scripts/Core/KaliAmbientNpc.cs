using System;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace KaliRiverSweeper.Core
{
    public enum AmbientNpcRole
    {
        Kids = 0,
        Fisher = 1,
        Washer = 2,
        Chatter = 3
    }

    public enum AmbientNpcSubBehavior
    {
        Standard = 0,
        SeatedFisher = 1,
        StandingFisher = 2,
        KidWader = 3,
        KidChaser = 4,
        KidJettyJumper = 5,
        CrouchedWasher = 6,
        ChatterBinCarrier = 7
    }

    /// <summary>
    /// Drives ambient kampung villager loops (PlayableGraph on SK_VillagerNPC + subtle procedural motion)
    /// with zero per-frame allocations, AnimatorCullUpdateTransforms safety, day/night walk home (leave 18:36..19:06, inside 20:09..05:36),
    /// and monsoon storm water evacuation for kids and washers (they hurry home too).
    /// </summary>
    [ExecuteAlways]
    public sealed class KaliAmbientNpc : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");

        private const float JumperCycle = 5.6f;
        // Clip time at the jumper's take-off (procedural u = 0.36) is 0.87 s into Anim_Kid_JettyJump.
        private const float JumperClipStart = 0.36f * JumperCycle - 0.87f;
        private const string HeadPath = "VillagerRig/Hips/Spine/Chest/Neck/Head";

        private static readonly Quaternion SeatedUpperLegOffset = Quaternion.Euler(-82f, 0f, 0f);
        private static readonly Quaternion SeatedLowerLegOffset = Quaternion.Euler(84f, 0f, 0f);
        private static readonly Quaternion CrouchUpperLegOffset = Quaternion.Euler(-52f, 0f, 0f);
        private static readonly Quaternion CrouchLowerLegOffset = Quaternion.Euler(104f, 0f, 0f);
        private static readonly Quaternion CrouchFootOffset = Quaternion.Euler(-52f, 0f, 0f);
        private static readonly Quaternion CrouchSpineOffset = Quaternion.Euler(22f, 0f, 0f);
        private static readonly Quaternion CrouchChestOffset = Quaternion.Euler(14f, 0f, 0f);
        private static readonly Quaternion LeftArmRestRot = Quaternion.Euler(287.7f, 9.3f, 359.0f);
        private static readonly Quaternion RightArmRestRot = Quaternion.Euler(287.7f, 350.7f, 1.0f);

        // River-stage approach: now and then one villager walks over, says one line about the river, then goes back.
        private const float ApproachRange = 20f;      // only a villager this close gets up and walks over
        private const float ApproachLeave = 25f;      // farther than this and it gives up
        private const float ApproachGap = 2f;         // stops this far from the player
        private const float ApproachEpsilon = 0.05f;  // one shared slack for "close enough" (stop and talk)
        private const float ApproachTimeout = 12f;    // give up after this long
        private const float ApproachMaxRise = 3f;     // player this far above/below (roof, fell out of the map): not a chat
        private const float ApproachTalkSeconds = 4f;
        private const float ApproachCooldown = 60f;   // global: one approach at most this often
        private const float NudgeInterval = 120f;     // unasked approach at most this often
        private const float QuietBeforeNudge = 60f;   // ...and only when nobody was talked to lately
        private const float BackStuckSeconds = 6f;    // walk home makes no progress this long, then snap

        private enum ApproachPhase { None, Out, Talk, Back }

        private static KaliAmbientNpc approacher;     // one at a time, project-wide
        private static int stageSeen = -1;            // -1 = first frame, no stage announced yet
        private static float nextApproachAt = -1000f;
        private static float nextNudgeAt = NudgeInterval;
        private static float lastTalkAt = -1000f;
        private static float nextScanAt;
        private static bool talkHooked;
        private static KaliRiverSweeper.Player.KaliPlayerController cachedPlayer;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetApproachStatics()
        {
            approacher = null;
            stageSeen = -1;
            nextApproachAt = -1000f;
            nextNudgeAt = NudgeInterval;
            lastTalkAt = -1000f;
            nextScanAt = 0f;
            talkHooked = false;
            cachedPlayer = null;
        }

        /// <summary>Adopts a saved river stage silently: no greeting for a stage the run already covered.</summary>
        public static void AdoptRiverStage(int stage)
        {
            stageSeen = stage;
            nextNudgeAt = Time.time + NudgeInterval;
        }

        private ApproachPhase approachPhase;
        private Vector3 approachPost;
        private int approachStage;
        private float approachUntil;
        private float approachStuck;
        private KaliNpcInteractable talkCache;

        [Header("Identity & Placement")]
        public string groupId = string.Empty;
        public AmbientNpcRole role = AmbientNpcRole.Chatter;
        public AmbientNpcSubBehavior subBehavior = AmbientNpcSubBehavior.Standard;
        public Vector3 anchorWorldPos;
        public Quaternion anchorWorldRot = Quaternion.identity;
        public float baseUniformScale = 1f;
        public float phaseOffset;
        public Color clothingTint = Color.white;

        [Header("Clips & Props (Read-Only Assets)")]
        public AnimationClip idleClip;
        [Tooltip("JC 7 Dec: in-place walk for the walk home; null = procedural stride over the idle clip.")]
        public AnimationClip walkClip;
        public AnimationClip carryBinClip;
        public AnimationClip throwTrashClip;
        [Tooltip("JC 6 Dec: PullFromRiver clip for Regu Warga workers; null = fallback.")]
        public AnimationClip pullFromRiverClip;
        [Tooltip("Role clip from SK_VillagerNPC.fbx; when set, procedural bone offsets are skipped.")]
        public AnimationClip poseClip;
        [Tooltip("Played once on PlayTalk (Talk_Gesture). Leave null for seated/swimming/jumping roles.")]
        public AnimationClip talkClip;
        [Tooltip("JC 7 Dec: one-shot when the player hits this villager (fist shake); null = talkClip.")]
        public AnimationClip angryClip;
        [Tooltip("Per-NPC palette, set as _BaseMap via MaterialPropertyBlock.")]
        public Texture2D paletteTexture;
        public Transform rodPivot;
        public Transform rodTip;
        public Transform rodLine;
        public Transform rodBobber;
        public Transform propRoot;

        [Header("Behavior Bounds")]
        public float chaseRadius = 0.75f;
        public Vector3 chaseAxisWorld = Vector3.forward;
        public Vector3 jumpWaterPos;

        private Animator cachedAnimator;
        private Renderer[] cachedRenderers;
        private MaterialPropertyBlock propBlock;

        private Transform spineBone;
        private Transform chestBone;
        private Transform leftUpperLeg;
        private Transform leftLowerLeg;
        private Transform leftFoot;
        private Transform rightUpperLeg;
        private Transform rightLowerLeg;
        private Transform rightFoot;
        private Transform leftUpperArm;
        private Transform leftLowerArm;
        private Transform rightUpperArm;
        private Transform rightLowerArm;

        private Quaternion lastSpineRot;
        private Quaternion lastChestRot;
        private Quaternion lastLeftUpperLegRot;
        private Quaternion lastLeftLowerLegRot;
        private Quaternion lastLeftFootRot;
        private Quaternion lastRightUpperLegRot;
        private Quaternion lastRightLowerLegRot;
        private Quaternion lastRightFootRot;
        private bool hasAppliedBonePose;

        private PlayableGraph playableGraph;
        private AnimationClipPlayable clipPlayable;
        private float activeClipLength = 1f;
        private bool graphInitialized;
        private AnimationClip graphClip;
        private float talkUntil;
        private AnimationClip oneShotClip; // talkClip or angryClip, played until talkUntil

        private float animTimer;
        private bool visualsActive = true;
        private bool propsShown = true;

        private const float WalkSpeed = 1.25f;       // m/s, an unhurried stroll home
        private const float StormWalkSpeed = 2.4f;   // kids and washers hurry out of the water
        private const float WalkStepRate = 7.5f;     // rad/s of the leg swing at WalkSpeed
        private const float MaxHomeDistance = 70f;   // farther than this: no house, the villager just is not out at night
        private const float EveningLeave = 18.6f;    // first villagers head home (plus up to 0.5 h stagger)
        private const float NightDeadline = 20.15f;  // everybody inside
        private const float MorningStart = 5.6f;     // first villagers come out (plus up to 0.5 h stagger)

        private float awayProgress;                  // 0 at the spot .. 1 inside the house
        private bool walkingHomeward = true;
        private bool homeSearched;
        private float homePathLength;
        private Vector3[] homePath;                  // spot -> (detour) -> stair foot -> stair top, or into the own warung
        private Vector3 homeFoot;
        private Vector3 homeDoor;
        private Quaternion rodBaseLocalRot = Quaternion.identity;
        private bool hasRodBaseRot;

        private void Awake()
        {
            CacheComponents();
            ApplyClothingTint();

            if (Application.isPlaying)
            {
                SampleBasePoseForCleanStart();
                SetupPlayableGraph(SelectActiveClip());
            }
        }

        private void OnEnable()
        {
            CacheComponents();
            ApplyClothingTint();

            if (Application.isPlaying && !graphInitialized)
            {
                SampleBasePoseForCleanStart();
                SetupPlayableGraph(SelectActiveClip());
            }
        }

        private void OnDisable()
        {
            DestroyPlayableGraph();
        }

        private void OnDestroy()
        {
            DestroyPlayableGraph();
        }

        public void ApplyEditorPreviewPose()
        {
            CacheComponents();
            ApplyClothingTint();
            SampleBasePoseForCleanStart();
            ApplyAnchoredTransform(phaseOffset);
            ApplyBonePostureOffsets(forceApply: true);
        }

        /// <summary>
        /// Lifts the anchor so the typical lowest point of the body over the clip rests on the ground under it.
        /// Measured on the skinned mesh: Bare and Sarung bodies have other hips and soles than the base rig.
        /// Lift-only unless alsoLower (washers placed on a spot). The median ignores one deep frame.
        /// ponytail: editor bake only, one 16-sample sweep, no per-body config.
        /// </summary>
        public float SettleFeetToGround(AnimationClip clip, bool alsoLower = false)
        {
            if (clip == null) return 0f;
            CacheComponents();
            const int samples = 16;
            var gaps = new float[samples];
            SkinnedMeshRenderer[] skins = GetComponentsInChildren<SkinnedMeshRenderer>();
            if (skins.Length == 0) return 0f;
            var baked = new Mesh();
            for (int k = 0; k < samples; k++)
            {
                float t = clip.length * k / samples;
                clip.SampleAnimation(gameObject, t);
                ApplyAnchoredTransform(t);
                gaps[k] = LowestSkinGap(skins, baked);
            }
            DestroyImmediate(baked);
            Array.Sort(gaps);
            float lift = -0.5f * (gaps[samples / 2 - 1] + gaps[samples / 2]);
            if (!alsoLower && lift < 0.03f) return 0f;
            anchorWorldPos.y += lift;
            return lift;
        }

        /// <summary>Height of the body's lowest skinned vertex above the ground under it, in the current pose.</summary>
        public static float LowestSkinGap(SkinnedMeshRenderer[] skins, Mesh scratch)
        {
            var lowest = new Vector3(0f, float.MaxValue, 0f);
            foreach (SkinnedMeshRenderer skin in skins)
            {
                if (!skin.enabled || skin.sharedMesh == null) continue;
                skin.BakeMesh(scratch, true);
                Matrix4x4 toWorld = Matrix4x4.TRS(skin.transform.position, skin.transform.rotation, Vector3.one);
                foreach (Vector3 vertex in scratch.vertices)
                {
                    Vector3 p = toWorld.MultiplyPoint3x4(vertex);
                    if (p.y < lowest.y) lowest = p;
                }
            }
            if (lowest.y == float.MaxValue) return 0f;
            return Physics.Raycast(new Vector3(lowest.x, 12f, lowest.z), Vector3.down, out RaycastHit hit, 25f, ~0, QueryTriggerInteraction.Ignore)
                ? lowest.y - hit.point.y
                : 0f;
        }

        /// <summary>
        /// Deterministic step entrypoint used by Update and QA verification.
        /// </summary>
        public void StepSimulation(float dt)
        {
            if (dt < 0f) dt = 0f;
            animTimer += dt;

            // Evening and storm: walk home along anchor -> stair foot -> stair top, then go inside (hidden).
            // Morning: come out of the door and walk back. Never scaled down (playtest 30 Nov).
            // A river-stage approach keeps the villager out and away from the door while it lasts.
            bool mustBeHome = false, hurry = false;
            bool approaching = approachPhase != ApproachPhase.None;
            bool wantHome = !approaching && WantsHome(out mustBeHome, out hurry);
            float prevAway = awayProgress;
            if (!HasHomePath() || mustBeHome || dt <= 0f)
            {
                awayProgress = wantHome ? 1f : 0f;
            }
            else
            {
                float metresPerSec = hurry ? StormWalkSpeed : WalkSpeed;
                awayProgress = Mathf.MoveTowards(awayProgress, wantHome ? 1f : 0f, dt * metresPerSec / homePathLength);
            }
            if (awayProgress != prevAway) walkingHomeward = awayProgress > prevAway;

            bool shouldShow = approaching || awayProgress < 0.999f;
            SetVisualsActive(shouldShow);
            if (!shouldShow) return;

            if (role == AmbientNpcRole.Washer || role == AmbientNpcRole.Fisher) TickVillagerHelp(dt);

            transform.localScale = new Vector3(baseUniformScale, baseUniformScale, baseUniformScale);
            SetPropsShown(!IsWalking);

            AnimationClip wanted = animTimer < talkUntil && oneShotClip != null ? oneShotClip : SelectActiveClip();
            if (graphInitialized && wanted != graphClip) SetupPlayableGraph(wanted);

            if (graphInitialized && clipPlayable.IsValid())
            {
                float speed = subBehavior == AmbientNpcSubBehavior.KidChaser ? 1.25f : 1.0f;
                clipPlayable.SetTime(ComputeClipTime(speed));
            }

            if (approachPhase != ApproachPhase.None) StepApproach(dt);
            else if (IsWalking) ApplyWalkTransform();
            else ApplyAnchoredTransform(animTimer + phaseOffset);
        }

        /// <summary>True while the villager walks: home or back, or over to the player for a river line.</summary>
        public bool IsWalking => approachPhase == ApproachPhase.Out || approachPhase == ApproachPhase.Back
            || (awayProgress > 0.001f && awayProgress < 0.999f);

        /// <summary>False while the villager is inside the house; nobody to talk to or hit then.</summary>
        public bool IsShown => visualsActive;

        // Evening leave time is staggered per villager so the kampung empties over about half an hour of game time.
        private float Stagger
        {
            get
            {
                float s = Mathf.Sin(anchorWorldPos.x * 12.9898f + anchorWorldPos.z * 78.233f) * 43758.5453f;
                return (s - Mathf.Floor(s)) * 0.5f;
            }
        }

        private bool WantsHome(out bool mustBeHome, out bool hurry)
        {
            mustBeHome = false;
            hurry = false;
            if (KaliQuestManager.Instance != null && KaliQuestManager.Instance.KeepVisible(groupId)) return false;

            // Warung Madura is open 24 hours (Wesley 30 Nov): the es teh seller only closes up during a flood.
            if (TryGetComponent(out KaliNpcInteractable shop) && shop.isEsTehSeller)
            {
                RiverGameManager flood = RiverGameManager.Instance;
                hurry = flood != null && flood.isMonsoonStorm;
                return hurry;
            }

            KaliDayNightCycle cycle = KaliDayNightCycle.Instance;
            if (cycle != null)
            {
                float h = cycle.CurrentHour;
                // Everyone is inside from 20:09 until 05:36 (also after the player sleeps through the night).
                if (h >= NightDeadline || h < MorningStart) { mustBeHome = true; return true; }
                // A villager with a long way home sets off early enough to be inside by the deadline.
                float walkHours = HasHomePath() ? homePathLength / WalkSpeed / Mathf.Max(1f, cycle.dayLengthSeconds) * 24f : 0f;
                float leave = Mathf.Min(EveningLeave + Stagger, NightDeadline - walkHours - 0.1f);
                if (h >= leave || h < MorningStart + Stagger) return true;
            }

            RiverGameManager gm = RiverGameManager.Instance;
            if (gm != null && gm.isMonsoonStorm && (role == AmbientNpcRole.Kids || role == AmbientNpcRole.Washer))
            {
                hurry = true;
                return true;
            }
            return false;
        }

        // Nearest kampung house within reach, found once from its stair colliders (Rumah_Tangga, all house prefabs).
        private bool HasHomePath()
        {
            if (homeSearched) return homePathLength > 0.5f;
            homeSearched = true;
            homePathLength = 0f;

            var stairs = new System.Collections.Generic.Dictionary<Transform, (Vector3 foot, Vector3 top)>();
            foreach (BoxCollider box in FindObjectsOfType<BoxCollider>())
            {
                if (!box.name.StartsWith("Rumah_Tangga", StringComparison.Ordinal) || box.transform.parent == null) continue;
                Vector3 p = box.transform.TransformPoint(box.center);
                Transform house = box.transform.parent;
                if (!stairs.TryGetValue(house, out var s)) s = (p, p);
                if (p.y < s.foot.y) s.foot = p;
                if (p.y > s.top.y) s.top = p;
                stairs[house] = s;
            }

            // Es teh sellers live in their warung: at closing time they step inside it.
            bool seller = TryGetComponent(out KaliNpcInteractable talk) && talk.isEsTehSeller;
            foreach (Transform t in seller ? FindObjectsOfType<Transform>() : Array.Empty<Transform>())
            {
                if (!t.name.Contains("warung_madura")) continue;
                Vector3 d = t.position - anchorWorldPos;
                d.y = 0f;
                if (d.sqrMagnitude > 7f * 7f) continue;
                homeFoot = homeDoor = new Vector3(t.position.x, anchorWorldPos.y, t.position.z);
                return SetHomePath(anchorWorldPos, homeFoot);
            }

            // Nearest house on the same bank that can be reached straight or with one detour point without
            // walking through another building; if none, the nearest one straight.
            var near = new System.Collections.Generic.List<(float d, Transform house, Vector3 foot, Vector3 top)>();
            foreach (var kv in stairs)
            {
                Vector3 d = kv.Value.foot - anchorWorldPos;
                d.y = 0f;
                if (d.sqrMagnitude < MaxHomeDistance * MaxHomeDistance && SameBank(anchorWorldPos, kv.Value.foot))
                    near.Add((d.sqrMagnitude, kv.Key, kv.Value.foot, kv.Value.top));
            }
            if (near.Count == 0) return false;
            near.Sort((a, b) => a.d.CompareTo(b.d));
            for (int i = 0; i < near.Count && i < 8; i++)
            {
                Vector3 foot = near[i].foot + Vector3.up * 0.05f, top = near[i].top + Vector3.up * 0.05f;
                if (!WalkBlocked(anchorWorldPos, foot, near[i].house))
                {
                    homeFoot = foot; homeDoor = top;
                    return SetHomePath(anchorWorldPos, foot, top);
                }
                if (TryDetour(anchorWorldPos, foot, near[i].house, out Vector3 via))
                {
                    homeFoot = foot; homeDoor = top;
                    return SetHomePath(anchorWorldPos, via, foot, top);
                }
            }
            homeFoot = near[0].foot + Vector3.up * 0.05f;
            homeDoor = near[0].top + Vector3.up * 0.05f;
            return SetHomePath(anchorWorldPos, homeFoot, homeDoor);
        }

        private bool SetHomePath(params Vector3[] pts)
        {
            homePath = pts;
            homePathLength = 0f;
            for (int i = 1; i < pts.Length; i++) homePathLength += Vector3.Distance(pts[i - 1], pts[i]);
            return homePathLength > 0.5f;
        }

        // One corner point to the side of the straight line with both legs clear.
        private bool TryDetour(Vector3 from, Vector3 to, Transform house, out Vector3 via)
        {
            Vector3 side = Vector3.Cross(Vector3.up, to - from);
            side.y = 0f;
            side = side.sqrMagnitude > 0.0001f ? side.normalized : Vector3.right;
            // corner at a third, half or two thirds of the way, 1.5 to 12 m to either side
            foreach (float k in new[] { 1.5f, -1.5f, 3f, -3f, 6f, -6f, 9f, -9f, 12f, -12f })
            foreach (float along in new[] { 0.5f, 0.33f, 0.67f })
            {
                via = Vector3.Lerp(from, to, along) + side * k;
                if (RiverMath.IsInRiver(via) && !RiverMath.IsInRiver(from)) continue;
                if (Physics.Raycast(via + Vector3.up * 6f, Vector3.down, out RaycastHit g, 12f, ~0, QueryTriggerInteraction.Ignore))
                {
                    Bounds gb = g.collider.bounds;
                    if (gb.size.x < 20f && gb.size.z < 20f) continue;   // standing on a roof or a prop, not the ground
                    via.y = g.point.y + 0.02f;
                }
                if (!WalkBlocked(from, via, house) && !WalkBlocked(via, to, house)) return true;
            }
            via = to;
            return false;
        }

        // Home is on the villager's own bank: nobody wades across the river to get home.
        private static bool SameBank(Vector3 a, Vector3 b)
        {
            float SideOf(Vector3 p)
            {
                float mapX = p.x / RiverMath.MapScale + RiverMath.WorldW * 0.5f;
                float mapY = p.z / RiverMath.MapScale + RiverMath.WorldH * 0.5f;
                return Mathf.Sign(mapX - RiverMath.RiverCenterMapX(mapY));
            }
            return SideOf(a) == SideOf(b);
        }

        // Body-height sweep along the straight walk. Ground, terrain and the bank (any collider wider than 25 m),
        // villagers and the target house itself do not count.
        private bool WalkBlocked(Vector3 from, Vector3 to, Transform house)
        {
            Vector3 a = from + Vector3.up * 1.0f, b = to + Vector3.up * 1.0f;
            Vector3 dir = b - a;
            float len = dir.magnitude;
            if (len < 0.1f) return false;
            foreach (RaycastHit h in Physics.SphereCastAll(a, 0.3f, dir / len, len, ~0, QueryTriggerInteraction.Ignore))
            {
                Bounds hb = h.collider.bounds;
                if (hb.size.x > 25f || hb.size.z > 25f) continue;
                if (h.distance < 0.8f) continue;   // props right at the villager's own spot
                if ((house != null && h.collider.transform.IsChildOf(house)) || h.collider.GetComponentInParent<KaliAmbientNpc>() != null) continue;
                return true;
            }
            return false;
        }

        private void ApplyWalkTransform()
        {
            float d = awayProgress * homePathLength;
            Vector3 from = homePath[0], to = homePath[homePath.Length - 1];
            float u = 1f;
            for (int i = 1; i < homePath.Length; i++)
            {
                float leg = Vector3.Distance(homePath[i - 1], homePath[i]);
                from = homePath[i - 1]; to = homePath[i];
                if (d <= leg || i == homePath.Length - 1) { u = leg > 0.01f ? Mathf.Clamp01(d / leg) : 1f; break; }
                d -= leg;
            }
            Vector3 pos = Vector3.Lerp(from, to, u);

            // Follow the bank and steps under the straight line, but never climb onto a roof or a wall.
            if (Physics.Raycast(new Vector3(pos.x, pos.y + 1.2f, pos.z), Vector3.down, out RaycastHit hit, 3.5f, ~0, QueryTriggerInteraction.Ignore)
                && hit.point.y < pos.y + 0.7f && hit.collider.GetComponentInParent<KaliAmbientNpc>() == null)
            {
                pos.y = hit.point.y;
            }
            pos.y += Mathf.Abs(Mathf.Sin(animTimer * WalkStepRate)) * 0.035f;

            Vector3 dir = (walkingHomeward ? to - from : from - to);
            dir.y = 0f;
            Quaternion rot = dir.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(dir.normalized, Vector3.up) : transform.rotation;
            transform.SetPositionAndRotation(pos, Quaternion.Slerp(transform.rotation, rot, 0.25f));
        }

        // Fishing rods, bins and tubs stay at the spot while the villager walks.
        private void SetPropsShown(bool shown)
        {
            if (propsShown == shown) return;
            propsShown = shown;
            if (propRoot != null) propRoot.gameObject.SetActive(shown);
            if (rodPivot != null) rodPivot.gameObject.SetActive(shown);
        }

        /// <summary>Plays talkClip once (its full length), then the ambient clip resumes.</summary>
        public void PlayTalk() => PlayOnce(talkClip);

        /// <summary>Plays angryClip once (talkClip when there is none), then the ambient clip resumes.</summary>
        public void PlayAngry() => PlayOnce(angryClip != null ? angryClip : talkClip);

        private void PlayOnce(AnimationClip clip)
        {
            if (clip == null) return;
            oneShotClip = clip;
            talkUntil = animTimer + clip.length;
        }

        private double ComputeClipTime(float speed)
        {
            if (animTimer < talkUntil) return activeClipLength - (talkUntil - animTimer);
            if (poseClip != null && subBehavior == AmbientNpcSubBehavior.KidJettyJumper)
            {
                // Clip plays once, in step with the procedural jump arc; holds its last frame.
                float cyc = (animTimer + phaseOffset) % JumperCycle;
                return Mathf.Clamp(cyc - JumperClipStart, 0f, activeClipLength - 1f / 30f);
            }
            return ((animTimer * speed) + phaseOffset) % activeClipLength;
        }

        private void Update()
        {
            if (!Application.isPlaying) return;
            StepSimulation(Time.deltaTime);
            TickRiverStageWatch();
        }

        // Static watcher (runs from every villager's Update, real work at most once a second):
        // on a new river stage, or now and then when the player stands near a villager, send the nearest one over.
        private void TickRiverStageWatch()
        {
            if (!Application.isPlaying || approacher != null) return;
            float now = Time.time; // scaled time: the shop/pause (timeScale 0) must not burn the timers
            if (now < nextScanAt) return;
            nextScanAt = now + 1f;

            RiverGameManager gm = RiverGameManager.Instance;
            if (gm == null || gm.State != KaliGameState.Playing || gm.isMonsoonStorm) return;
            if (!talkHooked)
            {
                talkHooked = true;
                KaliNpcInteractable.OnSpoke += (_, __) => lastTalkAt = Time.time;
            }

            int stage = KaliNpcDialogue.RiverStage(gm);
            // First frame or a restart that dropped the stage: remember it silently.
            if (stageSeen < 0 || stage < stageSeen)
            {
                stageSeen = stage;
                nextNudgeAt = now + NudgeInterval;
                return;
            }

            if (now < nextApproachAt) return;
            bool stageUp = stage > stageSeen;
            bool nudge = now >= nextNudgeAt && now - lastTalkAt >= QuietBeforeNudge;
            if (!stageUp && !nudge) return;

            Vector3 playerPos;
            if (!TryPlayerOnFoot(out playerPos)) return;
            KaliAmbientNpc pick = NearestEligible(playerPos, stage);
            if (pick == null) return;

            // The stage counts as announced only once a line is actually said (see StepApproach).
            // An abort leaves it pending, so another villager can try after the 60 s cooldown.
            nextNudgeAt = now + NudgeInterval;
            pick.BeginApproach(stage, now);
        }

        private void BeginApproach(int stage, float now)
        {
            approacher = this;
            approachPhase = ApproachPhase.Out;
            approachPost = transform.position;
            approachStage = stage;
            approachUntil = now + ApproachTimeout;
            approachStuck = 0f;
            transform.localScale = new Vector3(baseUniformScale, baseUniformScale, baseUniformScale);
            SetPropsShown(false);
        }

        // Out: walk to the player. Talk: face them and say one line. Back: walk home, then stop being the approacher.
        private void StepApproach(float dt)
        {
            float now = Time.time; // scaled time: a paused game must not expire the approach
            RiverGameManager gm = RiverGameManager.Instance;
            if (gm == null || gm.State == KaliGameState.Title || gm.State == KaliGameState.Ended)
            {
                FinishApproach(now);
                ApplyAnchoredTransform(animTimer + phaseOffset);
                return;
            }
            if (gm.State == KaliGameState.Paused || dt <= 0f) return; // menu or shop holds every phase in place

            Vector3 playerPos;
            if (approachPhase != ApproachPhase.Back
                && (gm.isMonsoonStorm || now > approachUntil || !TryPlayerOnFoot(out playerPos)
                    || Flat(playerPos - transform.position).magnitude > ApproachLeave
                    || Mathf.Abs(playerPos.y - transform.position.y) > ApproachMaxRise
                    || WasHit()))
            {
                approachPhase = ApproachPhase.Back; // player swam/boarded/fell, storm, timeout, too far, or hit us: walk home
            }

            if (approachPhase == ApproachPhase.Back)
            {
                if (Flat(approachPost - transform.position).magnitude <= 0.15f)
                {
                    FinishApproach(now);
                    ApplyAnchoredTransform(animTimer + phaseOffset);
                    return;
                }
                if (StepToward(approachPost, 0f, dt)) approachStuck = 0f;
                else approachStuck += dt;
                if (approachStuck >= BackStuckSeconds)
                {
                    transform.position = approachPost; // last resort: the way home stays blocked
                    FinishApproach(now);
                    ApplyAnchoredTransform(animTimer + phaseOffset);
                    return;
                }
                FaceTowards(approachPost, dt);
                return;
            }

            if (!TryPlayerOnFoot(out playerPos))
            {
                approachPhase = ApproachPhase.Back;
                return;
            }

            if (approachPhase == ApproachPhase.Out)
            {
                if (Flat(playerPos - transform.position).magnitude <= ApproachGap + ApproachEpsilon)
                {
                    approachPhase = ApproachPhase.Talk;
                    approachUntil = now + ApproachTalkSeconds;
                    KaliNpcInteractable talk = TalkCache();
                    string line = talk != null ? KaliNpcDialogue.PickRiver(talk.npcName, approachStage) : null;
                    if (line != null)
                    {
                        talk.Say(line, ApproachTalkSeconds); // notify: a normal talk
                        AdoptRiverStage(approachStage);      // announced only now, once a line really fired
                    }
                }
                else if (!StepToward(playerPos, ApproachGap, dt))
                {
                    approachPhase = ApproachPhase.Back; // water, a wall or a roof in the way
                    return;
                }
            }

            FaceTowards(playerPos, dt);
        }

        // Pukul or geprek mid-approach: nobody stays chatty after that.
        private bool WasHit()
        {
            KaliHitStagger stagger = GetComponent<KaliHitStagger>();
            return stagger != null && (stagger.IsStaggering || stagger.IsSquashed);
        }

        private void FinishApproach(float now)
        {
            approachPhase = ApproachPhase.None;
            approachUntil = 0f;
            if (approacher == this) approacher = null;
            nextApproachAt = now + ApproachCooldown;
            SetPropsShown(true);
        }

        // One walking step toward a target; false when the next spot is water or blocked (never walk into a wall).
        private bool StepToward(Vector3 target, float stopAt, float dt)
        {
            Vector3 from = transform.position;
            Vector3 delta = Flat(target - from);
            float dist = delta.magnitude;
            float travel = dist - stopAt;
            if (travel <= ApproachEpsilon) return true;
            float step = Mathf.Min(travel, WalkSpeed * dt);
            if (step <= 0f) return true;
            Vector3 next = from + delta / dist * step;
            if (RiverMath.IsInRiver(next)) return false;
            next.y = GroundOrKeep(next, from.y);
            // A one-frame step (~2 cm) is under WalkBlocked's 0.1 m floor, so sweep a short look-ahead instead.
            if (WalkBlocked(from, from + delta / dist * Mathf.Min(1.2f, travel + 0.3f), null)) return false;
            transform.position = next;
            return true;
        }

        // Same ground ray the walk home uses; a hit on a roof, a villager or the player keeps the current height.
        private static float GroundOrKeep(Vector3 pos, float fromY)
        {
            if (Physics.Raycast(new Vector3(pos.x, fromY + 1.2f, pos.z), Vector3.down, out RaycastHit hit, 3.5f, ~0, QueryTriggerInteraction.Ignore)
                && hit.point.y <= fromY + 0.7f
                && hit.collider.GetComponentInParent<KaliAmbientNpc>() == null
                && hit.collider.GetComponentInParent<KaliRiverSweeper.Player.KaliPlayerController>() == null)
            {
                return hit.point.y;
            }
            return fromY;
        }

        private void FaceTowards(Vector3 target, float dt)
        {
            Vector3 d = Flat(target - transform.position);
            if (d.sqrMagnitude < 0.0001f) return;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(d.normalized, Vector3.up), 1f - Mathf.Exp(-10f * dt));
        }

        private static KaliAmbientNpc NearestEligible(Vector3 playerPos, int stage)
        {
            KaliAmbientNpc best = null;
            float bestDist = ApproachRange;
            foreach (KaliAmbientNpc npc in FindObjectsOfType<KaliAmbientNpc>())
            {
                if (!npc.CanApproach(stage)) continue;
                float d = Flat(npc.transform.position - playerPos).magnitude;
                if (d < bestDist && Mathf.Abs(playerPos.y - npc.transform.position.y) <= ApproachMaxRise && npc.LineToPlayerClear(playerPos)) { bestDist = d; best = npc; }
            }
            return best;
        }

        // A villager is only worth waking up when the straight line to the player crosses no water and no wall.
        private bool LineToPlayerClear(Vector3 playerPos)
        {
            Vector3 from = transform.position;
            Vector3 flat = Flat(playerPos - from);
            float dist = flat.magnitude;
            if (dist < 0.5f) return true;
            for (float walked = 1f; walked < dist; walked += 1f)
            {
                if (RiverMath.IsInRiver(from + flat / dist * walked)) return false;
            }
            float reach = dist - 1.2f; // stop short of the player: their own collider is not a wall
            return reach <= 0f || !WalkBlocked(from, from + flat / dist * reach, null);
        }

        // Standard walking adults only: not seated fishers, not the es teh seller, not petugas, not mid-hit.
        private bool CanApproach(int stage)
        {
            if (!IsShown || IsWalking || approachPhase != ApproachPhase.None) return false;
            if (subBehavior != AmbientNpcSubBehavior.Standard || role == AmbientNpcRole.Kids) return false;
            KaliNpcInteractable talk = TalkCache();
            if (talk == null || talk.isEsTehSeller || talk.hitOnly) return false;
            KaliHitStagger stagger = GetComponent<KaliHitStagger>();
            if (stagger != null && (stagger.IsStaggering || stagger.IsSquashed)) return false;
            return KaliNpcDialogue.HasRiver(talk.npcName, stage);
        }

        private KaliNpcInteractable TalkCache()
        {
            if (talkCache == null) talkCache = GetComponent<KaliNpcInteractable>();
            return talkCache;
        }

        private static bool TryPlayerOnFoot(out Vector3 pos)
        {
            pos = Vector3.zero;
            KaliRiverSweeper.Player.KaliPlayerController pc = PlayerOnFoot();
            if (pc == null || pc.isInBoat || pc.isSwimming || pc.IsAboardExcavator || pc.IsAboardTruk) return false;
            pos = pc.transform.position;
            return !RiverMath.IsInRiver(pos);
        }

        private static KaliRiverSweeper.Player.KaliPlayerController PlayerOnFoot()
        {
            if (cachedPlayer == null) cachedPlayer = FindObjectOfType<KaliRiverSweeper.Player.KaliPlayerController>();
            return cachedPlayer;
        }

        private static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v;
        }

        private void LateUpdate()
        {
            if (!Application.isPlaying || !visualsActive) return;
            ApplyBonePostureOffsets(forceApply: false);
        }

        private void CacheComponents()
        {
            if (cachedAnimator == null)
            {
                cachedAnimator = GetComponent<Animator>();
            }
            if (cachedAnimator != null)
            {
                cachedAnimator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
                cachedAnimator.applyRootMotion = false;
            }

            if (cachedRenderers == null || cachedRenderers.Length == 0)
            {
                cachedRenderers = GetComponentsInChildren<Renderer>(true);
            }
            if (propBlock == null)
            {
                propBlock = new MaterialPropertyBlock();
            }

            if (spineBone == null)
            {
                spineBone = transform.Find("VillagerRig/Hips/Spine");
                chestBone = transform.Find("VillagerRig/Hips/Spine/Chest");
                leftUpperLeg = transform.Find("VillagerRig/Hips/LeftUpperLeg");
                leftLowerLeg = transform.Find("VillagerRig/Hips/LeftUpperLeg/LeftLowerLeg");
                leftFoot = transform.Find("VillagerRig/Hips/LeftUpperLeg/LeftLowerLeg/LeftFoot");
                rightUpperLeg = transform.Find("VillagerRig/Hips/RightUpperLeg");
                rightLowerLeg = transform.Find("VillagerRig/Hips/RightUpperLeg/RightLowerLeg");
                rightFoot = transform.Find("VillagerRig/Hips/RightUpperLeg/RightLowerLeg/RightFoot");
                leftUpperArm = transform.Find("VillagerRig/Hips/Spine/Chest/LeftShoulder/LeftUpperArm");
                leftLowerArm = transform.Find("VillagerRig/Hips/Spine/Chest/LeftShoulder/LeftUpperArm/LeftLowerArm");
                rightUpperArm = transform.Find("VillagerRig/Hips/Spine/Chest/RightShoulder/RightUpperArm");
                rightLowerArm = transform.Find("VillagerRig/Hips/Spine/Chest/RightShoulder/RightUpperArm/RightLowerArm");
            }

            if (rodPivot != null)
            {
                if (!hasRodBaseRot)
                {
                    rodBaseLocalRot = rodPivot.localRotation;
                    hasRodBaseRot = true;
                }
                if (rodTip == null) rodTip = rodPivot.Find("Rod_Tip");
                if (rodLine == null) rodLine = rodPivot.Find("Rod_Line");
                if (rodBobber == null) rodBobber = rodPivot.Find("Rod_Bobber");
            }
        }

        // Body (skinned) and its accessory (under Head) get tint + palette; props stay untouched.
        private void ApplyClothingTint()
        {
            if (cachedRenderers == null || propBlock == null) return;
            Transform head = transform.Find(HeadPath);
            for (int i = 0; i < cachedRenderers.Length; i++)
            {
                Renderer r = cachedRenderers[i];
                if (r == null || !(r is SkinnedMeshRenderer || (head != null && r.transform.IsChildOf(head)))) continue;
                r.GetPropertyBlock(propBlock);
                propBlock.SetColor(BaseColorId, clothingTint);
                propBlock.SetColor(ColorId, clothingTint);
                if (paletteTexture != null) propBlock.SetTexture(BaseMapId, paletteTexture);
                r.SetPropertyBlock(propBlock);
            }
        }

        private AnimationClip SelectActiveClip()
        {
            if (IsWalking && walkClip != null) return walkClip;
            if (IsWalking && idleClip != null) return idleClip; // upright base; legs and arms swing on top
            if (poseClip != null) return poseClip;
            if (subBehavior == AmbientNpcSubBehavior.KidChaser && carryBinClip != null)
            {
                return carryBinClip;
            }
            if (idleClip != null) return idleClip;
            if (carryBinClip != null) return carryBinClip;
            return throwTrashClip;
        }

        private void SampleBasePoseForCleanStart()
        {
            AnimationClip clip = SelectActiveClip();
            if (clip != null)
            {
                float len = Mathf.Max(0.1f, clip.length);
                clip.SampleAnimation(gameObject, phaseOffset % len);
            }
            hasAppliedBonePose = false;
        }

        private void SetupPlayableGraph(AnimationClip clip)
        {
            DestroyPlayableGraph();
            graphClip = clip;
            if (cachedAnimator == null || clip == null) return;

            activeClipLength = Mathf.Max(0.1f, clip.length);
            playableGraph = PlayableGraph.Create("KALI_Npc_" + gameObject.GetInstanceID());
            playableGraph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);

            AnimationPlayableOutput output = AnimationPlayableOutput.Create(playableGraph, "NpcAnim", cachedAnimator);
            clipPlayable = AnimationClipPlayable.Create(playableGraph, clip);
            clipPlayable.SetSpeed(0.0);
            clipPlayable.SetTime(phaseOffset % activeClipLength);

            output.SetSourcePlayable(clipPlayable);
            playableGraph.Play();
            graphInitialized = true;
        }

        private void DestroyPlayableGraph()
        {
            if (playableGraph.IsValid())
            {
                playableGraph.Destroy();
            }
            graphInitialized = false;
        }

        private void SetVisualsActive(bool active)
        {
            if (visualsActive == active) return;
            visualsActive = active;

            if (cachedRenderers != null)
            {
                for (int i = 0; i < cachedRenderers.Length; i++)
                {
                    if (cachedRenderers[i] != null) cachedRenderers[i].enabled = active;
                }
            }

            if (cachedAnimator != null)
            {
                cachedAnimator.enabled = active;
            }

            if (propRoot != null) propRoot.gameObject.SetActive(active);
            if (rodPivot != null) rodPivot.gameObject.SetActive(active);
            propsShown = active;
        }

        private void ApplyAnchoredTransform(float t)
        {
            Vector3 pos = anchorWorldPos;
            Quaternion rot = anchorWorldRot;
            float castLift = 0f;

            switch (subBehavior)
            {
                case AmbientNpcSubBehavior.SeatedFisher:
                {
                    pos.y -= 0.42f;
                    float sway = Mathf.Sin(t * 1.15f) * 2.2f;
                    rot *= Quaternion.Euler(Mathf.Sin(t * 0.9f) * 1.5f, sway, 0f);
                    if (rodPivot != null && hasRodBaseRot)
                    {
                        float castCycle = ((t * 0.12f) + 0.35f) % 1f;
                        float castPitch = 0f;
                        if (castCycle > 0.88f)
                        {
                            castLift = Mathf.Sin(((castCycle - 0.88f) / 0.12f) * Mathf.PI);
                            castPitch = -castLift * 14f;
                        }
                        else
                        {
                            castPitch = Mathf.Sin(t * 1.8f) * 2.2f;
                        }
                        if (poseClip == null) rodPivot.localRotation = rodBaseLocalRot * Quaternion.Euler(castPitch, 0f, 0f);
                    }
                    break;
                }

                case AmbientNpcSubBehavior.StandingFisher:
                {
                    pos.y += Mathf.Sin(t * 1.6f) * 0.012f;
                    rot *= Quaternion.Euler(Mathf.Sin(t * 1.1f) * 1.8f, Mathf.Sin(t * 0.7f) * 3.5f, 0f);
                    if (rodPivot != null && hasRodBaseRot)
                    {
                        float castCycle = ((t * 0.11f) + 0.35f) % 1f;
                        float castPitch = 0f;
                        if (castCycle > 0.86f)
                        {
                            castLift = Mathf.Sin(((castCycle - 0.86f) / 0.14f) * Mathf.PI);
                            castPitch = -castLift * 16f;
                        }
                        else
                        {
                            castPitch = Mathf.Sin(t * 1.6f) * 2.4f;
                        }
                        if (poseClip == null) rodPivot.localRotation = rodBaseLocalRot * Quaternion.Euler(castPitch, 0f, 0f);
                    }
                    break;
                }

                case AmbientNpcSubBehavior.CrouchedWasher:
                {
                    pos.y -= 0.215f;
                    float scrub = Mathf.Sin(t * 4.4f);
                    pos.y += Mathf.Abs(scrub) * 0.012f;
                    rot *= Quaternion.Euler(4f + scrub * 3.0f, 0f, Mathf.Cos(t * 2.2f) * 2.0f);
                    break;
                }

                case AmbientNpcSubBehavior.KidWader:
                {
                    float splashHop = Mathf.Abs(Mathf.Sin(t * 3.2f)) * 0.11f;
                    float waterBaseY = GetSafeShallowFloorY(anchorWorldPos.y);
                    pos.y = waterBaseY + splashHop;
                    rot *= Quaternion.Euler(Mathf.Sin(t * 3.2f) * 5f, Mathf.Sin(t * 1.9f) * 16f, Mathf.Cos(t * 3.2f) * 5f);
                    break;
                }

                case AmbientNpcSubBehavior.KidChaser:
                {
                    float omega = 1.45f;
                    float angle = t * omega;
                    float arc = Mathf.Sin(angle);
                    float side = Mathf.Cos(angle);
                    Vector3 axis = chaseAxisWorld.sqrMagnitude > 0.001f ? chaseAxisWorld.normalized : Vector3.forward;
                    Vector3 perp = Vector3.Cross(Vector3.up, axis).normalized;
                    const float ovalHalfWidth = 0.18f;
                    Vector3 offset = axis * (arc * chaseRadius) + perp * (side * ovalHalfWidth);
                    float strideHop = Mathf.Abs(Mathf.Sin(t * 5.2f)) * 0.08f;
                    pos = anchorWorldPos + offset;
                    pos.y = GetSafeShallowFloorY(anchorWorldPos.y) + strideHop;

                    Vector3 moveDir = axis * (side * chaseRadius) - perp * (arc * ovalHalfWidth);
                    if (moveDir.sqrMagnitude > 0.0001f)
                    {
                        rot = Quaternion.LookRotation(moveDir.normalized, Vector3.up) * Quaternion.Euler(4f, 0f, Mathf.Sin(t * 5.2f) * 5f);
                    }
                    break;
                }

                case AmbientNpcSubBehavior.KidJettyJumper:
                {
                    float u = (t % JumperCycle) / JumperCycle;
                    float waterY = GetSafeShallowFloorY(jumpWaterPos.y);
                    Vector3 splashTarget = new Vector3(jumpWaterPos.x, waterY, jumpWaterPos.z);
                    Vector3 toWater = splashTarget - anchorWorldPos;
                    toWater.y = 0f;
                    Quaternion faceWaterRot = toWater.sqrMagnitude > 0.001f
                        ? Quaternion.LookRotation(toWater.normalized, Vector3.up)
                        : anchorWorldRot;
                    Quaternion faceJettyRot = toWater.sqrMagnitude > 0.001f
                        ? Quaternion.LookRotation(-toWater.normalized, Vector3.up)
                        : anchorWorldRot;

                    if (u < 0.36f)
                    {
                        float hop = Mathf.Abs(Mathf.Sin((u / 0.36f) * Mathf.PI * 3f)) * 0.08f;
                        pos = anchorWorldPos + new Vector3(0f, hop, 0f);
                        rot = faceWaterRot;
                    }
                    else if (u < 0.54f)
                    {
                        float j = (u - 0.36f) / 0.18f;
                        pos = Vector3.Lerp(anchorWorldPos, splashTarget, j);
                        pos.y += Mathf.Sin(j * Mathf.PI) * 0.85f;
                        rot = faceWaterRot * Quaternion.Euler(j * 16f, 0f, 0f);
                    }
                    else if (u < 0.80f)
                    {
                        float s = (u - 0.54f) / 0.26f;
                        pos = splashTarget + new Vector3(0f, Mathf.Abs(Mathf.Sin(s * Mathf.PI * 4f)) * 0.09f, 0f);
                        rot = faceWaterRot * Quaternion.Euler(0f, Mathf.Sin(s * Mathf.PI * 2f) * 28f, 0f);
                    }
                    else
                    {
                        float c = (u - 0.80f) / 0.20f;
                        pos = Vector3.Lerp(splashTarget, anchorWorldPos, Mathf.SmoothStep(0f, 1f, c));
                        pos.y += Mathf.Sin(c * Mathf.PI) * 0.45f;
                        rot = faceJettyRot;
                    }
                    break;
                }

                default:
                {
                    pos.y += Mathf.Sin(t * 1.4f) * 0.01f;
                    rot *= Quaternion.Euler(Mathf.Sin(t * 1.8f) * 1.8f, Mathf.Sin(t * 0.9f) * 7.5f, 0f);
                    break;
                }
            }

            transform.SetPositionAndRotation(pos, rot);

            if (subBehavior == AmbientNpcSubBehavior.SeatedFisher || subBehavior == AmbientNpcSubBehavior.StandingFisher)
            {
                UpdateFishingLineAndBobber(t, castLift);
            }
        }

        private void UpdateFishingLineAndBobber(float t, float castLift)
        {
            if (rodTip == null || rodLine == null || rodBobber == null) return;

            RiverGameManager gm = RiverGameManager.Instance;
            float waterY = gm != null ? gm.currentWaterLevelY : -0.17f;

            Vector3 tipWorld = rodTip.position;
            float restBobberY = Mathf.Clamp(waterY + Mathf.Sin(t * 2.3f) * 0.012f, -0.35f, tipWorld.y - 0.35f);
            float castBobberY = Mathf.Max(restBobberY, tipWorld.y - 0.65f);
            float bobberY = castLift > 0.001f ? Mathf.Lerp(restBobberY, castBobberY, castLift) : restBobberY;

            Vector3 bobberWorld = new Vector3(tipWorld.x, bobberY, tipWorld.z);
            float lineDist = Mathf.Max(0.25f, tipWorld.y - bobberWorld.y);
            float npcScale = Mathf.Max(0.25f, transform.localScale.y);

            rodLine.position = (tipWorld + bobberWorld) * 0.5f;
            rodLine.rotation = Quaternion.identity;
            rodLine.localScale = new Vector3(0.008f, (lineDist / npcScale) * 0.5f, 0.008f);

            rodBobber.position = bobberWorld;
            rodBobber.rotation = Quaternion.identity;
        }

        private float GetSafeShallowFloorY(float bakedFloorY)
        {
            RiverGameManager gm = RiverGameManager.Instance;
            if (gm == null) return bakedFloorY;
            float minWadingFloor = gm.currentWaterLevelY - 0.38f;
            return Mathf.Max(bakedFloorY, minWadingFloor);
        }

        private void ApplyBonePostureOffsets(bool forceApply)
        {
            if (IsWalking)
            {
                if (walkClip == null) ApplyWalkCycle(forceApply);
                return;
            }
            // Role clip already holds the pose; offsets are fallback only when it is missing.
            if (poseClip != null) return;
            if (subBehavior == AmbientNpcSubBehavior.SeatedFisher)
            {
                ApplyBoneDelta(leftUpperLeg, SeatedUpperLegOffset, ref lastLeftUpperLegRot, forceApply);
                ApplyBoneDelta(rightUpperLeg, SeatedUpperLegOffset, ref lastRightUpperLegRot, forceApply);
                ApplyBoneDelta(leftLowerLeg, SeatedLowerLegOffset, ref lastLeftLowerLegRot, forceApply);
                ApplyBoneDelta(rightLowerLeg, SeatedLowerLegOffset, ref lastRightLowerLegRot, forceApply);
                hasAppliedBonePose = true;
            }
            else if (subBehavior == AmbientNpcSubBehavior.CrouchedWasher)
            {
                ApplyBoneDelta(leftUpperLeg, CrouchUpperLegOffset, ref lastLeftUpperLegRot, forceApply);
                ApplyBoneDelta(rightUpperLeg, CrouchUpperLegOffset, ref lastRightUpperLegRot, forceApply);
                ApplyBoneDelta(leftLowerLeg, CrouchLowerLegOffset, ref lastLeftLowerLegRot, forceApply);
                ApplyBoneDelta(rightLowerLeg, CrouchLowerLegOffset, ref lastRightLowerLegRot, forceApply);
                ApplyBoneDelta(leftFoot, CrouchFootOffset, ref lastLeftFootRot, forceApply);
                ApplyBoneDelta(rightFoot, CrouchFootOffset, ref lastRightFootRot, forceApply);
                ApplyBoneDelta(spineBone, CrouchSpineOffset, ref lastSpineRot, forceApply);
                ApplyBoneDelta(chestBone, CrouchChestOffset, ref lastChestRot, forceApply);

                float scrub = Mathf.Sin((animTimer + phaseOffset) * 4.4f);
                if (leftUpperArm != null) leftUpperArm.localRotation = LeftArmRestRot * Quaternion.Euler(0f, 0f, 38f + scrub * 8f);
                if (rightUpperArm != null) rightUpperArm.localRotation = RightArmRestRot * Quaternion.Euler(0f, 0f, -38f + scrub * 8f);
                if (leftLowerArm != null) leftLowerArm.localRotation = Quaternion.Euler(0f, 0f, 36f + scrub * 10f);
                if (rightLowerArm != null) rightLowerArm.localRotation = Quaternion.Euler(0f, 0f, -36f + scrub * 10f);
                hasAppliedBonePose = true;
            }
            else if (subBehavior == AmbientNpcSubBehavior.KidChaser)
            {
                float swing = Mathf.Sin((animTimer + phaseOffset) * 5.2f) * 26f;
                if (leftUpperArm != null) leftUpperArm.localRotation = LeftArmRestRot * Quaternion.Euler(0f, 0f, swing);
                if (rightUpperArm != null) rightUpperArm.localRotation = RightArmRestRot * Quaternion.Euler(0f, 0f, swing);
                if (leftLowerArm != null) leftLowerArm.localRotation = Quaternion.Euler(0f, 0f, 34f);
                if (rightLowerArm != null) rightLowerArm.localRotation = Quaternion.Euler(0f, 0f, -34f);
            }
            else if (subBehavior == AmbientNpcSubBehavior.ChatterBinCarrier)
            {
                if (leftUpperArm != null) leftUpperArm.localRotation = LeftArmRestRot * Quaternion.Euler(0f, 0f, 22f);
                if (rightUpperArm != null) rightUpperArm.localRotation = RightArmRestRot * Quaternion.Euler(0f, 0f, -22f);
                if (leftLowerArm != null) leftLowerArm.localRotation = Quaternion.Euler(0f, 0f, 54f);
                if (rightLowerArm != null) rightLowerArm.localRotation = Quaternion.Euler(0f, 0f, -54f);
            }
        }

        // Procedural stride over the upright idle clip: legs swing opposite, arms counter-swing, knees bend on the lift.
        private void ApplyWalkCycle(bool forceApply)
        {
            float phase = animTimer * WalkStepRate;
            float swing = Mathf.Sin(phase) * 26f;
            ApplyBoneDelta(leftUpperLeg, Quaternion.Euler(-swing, 0f, 0f), ref lastLeftUpperLegRot, forceApply);
            ApplyBoneDelta(rightUpperLeg, Quaternion.Euler(swing, 0f, 0f), ref lastRightUpperLegRot, forceApply);
            ApplyBoneDelta(leftLowerLeg, Quaternion.Euler(Mathf.Max(0f, swing) * 1.3f, 0f, 0f), ref lastLeftLowerLegRot, forceApply);
            ApplyBoneDelta(rightLowerLeg, Quaternion.Euler(Mathf.Max(0f, -swing) * 1.3f, 0f, 0f), ref lastRightLowerLegRot, forceApply);
            if (leftUpperArm != null) leftUpperArm.localRotation = LeftArmRestRot * Quaternion.Euler(0f, 0f, swing * 0.8f);
            if (rightUpperArm != null) rightUpperArm.localRotation = RightArmRestRot * Quaternion.Euler(0f, 0f, swing * 0.8f);
            hasAppliedBonePose = true;
        }

        private void ApplyBoneDelta(Transform bone, Quaternion localOffset, ref Quaternion lastWritten, bool forceApply)
        {
            if (bone == null) return;
            if (!forceApply && hasAppliedBonePose && Mathf.Abs(Quaternion.Dot(bone.localRotation, lastWritten)) >= 0.9999f)
            {
                return;
            }
            Quaternion next = bone.localRotation * localOffset;
            bone.localRotation = next;
            lastWritten = next;
        }

        // Washers and fishers say they help lift bundles now and then, only while the Regu Warga crew is working.
        private float crewSpeakTimer = -1f; // -1 until started; the first line comes at a random time so villagers do not speak together

        private void TickVillagerHelp(float dt)
        {
            RiverGameManager gm = RiverGameManager.Instance;
            if (dt <= 0f || gm == null || !gm.CrewActive) return;
            if (crewSpeakTimer < 0f) crewSpeakTimer = UnityEngine.Random.Range(0f, 15f);
            crewSpeakTimer -= dt;
            if (crewSpeakTimer > 0f) return;
            crewSpeakTimer = UnityEngine.Random.Range(15f, 25f);
            if (TryGetComponent(out KaliNpcInteractable talker)) talker.Speak("Aku bantu angkat, Nak!");
        }
    }
}
