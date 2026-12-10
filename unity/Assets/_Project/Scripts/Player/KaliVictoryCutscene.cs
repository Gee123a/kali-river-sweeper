using System;
using System.Collections;
using System.Collections.Generic;
using KaliRiverSweeper.Core;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace KaliRiverSweeper.Player
{
    /// <summary>
    /// Wesley 6 Dec: the TrueSdgVictory cutscene. Plays before the SDG report: the clean river from above, Pak RT walks
    /// up and hands over the Medali Pahlawan Kali, then a stranger called Life runs in and asks for help at
    /// the beach (the bridge to the next group's game, Reef Rescue). Shot in third person like a film; a villager copy
    /// stands in for the player, who only has first-person arms. [Spasi] or click goes to the next line, [Enter] skips it all.
    /// It builds everything at runtime: its own camera, copies of two villagers, the medal and a letterbox canvas,
    /// and removes them again before the report shows.
    /// The same class plays the opening (RunOpening) when a new game starts: Ivan comes home and Pak RT tells him why.
    /// </summary>
    public sealed class KaliVictoryCutscene : MonoBehaviour
    {
        public static bool IsPlaying { get; private set; }

        private const string MedalResource = "PF_Env_MedaliPahlawan";
        private const float GoldenHour = 16.2f;
        private const float MorningHour = 8.4f;
        private const float CharsPerSecond = 42f;

        // Frame time with hitches clipped, so a long frame (loading, alt-tab) does not jump a whole shot.
        private static float Dt => Mathf.Min(Time.unscaledDeltaTime, 0.05f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            RiverGameManager.EndingCutscene = Begin;
            RiverGameManager.OpeningCutscene = PlayOpening;
        }

        /// <summary>Plays the cutscene again without ending the run (menu KALI/Debug). False when it cannot start.</summary>
        public static bool PlayPreview() => Application.isPlaying && Begin(GameEnding.TrueSdgVictory, null);

        /// <summary>The homecoming scene a new game opens with (also menu KALI/Debug). False when it cannot start.</summary>
        public static bool PlayOpening() => Application.isPlaying && Launch(true, null);

        private static bool Begin(GameEnding ending, Action done) => ending == GameEnding.TrueSdgVictory && Launch(false, done);

        private static bool Launch(bool opening, Action done)
        {
            if (IsPlaying) return false;
            KaliPlayerController player = FindObjectOfType<KaliPlayerController>();
            Camera playerCam = player != null ? player.GetComponentInChildren<Camera>() : null;
            if (playerCam == null) return false;

            KaliVictoryCutscene cs = FindObjectOfType<KaliVictoryCutscene>(true);
            bool fromScene = cs != null;
            if (!fromScene)
            {
                cs = new GameObject("KALI_VictoryCutscene").AddComponent<KaliVictoryCutscene>();
            }
            else
            {
                cs.gameObject.SetActive(true);
                cs.enabled = true;
            }
            cs.destroyOnFinish = !fromScene;
            cs.finished = false;
            cs.hiddenCanvases.Clear();
            cs.hiddenPlayerRenderers.Clear();
            cs.hiddenNpcs.Clear();
            cs.actors.Clear();
            cs.player = player;
            cs.playerCam = playerCam;
            cs.done = done;
            cs.opening = opening;
            cs.hour = opening ? MorningHour : GoldenHour;
            IsPlaying = true;
            cs.routine = cs.StartCoroutine(opening ? cs.RunOpening() : cs.Run());
            return true;
        }

        [Header("Player TPP Actor (Baked by MapJsonImporter)")]
        [SerializeField] private GameObject playerTppPrefab;
        [SerializeField] private Texture2D playerPalette;
        [SerializeField] private AnimationClip playerIdleClip;
        [SerializeField] private AnimationClip playerTalkClip;

        // ---------------- state ----------------

        private KaliPlayerController player;
        private CharacterController playerBody;
        private Camera playerCam;
        private Camera cam;
        private Action done;
        private Coroutine routine;
        private bool finished;
        private bool destroyOnFinish = true;
        private bool opening;            // the homecoming scene at the start of a new game, not the victory
        private float hour = GoldenHour; // time of day held while the scene plays
        private Canvas uiCanvas;

        private readonly List<Canvas> hiddenCanvases = new List<Canvas>();
        private readonly List<Renderer> hiddenPlayerRenderers = new List<Renderer>();
        private readonly List<KaliWaypointChevrons> hiddenGuides = new List<KaliWaypointChevrons>();
        private readonly List<GameObject> hiddenNpcs = new List<GameObject>();
        private readonly List<Actor> actors = new List<Actor>();

        private Font heading, subhead, mono;
        private Image fade, barTop, barBottom;
        private Text barLabel, barTitle, hint;
        private RectTransform subtitle, speakerTag;
        private Text speakerText, lineText, nextText;
        private RectTransform endCard;
        private CanvasGroup endGroup;
        private Text endLabel, endTitle, endSub;

        // stage: where the player stands and the direction the scene is played in
        private Vector3 eye, feet, fwd, right;
        private float groundY;

        // ---------------- actors ----------------

        private sealed class Actor
        {
            public Transform root;
            public Animator animator;
            public AnimationClip idle, talk;
            public PlayableGraph graph;
            public AnimationMixerPlayable mixer;
            public AnimationClipPlayable playable, previous; // the clip now, and the one fading out under it
            public AnimationClip current, previousClip;
            public float clipTime, previousTime;
            public float blend = 1f, blendTime = 0.25f; // 0..1 from previous to current
            public float rate = 1f;   // clip playback speed (walk and run clips are matched to the move speed)
            public float previousRate = 1f;
            public Coroutine turn;   // a turn on the spot still running
            public Transform hips, lUpLeg, rUpLeg, lLowLeg, rLowLeg, lUpArm, rUpArm;
            public float walk;       // 0 = standing, 1 = full stride
            public float phase;
            public float stride = 1.2f;
            public float swing = 26f;
            public Transform head;
            // Wesley 10 Dec: arms that can reach for a point (both hands on the medal ribbon) and a bow (the hero
            // lowers his head to have the medal put on). Both are laid over the clip in LateUpdate.
            public Transform chest, lLoArm, rLoArm, lGrip, rGrip;
            public Vector3 reachL, reachR;
            public float reach, bow;

            // Wesley 7 Dec: clips cross-fade (standing -> walking -> standing) instead of snapping from one pose to the
            // next. fade 0 = cut (the first pose of a shot).
            public void Play(AnimationClip clip, float fade = 0.25f)
            {
                if (clip == null || clip == current || animator == null) return;
                if (!graph.IsValid())
                {
                    graph = PlayableGraph.Create("KALI_Cutscene_" + root.name);
                    graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                    AnimationPlayableOutput output = AnimationPlayableOutput.Create(graph, "Anim", animator);
                    mixer = AnimationMixerPlayable.Create(graph, 2);
                    output.SetSourcePlayable(mixer);
                    graph.Play();
                    fade = 0f;
                }
                // the clip now becomes the one fading out
                if (previous.IsValid()) { graph.Disconnect(mixer, 1); previous.Destroy(); }
                if (playable.IsValid())
                {
                    graph.Disconnect(mixer, 0);
                    previous = playable;
                    previousClip = current;
                    previousTime = clipTime;
                    previousRate = rate;
                    graph.Connect(previous, 0, mixer, 1);
                }
                current = clip;
                clipTime = 0f;
                rate = 1f;
                playable = AnimationClipPlayable.Create(graph, clip);
                playable.SetSpeed(0.0);
                graph.Connect(playable, 0, mixer, 0);
                blendTime = fade;
                blend = fade > 0f && previous.IsValid() ? 0f : 1f;
                Weights();
            }

            private void Weights()
            {
                float w = Mathf.SmoothStep(0f, 1f, blend);
                mixer.SetInputWeight(0, w);
                mixer.SetInputWeight(1, previous.IsValid() ? 1f - w : 0f);
            }

            public void Tick(float dt)
            {
                if (!graph.IsValid() || current == null) return;
                clipTime = (clipTime + dt * rate) % Mathf.Max(0.1f, current.length);
                playable.SetTime(clipTime);
                if (previous.IsValid() && previousClip != null)
                {
                    previousTime = (previousTime + dt * previousRate) % Mathf.Max(0.1f, previousClip.length);
                    previous.SetTime(previousTime);
                }
                if (blend < 1f) blend = blendTime > 0f ? Mathf.Min(1f, blend + dt / blendTime) : 1f;
                Weights();
                graph.Evaluate(0f);
            }

            public void Dispose()
            {
                if (graph.IsValid()) graph.Destroy();
                if (root != null) UnityEngine.Object.Destroy(root.gameObject);
            }
        }

        // ---------------- main flow ----------------

        private IEnumerator Run()
        {
            RiverGameManager gm = RiverGameManager.Instance;
            Setup(gm);

            KaliAmbientNpc rtSource = FindPakRt();
            FindGaitClips(rtSource);
            KaliAmbientNpc heroSource = playerTppPrefab != null ? null : FindVillager(rtSource);
            KaliAmbientNpc lifeSource = FindLifeBody(rtSource, heroSource);

            // Ivan in third person (SK_PlayerTPP + T_Villager_Palette_Ivan) when wired, falling back to a villager clone.
            Vector3 heroAt = feet;
            Actor hero = playerTppPrefab != null
                ? MakeHeroFromPlayerTpp(heroAt, fwd, rtSource != null ? rtSource : lifeSource)
                : MakeActor(heroSource, heroAt, fwd);

            // 1. establishing shot over the clean river
            float riverX = RiverX(feet.z);
            Vector3 craneFrom = new Vector3(riverX - 6f, groundY + 18f, feet.z - 30f);
            Vector3 craneTo = new Vector3(riverX + 2f, groundY + 9f, feet.z - 10f);
            Vector3 lookFrom = new Vector3(riverX, groundY, feet.z + 14f);
            Vector3 lookTo = new Vector3(Mathf.Lerp(riverX, feet.x, 0.6f), groundY + 1f, feet.z + 4f);
            Place(craneFrom, lookFrom);
            yield return Fade(1f, 0f, 1.2f);
            Title("BAB TERAKHIR", "KALI BERSIH KEMBALI");
            yield return Move(craneFrom, craneTo, lookFrom, lookTo, 5.5f);
            yield return Fade(0f, 1f, 0.6f);
            Title(null, null);

            // 2. wide side shot: Pak RT walks up to the hero
            Vector3 rtEnd = heroAt + fwd * 1.6f;
            Vector3 rtStart = heroAt + fwd * 8f + right * 1.0f;
            Actor rt = MakeActor(rtSource, rtStart, -fwd);
            Vector3 between = heroAt + fwd * 0.8f + Vector3.up * 1.0f;
            Vector3 sideFrom = Clear(between, heroAt + fwd * 3.5f + right * 6.5f + Vector3.up * 1.9f);
            Vector3 sideTo = Clear(between, heroAt + fwd * 1.2f + right * 4.6f + Vector3.up * 1.5f);
            Place(sideFrom, heroAt + fwd * 3f + Vector3.up * 1f);
            yield return Fade(1f, 0f, 0.7f);
            if (rt != null)
            {
                StartCam(MoveRoutine(sideFrom, sideTo, heroAt + fwd * 3f + Vector3.up * 1f, between, 5f));
                yield return Walk(rt, rtStart, rtEnd, 1.35f);
                FaceTowards(rt, heroAt);
            }

            // 3. Pak RT speaks: over the hero's shoulder, then the reverse onto the hero
            string rtName = "Pak RT Agus";
            OverShoulder(hero, rt, 1f);
            yield return Say(rt, rtName, "Nak! Lihat kalinya... jernih lagi. Ikan-ikan sudah kembali.");
            OverShoulder(rt, hero, -1f);
            yield return Say(rt, rtName, "Gunung sampah itu sudah tidak ada. Warga bisa tidur tenang walau hujan deras.");
            OverShoulder(hero, rt, 1f);
            yield return Say(rt, rtName, "Atas nama seluruh warga kampung, terimalah medali ini. Kamu pahlawan kali kami.");
            HideSubtitle();

            // 4. the medal goes round the hero's neck: side two-shot, then a slow push in
            GameObject medal = MakeMedal(rt);
            Vector3 medalShot = Clear(heroAt + fwd * 0.8f + Vector3.up * 1.15f, heroAt + fwd * 0.8f + right * 2.6f + Vector3.up * 1.45f);
            Place(medalShot, heroAt + fwd * 0.8f + Vector3.up * 1.15f);
            if (medal != null) yield return GiveMedal(medal, rt, hero);
            OverShoulder(hero, rt, 1f);
            yield return Say(rt, rtName, "Pakai dengan bangga, Nak. Kampung ini berutang padamu.");

            // 5. Life runs in from the side: wide shot of all three
            // she comes up from the riverbank (where the boat from the muara put her ashore), not out of the kampung
            Vector3 lifeEnd = heroAt + fwd * 0.9f + right * 1.5f;
            Vector3 lifeStart = lifeEnd + right * Mathf.Max(4f, DryReach(lifeEnd, right, 10f)) + fwd * 1.2f;
            Actor life = MakeLife(lifeSource, rtSource, lifeStart, -right);
            Vector3 wide = Clear(heroAt + fwd * 0.8f + Vector3.up * 1f, heroAt + fwd * 0.8f - right * 5.5f + Vector3.up * 2.1f);
            Place(wide, heroAt + fwd * 0.8f + right * 2.5f + Vector3.up * 0.9f);
            if (life != null)
            {
                life.stride = 1.9f;
                life.swing = 34f;
                FaceTowards(hero, lifeStart);
                StartCoroutine(Say(life, "???", "Permisi! Permisi! Tunggu sebentar!", false));
                yield return Walk(life, lifeStart, lifeEnd, 3f);
                FaceTowards(life, heroAt);
                FaceTowards(hero, lifeEnd);
                if (rt != null) FaceTowards(rt, lifeEnd);
            }

            string lifeName = "Life";
            OverShoulder(hero, life, 1f);
            yield return Say(life, "???", "Kamu yang membersihkan kali ini, kan? Beritanya sudah sampai ke pesisir.");
            OverShoulder(life, hero, -1f);
            yield return Say(life, lifeName, "Namaku Life, dari tim Reef Rescue. Semua sampah dari sungai-sungai kota bermuara ke pantai kami.");
            OverShoulder(hero, life, 1f);
            yield return Say(life, lifeName, "Karangnya tertutup plastik, penyu-penyu terjerat jaring. Kami membutuhkanmu di pantai.");
            if (rt != null) FaceTowards(rt, heroAt);
            Place(wide, heroAt + fwd * 1f + right * 0.6f + Vector3.up * 1.1f);
            yield return Say(rt, rtName, "Pergilah, Nak. Kali ini sudah aman, kami warga yang akan menjaganya.");
            yield return Say(life, lifeName, "Ayo! Perahu kami menunggu di muara.");
            HideSubtitle();

            // 6. the hero and Life walk off together; the camera rises behind them, then the end card
            // toward the water and downstream, to the boat at the muara; they stop at the bank, not in the river
            Vector3 exitDir = right;
            Vector3 heroExit = heroAt + exitDir * Mathf.Max(4f, DryReach(heroAt, exitDir, 13f)) + fwd * 0.4f;
            Vector3 lifeExit = lifeEnd + exitDir * Mathf.Max(4f, DryReach(lifeEnd, exitDir, 12f));
            CranePath(heroAt + Vector3.up * 1f, heroAt - exitDir * 3.5f + fwd * 0.5f + Vector3.up * 1.8f,
                heroAt - exitDir * 4.5f + fwd * 0.5f + Vector3.up * 5.5f, fwd, out Vector3 craneA, out Vector3 craneB);
            Place(craneA, heroAt + exitDir * 6f + Vector3.up * 1f);
            StartCam(MoveRoutine(craneA, craneB, heroAt + exitDir * 6f + Vector3.up * 1f, heroAt + exitDir * 14f, 4.5f));
            // Pak RT heads back home the way he came (out of the frame) instead of staying with his head poking
            // into the bottom of the rising shot
            if (rt != null) StartCoroutine(Walk(rt, rt.root.position, rtStart, 1.2f));
            if (life != null) StartCoroutine(Walk(life, lifeEnd, lifeExit, 1.45f));
            if (hero != null) StartCoroutine(Walk(hero, heroAt, heroExit, 1.4f));
            yield return Wait(3.2f);
            yield return Fade(0f, 1f, 1.2f);
            yield return EndCard();
            Finish();
        }

        // ---------------- opening: Ivan comes home ----------------

        // Wesley 6 Dec: plays when a new game starts. Ivan comes back from the city, sees the trash mountain at the
        // Pintu Air, and Pak RT Agus walks up from across the kampung to tell him what happened since his father died.
        private IEnumerator RunOpening()
        {
            RiverGameManager gm = RiverGameManager.Instance;
            Setup(gm);

            KaliAmbientNpc rtSource = FindPakRt();
            FindGaitClips(rtSource);
            KaliAmbientNpc heroSource = playerTppPrefab != null ? null : FindVillager(rtSource);
            const string rtName = "Pak RT Agus";
            const string ivanName = "Ivan";
            // Pak RT is off at the far end of the road until he walks up, not standing in the first shot
            if (rtSource != null && rtSource.gameObject.activeSelf) { rtSource.gameObject.SetActive(false); hiddenNpcs.Add(rtSource.gameObject); }

            // 0. title card on black
            SetCard("KAMPUNG KALI · MUSIM KEMARAU", "PULANG KAMPUNG", "Setelah bertahun-tahun merantau, Ivan kembali dari kota.");
            yield return ShowCard(4.5f);

            // 1. Ivan walks in along the open stretch beside the stage and stops where the run starts
            Vector3 heroAt = feet;
            Vector3 heroStart = feet + fwd * 0.9f + right * 9f;
            Actor hero = playerTppPrefab != null
                ? MakeHeroFromPlayerTpp(heroStart, -right, rtSource)
                : MakeActor(heroSource, heroStart, -right);
            Vector3 walkCam = Clear(heroAt + Vector3.up * 1.2f, heroAt - right * 2.2f + fwd * 2.6f + Vector3.up * 1.5f);
            Place(walkCam, heroStart + Vector3.up * 1.4f);
            if (hero != null) StartCam(Track(hero, walkCam));
            Title("PAGI HARI", "KAMPUNG KALI");
            yield return Fade(1f, 0f, 1.2f);
            if (hero != null) yield return Walk(hero, heroStart, heroAt, 1.3f);
            Title(null, null);

            // 2. he stops and looks down the river: over his shoulder toward the Pintu Air
            Vector3 mountain = GunungCentre();
            Vector3 toMountain = Vector3.ProjectOnPlane(mountain - heroAt, Vector3.up).normalized;
            if (hero != null)
            {
                FaceTowards(hero, mountain);
                Vector3 head = HeadPos(hero);
                Vector3 side = Vector3.Cross(Vector3.up, toMountain);
                StartCam(Hold());
                Place(Clear(head, head - toMountain * 1.7f + side * 0.55f + Vector3.up * 0.15f), head + toMountain * 25f - Vector3.up * 0.6f);
                yield return Say(hero, ivanName, "Kalinya... kenapa jadi cokelat begini? Baunya sampai ke jalan.");
                HideSubtitle();
            }

            // 3. the reveal: the trash mountain choking the Pintu Air
            yield return Fade(0f, 1f, 0.5f);
            Vector3 g = mountain + Vector3.up * 5f;
            Vector3 back = Vector3.ProjectOnPlane(heroAt - mountain, Vector3.up).normalized;
            Vector3 revealFrom = Clear(g, g + back * 62f + Vector3.up * 24f);
            Vector3 revealTo = Clear(g, g + back * 44f + Vector3.up * 14f);
            Place(revealFrom, g);
            Title("PINTU AIR · HILIR KALI", "GUNUNG SAMPAH");
            yield return Fade(1f, 0f, 0.8f);
            yield return Move(revealFrom, revealTo, g + Vector3.up * 2f, g, 6f);
            Title(null, null);
            yield return Fade(0f, 1f, 0.5f);

            // 4. from far across the kampung, Pak RT comes walking up
            // as far down the road as it stays open, dry ground (the stage only promises 8 m)
            float far = 8f;
            foreach (float d in new[] { 20f, 16f, 13f, 10f })
                if (LineScore(heroAt, fwd, d, groundY) >= 0.95f) { far = d; break; }
            Vector3 rtStart = heroAt + fwd * far + right * 1f;
            Vector3 rtEnd = heroAt + fwd * 1.6f;
            Actor rt = MakeActor(rtSource, rtStart, -fwd);
            if (hero != null) FaceTowards(hero, rtStart);
            Vector3 farCam = Clear(heroAt + Vector3.up * 1.3f, heroAt - fwd * 2.4f - right * 0.9f + Vector3.up * 1.7f);
            Place(farCam, rtStart + Vector3.up * 1.2f);
            yield return Fade(1f, 0f, 0.6f);
            if (rt != null)
            {
                StartCam(Track(rt, farCam));
                StartCoroutine(Say(rt, "???", "Ivan? Ivan! Itu kamu, Nak?", false));
                yield return Walk(rt, rtStart, rtEnd, 1.35f);
                FaceTowards(rt, heroAt);
                if (hero != null) FaceTowards(hero, rtEnd);
            }

            // 5. the conversation, shot / reverse shot
            OverShoulder(hero, rt, 1f);
            yield return Say(rt, rtName, "Lama tidak jumpa, Ivan. Sudah besar kamu sekarang.");
            OverShoulder(rt, hero, -1f);
            yield return Say(hero, ivanName, "Pak RT Agus! Apa kabar, Pak? Kampung kita... kenapa jadi seperti ini?");
            OverShoulder(hero, rt, 1f);
            yield return Say(rt, rtName, "Seperti yang kamu lihat, Nak. Sejak ayahmu berpulang, sampah di desa ini tidak ada lagi yang mengurus.");
            yield return Say(rt, rtName, "Dulu ayahmu yang memimpin kerja bakti tiap Minggu. Sekarang sampahnya menumpuk jadi gunung di Pintu Air.");
            OverShoulder(rt, hero, -1f);
            yield return Say(rt, rtName, "Kalau musim hujan datang dan pintu airnya tersumbat, air kali naik. Kampung kita bisa tenggelam.");
            yield return Say(hero, ivanName, "Ayah selalu bilang, kali ini nadi kampung kita. Biar aku yang membersihkannya, Pak. Untuk Ayah.");
            OverShoulder(hero, rt, 1f);
            yield return Say(rt, rtName, "Ayahmu pasti bangga. Serok sampahnya dari kali, pilah, lalu setor ke Bank Sampah.");
            yield return Say(rt, rtName, "Sampah medis bawa ke Pos Medis, yang berbahaya ke Karantina. Jangan dibuang ke hilir, ya!");
            HideSubtitle();

            // 6. Ivan turns to the river; the camera rises behind him toward the Pintu Air, then the game title
            if (hero != null) FaceTowards(hero, mountain);
            // Wesley 7 Dec: the crane backs off as it rises, so Ivan stays in the bottom of the frame with the
            // mountain ahead of him, and it rises along a line with nothing in the way.
            Vector3 riseLook = heroAt + toMountain * 25f + Vector3.up * 0.5f;
            CranePath(heroAt + Vector3.up * 1.2f, heroAt - toMountain * 3f + Vector3.up * 1.8f, heroAt - toMountain * 9f + Vector3.up * 5.5f,
                Vector3.Cross(Vector3.up, toMountain), out Vector3 riseA, out Vector3 riseB);
            Place(riseA, heroAt + toMountain * 10f + Vector3.up * 1f);
            StartCam(MoveRoutine(riseA, riseB, heroAt + toMountain * 10f + Vector3.up * 1f, riseLook, 4.5f));
            yield return Wait(3.4f);
            yield return Fade(0f, 1f, 1f);
            SetCard("SEBELUM MUSIM HUJAN TIBA", "KALI", "Bersihkan sungai · selamatkan kampung");
            yield return ShowCard(3.5f);
            Finish();
        }

        // Middle of the trash mountain nodes still standing (the Pintu Air end of the river when none are left).
        private static Vector3 GunungCentre()
        {
            Vector3 sum = Vector3.zero;
            int n = 0;
            foreach (GunungNodeController node in FindObjectsOfType<GunungNodeController>())
            {
                sum += node.transform.position;
                n++;
            }
            return n > 0 ? sum / n : new Vector3(0f, 0f, -69f);
        }

        // Camera stays put and keeps the actor's head in frame.
        private IEnumerator Track(Actor a, Vector3 pos)
        {
            while (a != null && a.root != null)
            {
                Place(pos, HeadPos(a) - Vector3.up * 0.25f);
                yield return null;
            }
        }

        private void SetCard(string label, string title, string sub)
        {
            endLabel.text = label;
            endTitle.text = title;
            endSub.text = sub;
        }

        // Fades the card in over the black, holds it (Spasi cuts it short), then fades it away again.
        private IEnumerator ShowCard(float hold)
        {
            fade.color = Kalkir.Fade(Kalkir.Ink, 1f);
            for (float t = 0f; t < 0.8f; t += Dt) { endGroup.alpha = t / 0.8f; yield return null; }
            endGroup.alpha = 1f;
            for (float t = 0f; t < hold; t += Dt)
            {
                if (t > 0.6f && AdvancePressed()) break;
                yield return null;
            }
            for (float t = 0f; t < 0.6f; t += Dt) { endGroup.alpha = 1f - t / 0.6f; yield return null; }
            endGroup.alpha = 0f;
        }

        // Camera a little behind and beside 'from', looking at the head of 'at'. side = which shoulder (+1 right).
        private void OverShoulder(Actor from, Actor at, float side)
        {
            if (from == null || at == null) return;
            Vector3 a = from.root.position, b = at.root.position;
            Vector3 dir = Vector3.ProjectOnPlane(b - a, Vector3.up).normalized;
            Vector3 r = Vector3.Cross(Vector3.up, dir) * side;
            Vector3 pos = Clear(HeadPos(at), a - dir * 1.5f + r * 0.6f + Vector3.up * 1.55f);
            StartCam(Hold());
            Place(pos, HeadPos(at) - Vector3.up * 0.12f);
        }

        private static IEnumerator Hold() { yield break; }

        // A crane move from a to b that sees 'subject' all the way: tries the line as given, then shifted to either
        // side, and takes the first one with nothing (wall, post, roof, tree) between the two ends or in front of
        // the subject. Falls back to the given line pulled in by Clear().
        private void CranePath(Vector3 subject, Vector3 a, Vector3 b, Vector3 side, out Vector3 from, out Vector3 to)
        {
            // nearest to the planned line first: shifted sideways, then with a shorter pull-back (a building behind)
            foreach (float pull in new[] { 1f, 0.65f, 0.4f })
                foreach (float s in new[] { 0f, 1.5f, -1.5f, 3f, -3f, 5f, -5f, 7f, -7f })
                {
                    Vector3 bb = subject + (b - subject) * pull;
                    bb.y = b.y;
                    Vector3 pa = a + side * s, pb = bb + side * s;
                    if (!Blocked(subject, pa) && !Blocked(subject, pb) && !Blocked(pa, pb) && !PassesActor(pa, pb))
                    {
                        from = pa;
                        to = pb;
                        return;
                    }
                }
            from = Clear(subject, a);
            to = Clear(subject, b);
        }

        // True when the camera would pass through (or just over) one of the actors' heads or bodies on the way.
        private bool PassesActor(Vector3 p, Vector3 q)
        {
            foreach (Actor a in actors)
            {
                if (a == null || a.root == null) continue;
                Vector3 feetPos = a.root.position, head = HeadPos(a);
                for (float k = 0f; k <= 1.001f; k += 0.25f)
                {
                    Vector3 body = Vector3.Lerp(feetPos, head + Vector3.up * 0.3f, k);
                    Vector3 onPath = p + Vector3.Project(body - p, q - p);
                    float along = Vector3.Dot(onPath - p, q - p) / Mathf.Max(0.0001f, (q - p).sqrMagnitude);
                    if (along < 0f) onPath = p; else if (along > 1f) onPath = q;
                    if ((onPath - body).sqrMagnitude < 1.1f * 1.1f) return true;
                }
            }
            return false;
        }

        private bool Blocked(Vector3 p, Vector3 q)
        {
            Vector3 d = q - p;
            float len = d.magnitude;
            if (len < 0.01f) return false;
            if (Physics.SphereCast(p, CamRadius, d / len, out RaycastHit hit, len, ~0, QueryTriggerInteraction.Ignore)
                && !hit.transform.IsChildOf(transform) && !hit.transform.IsChildOf(player.transform))
                return true;
            Ray ray = new Ray(p, d / len);
            foreach (Bounds box in solidBounds)
            {
                Bounds grown = box;
                grown.Expand(CamRadius * 2f);
                if (grown.IntersectRay(ray, out float at) && at < len && !grown.Contains(p)) return true;
            }
            return false;
        }

        // Pulls a camera spot in toward what it films when a wall, roof or tree is in between.
        private static Vector3 Clear(Vector3 subject, Vector3 wanted)
        {
            Vector3 d = wanted - subject;
            float len = d.magnitude;
            if (len < 0.01f) return wanted;
            return Physics.SphereCast(subject, 0.3f, d / len, out RaycastHit hit, len, ~0, QueryTriggerInteraction.Ignore)
                ? subject + d / len * Mathf.Max(0.6f, hit.distance - 0.1f)
                : wanted;
        }

        private void Update()
        {
            if (!IsPlaying || finished) return;
            // hold the golden hour: the clock keeps running while the scene plays and would turn it to dusk
            if (KaliDayNightCycle.Instance != null) KaliDayNightCycle.Instance.SetHour(hour);
            for (int i = 0; i < actors.Count; i++) actors[i].Tick(Dt);
            if (SkipPressed()) Finish();
        }

        private void LateUpdate()
        {
            if (!IsPlaying || finished) return;
            for (int i = 0; i < actors.Count; i++)
            {
                Stride(actors[i]);
                Bow(actors[i]);
                Reach(actors[i]);
            }
            lateTick?.Invoke();
            // Wesley 7 Dec: the river looks the way the story says, whatever the run's real clarity is: brown in the
            // opening, clear in the victory. Set every frame, the game manager broadcasts its own value too.
            if (forcedClarity >= 0f) Shader.SetGlobalFloat(WaterClarityId, forcedClarity);
        }

        private static readonly int WaterClarityId = Shader.PropertyToID("_WaterClarity");
        private const float OpeningClarity = 0.05f; // brown sludge, the litter on the banks shows
        private const float VictoryClarity = 1f;    // clear teal, the litter on the banks is gone
        private float forcedClarity = -1f;
        private int? playerCamMask; // the player camera's culling mask while the cutscene blanks it

        // River trash for the film: drawn for the cutscene camera (not the hidden player camera); none at all in
        // the victory, where the river has been cleaned.
        private void StageRiver()
        {
            forcedClarity = opening ? OpeningClarity : VictoryClarity;
            Shader.SetGlobalFloat(WaterClarityId, forcedClarity);
            // Wesley 8 Dec: the player camera still renders under ours (depth 0 vs 50), and a second base camera
            // spoils SG_KaliWater's Scene Depth for the cutscene camera: the clear victory river came out brown with
            // one teal patch. It keeps rendering nothing (Camera.main stays valid for other scripts) until restored.
            if (playerCam != null && playerCamMask == null)
            {
                playerCamMask = playerCam.cullingMask;
                playerCam.cullingMask = 0;
            }
            KaliBundleField.ViewCamera = cam;
            KaliBundleField.Hidden = !opening;
            if (opening) return;
            foreach (RiverTrashItem item in FindObjectsOfType<RiverTrashItem>())
                foreach (Renderer r in item.GetComponentsInChildren<Renderer>())
                    if (r.enabled) { r.enabled = false; hiddenPlayerRenderers.Add(r); }
        }

        private void RestoreRiver()
        {
            forcedClarity = -1f;
            if (playerCam != null && playerCamMask != null) playerCam.cullingMask = playerCamMask.Value;
            playerCamMask = null;
            KaliBundleField.ViewCamera = null;
            KaliBundleField.Hidden = false;
            RiverGameManager gm = RiverGameManager.Instance;
            if (gm != null) Shader.SetGlobalFloat(WaterClarityId, gm.waterClarity);
        }

        // ---------------- setup and cleanup ----------------

        private void Setup(RiverGameManager gm)
        {
            if (gm != null) gm.SetWeather(false);
            // the real victory: the trash mountain is gone, so make sure no flattened stub is left in the shot
            if (!opening && done != null)
                foreach (GunungNodeController node in FindObjectsOfType<GunungNodeController>()) node.gameObject.SetActive(false);
            if (KaliDayNightCycle.Instance != null) KaliDayNightCycle.Instance.SetHour(hour);
            // the opening plays inside a live run: hold the clock (water, trash, timers) until it is over
            if (opening) Time.timeScale = 0f;

            player.enabled = false;       // no movement, no tools, no Esc pause
            playerBody = player.GetComponent<CharacterController>();
            if (playerBody != null && playerBody.enabled) playerBody.enabled = false; // or the stand-in stands on its capsule
            else playerBody = null;
            foreach (Renderer r in player.GetComponentsInChildren<Renderer>())
                if (r.enabled) { r.enabled = false; hiddenPlayerRenderers.Add(r); }
            // the guide chevrons and their "Bank Sampah · 34 m" label are game UI, not part of the film
            foreach (KaliWaypointChevrons guide in FindObjectsOfType<KaliWaypointChevrons>())
            {
                if (!guide.enabled) continue;
                guide.enabled = false;
                hiddenGuides.Add(guide);
                foreach (Renderer r in guide.GetComponentsInChildren<Renderer>())
                    if (r.enabled) { r.enabled = false; hiddenPlayerRenderers.Add(r); }
            }

            // Wesley 6 Dec: the scene is staged on dry kampung ground near Pak RT, wherever the player is (boat,
            // excavator, river). Every walk (Pak RT in, Life in, the two walking off) is checked to stay on land.
            KaliAmbientNpc rtHome = FindPakRt();
            // the opening is staged where the new run starts, so Ivan ends the scene about where the player stands
            Vector3 origin = rtHome != null && !opening ? rtHome.transform.position : player.transform.position;
            waterY = gm != null ? gm.currentWaterLevelY : float.NegativeInfinity;
            // Wesley 7 Dec: in the victory Life comes up from the river and leaves with Ivan for the boat at the muara,
            // so the side the scene opens onto faces the water (and downstream), never back toward Bank Sampah
            Vector3 lean = Vector3.zero;
            if (!opening)
            {
                Vector3 toRiver = new Vector3(RiverX(origin.z) - origin.x, 0f, 0f).normalized;
                lean = (toRiver + Vector3.back * 0.6f).normalized; // the river runs toward -Z, the muara
            }
            ChooseStage(origin, lean);
            eye = feet + Vector3.up * 1.6f;

            cam = new GameObject("CutsceneCamera").AddComponent<Camera>();
            cam.transform.SetParent(transform, false);
            cam.CopyFrom(playerCam);
            cam.depth = 50f; // above the player and menu cameras; they are left as they are
            cam.fieldOfView = 55f;
            CopyUrpSettings(playerCam, cam);
            StageRiver();
            CollectSolids();

            foreach (Canvas c in FindObjectsOfType<Canvas>())
                if (c.isRootCanvas && c.enabled && c.renderMode != RenderMode.WorldSpace) { c.enabled = false; hiddenCanvases.Add(c); }

            KaliHud hud = FindObjectOfType<KaliHud>(true);
            Font fallback = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            heading = hud != null && hud.headingFont != null ? hud.headingFont : fallback;
            subhead = hud != null && hud.subheadFont != null ? hud.subheadFont : heading;
            mono = hud != null && hud.monoFont != null ? hud.monoFont : fallback;
            BuildUi();
        }

        private static void CopyUrpSettings(Camera from, Camera to)
        {
            var src = from.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            if (src == null) return;
            var dst = to.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            if (dst == null) dst = to.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            dst.renderPostProcessing = src.renderPostProcessing;
            dst.antialiasing = src.antialiasing;
            dst.renderShadows = src.renderShadows;
        }

        private void Finish()
        {
            if (finished) return;
            finished = true;
            if (routine != null) StopCoroutine(routine);
            StopAllCoroutines();

            foreach (Actor a in actors) a.Dispose();
            actors.Clear();
            foreach (GameObject go in hiddenNpcs) if (go != null) go.SetActive(true);
            foreach (Renderer r in hiddenPlayerRenderers) if (r != null) r.enabled = true;
            foreach (KaliWaypointChevrons g in hiddenGuides) if (g != null) g.enabled = true;
            hiddenGuides.Clear();
            foreach (Canvas c in hiddenCanvases) if (c != null) c.enabled = true;
            if (playerBody != null) playerBody.enabled = true;
            if (player != null) player.enabled = true;
            if (cam != null) Destroy(cam.gameObject);
            RestoreRiver();
            ReleaseProbe();
            IsPlaying = false;
            if (opening && RiverGameManager.Instance != null && RiverGameManager.Instance.State == KaliGameState.Playing) Time.timeScale = 1f;

            // the report opens under our black card; fade the card away over it (the game is paused by now)
            done?.Invoke();
            StartCoroutine(FadeOutAndDie());
        }

        private IEnumerator FadeOutAndDie()
        {
            if (subtitle != null) subtitle.gameObject.SetActive(false);
            if (barTop != null) barTop.gameObject.SetActive(false);
            if (barBottom != null) barBottom.gameObject.SetActive(false);
            float a0 = fade != null ? fade.color.a : 0f;
            float a1 = endGroup != null ? endGroup.alpha : 0f;
            for (float t = 0f; t < 0.6f; t += Dt)
            {
                float k = 1f - t / 0.6f;
                if (fade != null) fade.color = Kalkir.Fade(Kalkir.Ink, a0 * k);
                if (endGroup != null) endGroup.alpha = a1 * k;
                yield return null;
            }
            if (destroyOnFinish)
            {
                Destroy(gameObject);
                yield break;
            }
            if (uiCanvas != null)
            {
                Destroy(uiCanvas.gameObject);
                uiCanvas = null;
            }
            enabled = false;
        }

        private void OnDestroy()
        {
            foreach (Actor a in actors) a.Dispose();
            if (finished) return;
            RestoreRiver();
            IsPlaying = false;
            if (opening && Application.isPlaying) Time.timeScale = 1f;
        }

        // ---------------- stage ----------------

        private float waterY;

        // Tries spots around 'origin' (Pak RT's place) and 12 headings, both sides. A stage counts when the hero's spot,
        // Pak RT's 8 m walk in, and Life's 13 m run in from the side (the same line the two walk off along) are all
        // open, dry land: no wall in the way, ground found, not in the river or under the water line, no steps.
        private void ChooseStage(Vector3 origin, Vector3 lean)
        {
            bool leaning = lean.sqrMagnitude > 0.01f;
            Vector3 baseFwd = Vector3.ProjectOnPlane(player.transform.forward, Vector3.up).normalized;
            if (baseFwd.sqrMagnitude < 0.01f) baseFwd = Vector3.forward;
            float best = -1f;
            feet = origin;
            groundY = GroundY(origin, origin.y);
            fwd = baseFwd;
            right = Vector3.Cross(Vector3.up, fwd);
            Vector3[] offsets = { Vector3.zero, new Vector3(3f, 0f, 0f), new Vector3(-3f, 0f, 0f), new Vector3(0f, 0f, 3f),
                new Vector3(0f, 0f, -3f), new Vector3(5f, 0f, 5f), new Vector3(-5f, 0f, 5f), new Vector3(5f, 0f, -5f), new Vector3(-5f, 0f, -5f) };
            foreach (Vector3 off in offsets)
            {
                Vector3 spot = origin + off;
                float y0 = GroundY(spot, float.NaN);
                if (float.IsNaN(y0) || !Dry(spot, y0)) continue;
                spot.y = y0;
                for (int i = 0; i < 12; i++)
                {
                    Vector3 f = Quaternion.Euler(0f, i * 30f, 0f) * baseFwd;
                    for (int side = 1; side >= -1; side -= 2)
                    {
                        Vector3 r = Vector3.Cross(Vector3.up, f) * side;
                        if (leaning && Vector3.Dot(r, lean) < 0.35f) continue;
                        // toward the river the ground runs out at the bank, so only the first metres must be dry
                        float score = LineScore(spot, f, 8.5f, y0) + LineScore(spot + f * 0.9f, r, leaning ? 6f : 13f, y0) + LineScore(spot, -r, 5f, y0) * 0.25f;
                        if (score > best) { best = score; feet = spot; groundY = y0; fwd = f; right = r; }
                        if (score >= 2.24f) return; // all three lines fully clear
                    }
                }
            }
            if (leaning && Vector3.Dot(right, lean) < 0f) right = -right;
        }

        // How far a walk can go along dir before it meets a wall, a step or the water's edge (the bank).
        private float DryReach(Vector3 from, Vector3 dir, float max)
        {
            float reach = 0f;
            if (Physics.SphereCast(from + Vector3.up * 1.2f, 0.35f, dir, out RaycastHit hit, max, ~0, QueryTriggerInteraction.Ignore))
                max = Mathf.Max(0f, hit.distance - 0.6f);
            for (float d = 0.5f; d <= max; d += 0.5f)
            {
                Vector3 p = from + dir * d;
                float y = GroundY(p, float.NaN);
                if (float.IsNaN(y) || Mathf.Abs(y - groundY) > 0.8f || !Dry(p, y)) break;
                reach = d;
            }
            return Mathf.Max(0f, reach - 0.4f);
        }

        // 1 when the whole line is open and dry, less for each blocked or wet sample along it.
        private float LineScore(Vector3 from, Vector3 dir, float length, float y0)
        {
            Vector3 chest = from + Vector3.up * 1.2f;
            if (Physics.SphereCast(chest, 0.35f, dir, out RaycastHit hit, length, ~0, QueryTriggerInteraction.Ignore))
                return hit.distance / length * 0.5f;
            int ok = 0, n = 0;
            for (float d = 1f; d <= length; d += 1f, n++)
            {
                Vector3 p = from + dir * d;
                float y = GroundY(p, float.NaN);
                if (!float.IsNaN(y) && Mathf.Abs(y - y0) < 0.8f && Dry(p, y)) ok++;
            }
            return n == 0 ? 0f : ok / (float)n;
        }

        private bool Dry(Vector3 p, float groundAt) => !RiverMath.IsInRiver(p) && groundAt > waterY + 0.25f;

        private static float RiverX(float worldZ)
        {
            float mapY = worldZ / RiverMath.MapScale + RiverMath.WorldH * 0.5f;
            return (RiverMath.RiverCenterMapX(mapY) - RiverMath.WorldW * 0.5f) * RiverMath.MapScale;
        }

        private static float GroundY(Vector3 at, float fallback)
        {
            return Physics.Raycast(at + Vector3.up * 3f, Vector3.down, out RaycastHit hit, 8f, ~0, QueryTriggerInteraction.Ignore)
                ? hit.point.y
                : fallback;
        }

        private Vector3 Flat(Vector3 p) => new Vector3(p.x, groundY, p.z);

        private static Vector3 HeadPos(Actor a) =>
            a.head != null ? a.head.position : a.root.position + Vector3.up * 1.6f;

        // ---------------- villagers ----------------

        private static KaliAmbientNpc FindPakRt()
        {
            foreach (KaliNpcInteractable npc in FindObjectsOfType<KaliNpcInteractable>())
                if (npc.npcName == "Pak RT Agus" && npc.GetComponent<KaliAmbientNpc>() != null) return npc.GetComponent<KaliAmbientNpc>();
            foreach (KaliAmbientNpc npc in FindObjectsOfType<KaliAmbientNpc>())
                if (npc.role == AmbientNpcRole.Chatter) return npc;
            return null;
        }

        // Any grown-up villager who just stands and chats, never one already cast (Pak RT, the hero).
        private static KaliAmbientNpc FindVillager(params KaliAmbientNpc[] not)
        {
            var pool = new List<KaliAmbientNpc>();
            foreach (KaliAmbientNpc npc in FindObjectsOfType<KaliAmbientNpc>())
            {
                if (Array.IndexOf(not, npc) >= 0 || npc.role != AmbientNpcRole.Chatter || npc.idleClip == null) continue;
                KaliNpcInteractable talk = npc.GetComponent<KaliNpcInteractable>();
                if (talk != null && (talk.hitOnly || talk.isEsTehSeller)) continue;
                pool.Add(npc);
            }
            return pool.Count > 0 ? pool[UnityEngine.Random.Range(0, pool.Count)] : null;
        }

        private const string LifePalette = "T_Villager_Palette_Life";

        // Life is a man: a grown villager body without a hat or hair piece of its own (bare or the caping body).
        private static KaliAmbientNpc FindLifeBody(params KaliAmbientNpc[] not)
        {
            KaliAmbientNpc caping = null;
            foreach (KaliAmbientNpc npc in FindObjectsOfType<KaliAmbientNpc>())
            {
                if (Array.IndexOf(not, npc) >= 0 || npc.role == AmbientNpcRole.Kids || npc.baseUniformScale < 0.9f) continue;
                KaliNpcInteractable talk = npc.GetComponent<KaliNpcInteractable>();
                if (talk != null && (talk.hitOnly || talk.isEsTehSeller)) continue;
                SkinnedMeshRenderer skin = npc.GetComponentInChildren<SkinnedMeshRenderer>(true);
                string body = skin != null && skin.sharedMesh != null ? skin.sharedMesh.name : string.Empty;
                if (body == "SK_VillagerNPC_Bare") return npc;
                if (body == "SK_VillagerNPC" && caping == null) caping = npc;
            }
            return caping != null ? caping : FindVillager(not);
        }

        private Actor MakeLife(KaliAmbientNpc body, KaliAmbientNpc clipsFrom, Vector3 at, Vector3 facing)
        {
            Actor a = MakeActor(body, at, facing);
            if (a == null) return null;
            // no fishing rod, carry bin, kerudung or hair bun from whoever lent the body
            foreach (Transform c in a.root.GetComponentsInChildren<Transform>(true))
            {
                string n = c.name;
                if (n.Contains("Hat_") || n.Contains("Hair_") || n.Contains("Rod") || n.Contains("Bobber") || n.Contains("Prop") || n.Contains("Bin") || n.Contains("Ember"))
                    c.gameObject.SetActive(false);
            }
            Texture2D palette = Resources.Load<Texture2D>(LifePalette);
            if (palette != null)
            {
                var block = new MaterialPropertyBlock();
                foreach (Renderer r in a.root.GetComponentsInChildren<Renderer>(true))
                {
                    r.GetPropertyBlock(block);
                    block.SetTexture("_BaseMap", palette);
                    r.SetPropertyBlock(block);
                }
            }
            a.root.localScale = Vector3.one;
            if (clipsFrom != null && clipsFrom.idleClip != null)
            {
                a.idle = clipsFrom.idleClip;
                a.talk = clipsFrom.talkClip != null ? clipsFrom.talkClip : clipsFrom.idleClip;
                a.current = null;
                a.Play(a.idle, 0f);
            }
            return a;
        }

        private Actor MakeActor(KaliAmbientNpc source, Vector3 at, Vector3 facing)
        {
            if (source == null) return null;
            if (source.gameObject.activeSelf && !hiddenNpcs.Contains(source.gameObject)) { source.gameObject.SetActive(false); hiddenNpcs.Add(source.gameObject); }

            // clone under an inactive holder so none of the villager scripts wake up, then strip them
            var holder = new GameObject("Holder");
            holder.SetActive(false);
            holder.transform.SetParent(transform, false);
            GameObject clone = Instantiate(source.gameObject, holder.transform);
            clone.SetActive(true);
            clone.name = "Cutscene_" + source.name;
            foreach (MonoBehaviour mb in clone.GetComponentsInChildren<MonoBehaviour>(true)) DestroyImmediate(mb);
            foreach (Collider c in clone.GetComponentsInChildren<Collider>(true)) DestroyImmediate(c);
            foreach (Rigidbody rb in clone.GetComponentsInChildren<Rigidbody>(true)) DestroyImmediate(rb);

            // the palette lives in a property block, which Instantiate does not copy
            Renderer[] from = source.GetComponentsInChildren<Renderer>(true);
            Renderer[] to = clone.GetComponentsInChildren<Renderer>(true);
            var block = new MaterialPropertyBlock();
            for (int i = 0; i < from.Length && i < to.Length; i++)
            {
                from[i].GetPropertyBlock(block);
                to[i].SetPropertyBlock(block);
                to[i].enabled = true;
            }
            if (source.paletteTexture != null)
                foreach (Renderer r in to)
                {
                    r.GetPropertyBlock(block);
                    if (!block.HasTexture("_BaseMap")) { block.SetTexture("_BaseMap", source.paletteTexture); r.SetPropertyBlock(block); }
                }

            clone.transform.SetParent(transform, true);
            Destroy(holder);
            Transform t = clone.transform;
            t.position = new Vector3(at.x, GroundY(at, groundY), at.z);
            t.rotation = Quaternion.LookRotation(facing, Vector3.up);
            t.localScale = source.transform.lossyScale; // this object sits at the origin with scale 1

            return BuildActor(clone.transform, source.idleClip, source.talkClip != null ? source.talkClip : source.idleClip);
        }

        private Actor MakeHeroFromPlayerTpp(Vector3 at, Vector3 facing, KaliAmbientNpc clipFallback)
        {
            GameObject clone = Instantiate(playerTppPrefab, transform);
            clone.name = "Cutscene_Ivan_PlayerTPP";
            clone.SetActive(true);
            foreach (MonoBehaviour mb in clone.GetComponentsInChildren<MonoBehaviour>(true)) DestroyImmediate(mb);
            foreach (Collider c in clone.GetComponentsInChildren<Collider>(true)) DestroyImmediate(c);
            foreach (Rigidbody rb in clone.GetComponentsInChildren<Rigidbody>(true)) DestroyImmediate(rb);

            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", Color.white);
            block.SetColor("_Color", Color.white);
            if (playerPalette != null) block.SetTexture("_BaseMap", playerPalette);
            foreach (Renderer r in clone.GetComponentsInChildren<Renderer>(true))
            {
                r.SetPropertyBlock(block);
                r.enabled = true;
            }

            Transform t = clone.transform;
            t.position = new Vector3(at.x, GroundY(at, groundY), at.z);
            t.rotation = Quaternion.LookRotation(facing, Vector3.up);
            t.localScale = Vector3.one;

            AnimationClip idle = playerIdleClip != null ? playerIdleClip : (clipFallback != null ? clipFallback.idleClip : null);
            AnimationClip talk = playerTalkClip != null ? playerTalkClip : (clipFallback != null && clipFallback.talkClip != null ? clipFallback.talkClip : idle);
            return BuildActor(t, idle, talk);
        }

        private Actor BuildActor(Transform t, AnimationClip idle, AnimationClip talk)
        {
            Animator anim = t.GetComponent<Animator>();
            if (anim == null) anim = t.gameObject.AddComponent<Animator>();
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            anim.applyRootMotion = false;
            // SK_VillagerNPC / SK_PlayerTPP clips target plain bone paths; a humanoid avatar folds the knees in Play Mode.
            anim.avatar = null;

            var actor = new Actor
            {
                root = t,
                animator = anim,
                idle = idle,
                talk = talk,
                hips = t.Find("VillagerRig/Hips"),
                lUpLeg = t.Find("VillagerRig/Hips/LeftUpperLeg"),
                rUpLeg = t.Find("VillagerRig/Hips/RightUpperLeg"),
                lLowLeg = t.Find("VillagerRig/Hips/LeftUpperLeg/LeftLowerLeg"),
                rLowLeg = t.Find("VillagerRig/Hips/RightUpperLeg/RightLowerLeg"),
                lUpArm = t.Find("VillagerRig/Hips/Spine/Chest/LeftShoulder/LeftUpperArm"),
                rUpArm = t.Find("VillagerRig/Hips/Spine/Chest/RightShoulder/RightUpperArm"),
                head = t.Find("VillagerRig/Hips/Spine/Chest/Neck/Head"),
                chest = t.Find("VillagerRig/Hips/Spine/Chest"),
            };
            if (actor.lUpArm != null) actor.lLoArm = actor.lUpArm.Find("LeftLowerArm");
            if (actor.rUpArm != null) actor.rLoArm = actor.rUpArm.Find("RightLowerArm");
            actor.lGrip = Grip(actor.lLoArm, "LeftHand", "Socket_LeftHand");
            actor.rGrip = Grip(actor.rLoArm, "RightHand", "Socket_RightHand");
            actor.Play(actor.idle);
            actors.Add(actor);
            return actor;
        }

        // Procedural walk on top of the idle pose: legs and arms swing in opposite pairs, knees bend on the way back.
        private static void Stride(Actor a)
        {
            if (a.walk <= 0.001f) return;
            float s = Mathf.Sin(a.phase) * a.swing * a.walk;
            float knee = Mathf.Max(0f, Mathf.Sin(a.phase + 1.2f)) * a.swing * 1.3f * a.walk;
            float kneeR = Mathf.Max(0f, Mathf.Sin(a.phase + 1.2f + Mathf.PI)) * a.swing * 1.3f * a.walk;
            if (a.lUpLeg != null) a.lUpLeg.localRotation *= Quaternion.Euler(s, 0f, 0f);
            if (a.rUpLeg != null) a.rUpLeg.localRotation *= Quaternion.Euler(-s, 0f, 0f);
            if (a.lLowLeg != null) a.lLowLeg.localRotation *= Quaternion.Euler(-knee, 0f, 0f);
            if (a.rLowLeg != null) a.rLowLeg.localRotation *= Quaternion.Euler(-kneeR, 0f, 0f);
            if (a.lUpArm != null) a.lUpArm.localRotation *= Quaternion.Euler(-s * 0.7f, 0f, 0f);
            if (a.rUpArm != null) a.rUpArm.localRotation *= Quaternion.Euler(s * 0.7f, 0f, 0f);
            if (a.hips != null) a.hips.position += Vector3.up * (Mathf.Abs(Mathf.Cos(a.phase)) * 0.04f * a.walk);
        }

        // JC's villager clips: Walk is paced for 1.25 m/s, Kid_Run for about 3 m/s at full size (Rigging/README).
        private const float WalkClipSpeed = 1.25f;
        private const float RunClipSpeed = 3f;
        private AnimationClip walkClip, runClip;

        private void FindGaitClips(KaliAmbientNpc preferred)
        {
            walkClip = preferred != null ? preferred.walkClip : null;
            foreach (KaliAmbientNpc npc in FindObjectsOfType<KaliAmbientNpc>(true))
            {
                if (walkClip == null && npc.walkClip != null) walkClip = npc.walkClip;
                foreach (AnimationClip c in new[] { npc.poseClip, npc.idleClip, npc.walkClip, npc.carryBinClip })
                    if (runClip == null && c != null && c.name.Contains("Run")) runClip = c;
                if (walkClip != null && runClip != null) break;
            }
        }

        // Moves an actor at a steady pace and plays the real walk (or run) clip in step with it, so the feet do not
        // slide. Without the clips it falls back to the procedural leg swing.
        private IEnumerator Walk(Actor a, Vector3 from, Vector3 to, float speed)
        {
            if (a == null) yield break;
            StopTurn(a);
            Vector3 flatDir = Vector3.ProjectOnPlane(to - from, Vector3.up);
            float dist = flatDir.magnitude;
            if (dist < 0.05f) yield break;
            Quaternion heading = Quaternion.LookRotation(flatDir, Vector3.up);

            // Wesley 7 Dec: a normal walking pace. The villager walk clip is made for 1.25 m/s; much faster and the
            // legs patter. Without a run clip even a hurry stays a brisk walk.
            if (runClip == null) speed = Mathf.Min(speed, 1.7f);
            bool running = speed > 2.2f && runClip != null;
            AnimationClip gait = running ? runClip : walkClip;
            float clipSpeed = (running ? RunClipSpeed : WalkClipSpeed) * Mathf.Max(0.5f, a.root.lossyScale.y);
            if (gait != null) a.Play(gait, 0.3f);

            // speed up over the first steps, slow down into the last ones; the clip plays at the same pace as the
            // feet move, so they never slide. The body turns toward the path over the first moments, not in one snap.
            const float accelTime = 0.5f, decelDist = 0.6f;
            float travelled = 0f, elapsed = 0f;
            while (travelled < dist)
            {
                float dt = Dt;
                elapsed += dt;
                float remaining = dist - travelled;
                float v = speed * Mathf.Min(1f, Mathf.Lerp(0.3f, 1f, elapsed / accelTime), Mathf.Lerp(0.35f, 1f, remaining / decelDist));
                travelled = Mathf.Min(dist, travelled + v * dt);
                a.root.rotation = Quaternion.RotateTowards(a.root.rotation, heading, 420f * dt);
                if (gait != null) a.rate = v / clipSpeed;
                else
                {
                    a.walk = Mathf.Clamp01(v / speed);
                    a.phase += dt * v / a.stride * Mathf.PI;
                }
                Vector3 p = from + flatDir / dist * travelled;
                p.y = GroundY(p, groundY);
                a.root.position = p;
                yield return null;
            }
            Vector3 end = to;
            end.y = GroundY(to, groundY);
            a.root.position = end;
            a.root.rotation = heading;
            a.walk = 0f;
            a.Play(a.idle, 0.35f);
        }

        // Wesley 7 Dec: turns like a person does, over a short moment (feet shuffling with the walk clip when it is a
        // big turn), instead of snapping round in one frame.
        private void FaceTowards(Actor a, Vector3 target)
        {
            if (a == null || a.root == null) return;
            Vector3 d = Vector3.ProjectOnPlane(target - a.root.position, Vector3.up);
            if (d.sqrMagnitude <= 0.01f) return;
            StopTurn(a);
            a.turn = StartCoroutine(Turn(a, Quaternion.LookRotation(d, Vector3.up)));
        }

        private void StopTurn(Actor a)
        {
            if (a.turn != null) StopCoroutine(a.turn);
            a.turn = null;
        }

        private IEnumerator Turn(Actor a, Quaternion to)
        {
            float angle = Quaternion.Angle(a.root.rotation, to);
            bool step = angle > 50f && walkClip != null && a.current == a.idle;
            if (step) { a.Play(walkClip, 0.15f); a.rate = 0.7f; }
            while (a.root != null && Quaternion.Angle(a.root.rotation, to) > 0.5f)
            {
                a.root.rotation = Quaternion.RotateTowards(a.root.rotation, to, 300f * Dt);
                yield return null;
            }
            if (a.root != null) a.root.rotation = to;
            if (step && a.current == walkClip) a.Play(a.idle, 0.2f);
            a.turn = null;
        }

        // ---------------- medal ----------------
        // Wesley 10 Dec: the medal is really put on. Pak RT holds the neck ribbon open in both hands, steps up, lifts
        // it over the hero's lowered head and lays it round his neck; the medal then rests on the chest and moves
        // with the body. The ribbon is drawn here (the medal mesh only has its stubs) so it can go from Pak RT's
        // hands to round the neck. Positions are in the hero's own frame, measured on SK_PlayerTPP / SK_VillagerNPC
        // (same rig: chest bone 0.78 m up, chest front 0.12 m, neck ~0.05 m thick at 1.0 m).

        private const float MedalScale = 1.1f;
        private const float StubTop = 0.094f;              // medal pivot -> top of the ribbon stubs, at MedalScale
        private const int StripPts = 8, LoopPts = 33, RibbonPts = StripPts * 2 + LoopPts;
        private const float RibbonHalfWidth = 0.011f;
        private Action lateTick;

        private GameObject MakeMedal(Actor giver)
        {
            GameObject prefab = Resources.Load<GameObject>(MedalResource);
            if (prefab == null) return null;
            GameObject medal = Instantiate(prefab, transform);
            medal.name = "Cutscene_Medali";
            medal.transform.localScale = Vector3.one * MedalScale;
            medal.SetActive(false);
            return medal;
        }

        private static Transform Grip(Transform lowerArm, string hand, string socket)
        {
            if (lowerArm == null) return null;
            Transform h = lowerArm.Find(hand);
            if (h == null) return null;
            Transform s = h.Find(socket);
            return s != null ? s : h;
        }

        // The hero lowers his head (and a little of his back) toward whoever puts the medal on.
        private static void Bow(Actor a)
        {
            if (a.bow <= 0.001f) return;
            if (a.chest != null) a.chest.localRotation *= Quaternion.Euler(a.bow * 7f, 0f, 0f);
            if (a.head != null) a.head.localRotation *= Quaternion.Euler(a.bow * 16f, 0f, 0f);
        }

        // Both hands to reachL / reachR (two-bone IK on each arm, elbows down and out), blended over the clip by reach.
        private static void Reach(Actor a)
        {
            if (a.reach <= 0.001f) return;
            Vector3 down = -a.root.up, back = -a.root.forward;
            ArmIK(a.lUpArm, a.lLoArm, a.lGrip, a.reachL, down - a.root.right * 0.7f + back * 0.3f, a.reach);
            ArmIK(a.rUpArm, a.rLoArm, a.rGrip, a.reachR, down + a.root.right * 0.7f + back * 0.3f, a.reach);
        }

        private static void ArmIK(Transform up, Transform lo, Transform end, Vector3 target, Vector3 bendHint, float w)
        {
            if (up == null || lo == null || end == null) return;
            Quaternion up0 = up.localRotation, lo0 = lo.localRotation;
            Vector3 a = up.position;
            float l1 = Vector3.Distance(a, lo.position), l2 = Vector3.Distance(lo.position, end.position);
            Vector3 to = target - a;
            if (to.sqrMagnitude < 1e-6f || l1 < 1e-4f || l2 < 1e-4f) return;
            Vector3 dir = to.normalized;
            float d = Mathf.Clamp(to.magnitude, Mathf.Abs(l1 - l2) + 0.001f, l1 + l2 - 0.001f);
            float cosA = Mathf.Clamp((l1 * l1 + d * d - l2 * l2) / (2f * l1 * d), -1f, 1f);
            Vector3 bend = Vector3.ProjectOnPlane(bendHint, dir);
            if (bend.sqrMagnitude < 1e-6f) bend = Vector3.ProjectOnPlane(Vector3.down, dir);
            bend.Normalize();
            Vector3 elbow = a + dir * (l1 * cosA) + bend * (l1 * Mathf.Sqrt(1f - cosA * cosA));
            up.rotation = Quaternion.FromToRotation(lo.position - a, elbow - a) * up.rotation;
            lo.rotation = Quaternion.FromToRotation(end.position - lo.position, a + dir * d - lo.position) * lo.rotation;
            if (w >= 0.999f) return;
            Quaternion up1 = up.localRotation, lo1 = lo.localRotation;
            up.localRotation = Quaternion.Slerp(up0, up1, w);
            lo.localRotation = Quaternion.Slerp(lo0, lo1, w);
        }

        /// <summary>The ribbon round the neck, drawn as a two-tone strip (red edge, white edge) from point lists.</summary>
        private sealed class Ribbon
        {
            public readonly GameObject go;
            private readonly Mesh mesh;
            private readonly Vector3[] verts = new Vector3[RibbonPts * 6];
            private readonly Vector3[] normals = new Vector3[RibbonPts * 6];

            public Ribbon(Transform parent, Material red, Material white)
            {
                go = new GameObject("Cutscene_PitaMedali");
                go.transform.SetParent(parent, false);
                go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                mesh = new Mesh { name = "PitaMedali" };
                mesh.MarkDynamic();
                mesh.vertices = verts;
                mesh.subMeshCount = 2;
                var redTris = new List<int>();
                var whiteTris = new List<int>();
                for (int i = 0; i < RibbonPts - 1; i++)
                {
                    int k = i * 6, n = k + 6;
                    // front: L-C red, C-R white; back faces the other way round
                    redTris.AddRange(new[] { k, n, k + 1, k + 1, n, n + 1 });
                    whiteTris.AddRange(new[] { k + 1, n + 1, k + 2, k + 2, n + 1, n + 2 });
                    redTris.AddRange(new[] { k + 3, k + 4, n + 3, k + 4, n + 4, n + 3 });
                    whiteTris.AddRange(new[] { k + 4, k + 5, n + 4, k + 5, n + 5, n + 4 });
                }
                mesh.SetTriangles(redTris, 0);
                mesh.SetTriangles(whiteTris, 1);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterials = new[] { red, white };
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            /// <param name="outward">per point: the side of the strip that faces away from the body</param>
            public void Set(Vector3[] pts, Vector3[] outward)
            {
                if (go.transform.position != Vector3.zero) go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                for (int i = 0; i < RibbonPts; i++)
                {
                    Vector3 c = pts[i];
                    Vector3 t = i == 0 ? pts[1] - c : i == RibbonPts - 1 ? c - pts[i - 1] : pts[i + 1] - pts[i - 1];
                    t.Normalize();
                    Vector3 n = Vector3.ProjectOnPlane(outward[i], t);
                    if (n.sqrMagnitude < 1e-6f) n = Vector3.ProjectOnPlane(Vector3.up, t);
                    n.Normalize();
                    Vector3 w = Vector3.Cross(n, t).normalized * RibbonHalfWidth;
                    int k = i * 6;
                    verts[k] = verts[k + 3] = c - w;
                    verts[k + 1] = verts[k + 4] = c;
                    verts[k + 2] = verts[k + 5] = c + w;
                    normals[k] = normals[k + 1] = normals[k + 2] = n;
                    normals[k + 3] = normals[k + 4] = normals[k + 5] = -n;
                }
                mesh.vertices = verts;
                mesh.normals = normals;
                mesh.RecalculateBounds();
            }
        }

        /// <summary>
        /// The hero's real skin, baked from his skinned mesh every frame, for rays: the ribbon is laid on it when worn
        /// and pushed out of it while it goes over the head, so it never passes through the head, neck or shirt.
        /// </summary>
        private sealed class BodyHull
        {
            private readonly SkinnedMeshRenderer smr;
            private readonly Mesh baked = new Mesh();
            private int[] tris = new int[0];   // from the baked copy: the source mesh is not Read/Write
            private Vector3[] w = new Vector3[0];

            public BodyHull(Actor a)
            {
                smr = a.root.GetComponentInChildren<SkinnedMeshRenderer>();
            }

            public void Bake()
            {
                if (smr == null) return;
                smr.BakeMesh(baked);
                if (tris.Length == 0) tris = baked.triangles;
                Vector3[] v = baked.vertices;
                if (w.Length != v.Length) w = new Vector3[v.Length];
                Matrix4x4 m = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
                for (int i = 0; i < v.Length; i++) w[i] = m.MultiplyPoint3x4(v[i]);
            }

            /// <summary>First skin hit from o along unit d, both faces.</summary>
            public bool Ray(Vector3 o, Vector3 d, float max, out float dist, out Vector3 normal)
            {
                dist = max;
                normal = -d;
                bool hit = false;
                for (int i = 0; i + 2 < tris.Length; i += 3)
                {
                    Vector3 a = w[tris[i]], b = w[tris[i + 1]], c = w[tris[i + 2]];
                    Vector3 e1 = b - a, e2 = c - a, p = Vector3.Cross(d, e2);
                    float det = Vector3.Dot(e1, p);
                    if (det > -1e-7f && det < 1e-7f) continue;
                    float inv = 1f / det;
                    Vector3 s = o - a;
                    float u = Vector3.Dot(s, p) * inv;
                    if (u < 0f || u > 1f) continue;
                    Vector3 q = Vector3.Cross(s, e1);
                    float v = Vector3.Dot(d, q) * inv;
                    if (v < 0f || u + v > 1f) continue;
                    float t = Vector3.Dot(e2, q) * inv;
                    if (t <= 0f || t >= dist) continue;
                    dist = t;
                    normal = Vector3.Cross(e1, e2).normalized;
                    hit = true;
                }
                if (hit && Vector3.Dot(normal, d) > 0f) normal = -normal;
                return hit;
            }

            /// <summary>Lays p on the skin seen from direction dir (dir points away from the body).</summary>
            public Vector3 LayOn(Vector3 p, Vector3 dir, float gap)
            {
                const float reach = 0.45f;
                return Ray(p + dir * reach, -dir, reach + 0.3f, out float d, out _) ? p + dir * (reach - d + gap) : p;
            }

            /// <summary>
            /// Like KeepOut for a piece of ribbon: its centre and both edges (half a ribbon width up and down) are kept
            /// clear, so the strip cannot slice an ear even where its middle is outside.
            /// </summary>
            public Vector3 KeepStripOut(Vector3 p, Vector3 dir, Vector3 up, float gap)
            {
                Vector3 e = Vector3.ProjectOnPlane(up, dir).normalized * (RibbonHalfWidth + 0.004f);
                float push = 0f;
                foreach (Vector3 q in new[] { p, p + e, p - e })
                {
                    Vector3 moved = KeepOut(q, dir, gap);
                    push = Mathf.Max(push, Vector3.Dot(moved - q, dir));
                }
                return p + dir * push;
            }

            /// <summary>Pushes p out of the skin along dir if it is inside, leaves it where it is otherwise.</summary>
            public Vector3 KeepOut(Vector3 p, Vector3 dir, float gap)
            {
                const float reach = 0.45f;
                return Ray(p + dir * reach, -dir, reach + 0.25f, out float d, out _) && d < reach + gap ? p + dir * (reach - d + gap) : p;
            }
        }

        /// <summary>The hero's chest frame: hero-local points (metres, rest pose) to world, following the body.</summary>
        private sealed class ChestFrame
        {
            private readonly Actor hero;
            private readonly Quaternion rest;    // chest rotation in the root frame at rest
            private readonly Vector3 restPos;    // chest position in the root frame at rest

            public ChestFrame(Actor hero)
            {
                this.hero = hero;
                Transform c = hero.chest != null ? hero.chest : hero.root;
                rest = Quaternion.Inverse(hero.root.rotation) * c.rotation;
                restPos = hero.root.InverseTransformPoint(c.position);
            }

            public Quaternion Rotation => (hero.chest != null ? hero.chest.rotation : hero.root.rotation) * Quaternion.Inverse(rest);

            public Vector3 Point(Vector3 local)
            {
                Transform c = hero.chest != null ? hero.chest : hero.root;
                return c.position + Rotation * (local - restPos) * hero.root.lossyScale.y;
            }

            public Vector3 Dir(Vector3 local) => Rotation * local;
        }

        private const float SkinGap = 0.006f;
        private const float CarryGap = 0.035f;           // clearance while the loop goes over the head (ears, nose)
        private const float MedalHeight = 0.74f;          // medal centre, hero-local: middle of the chest

        /// <summary>
        /// Worn, like any medal: the medal flat on the chest, two straps up the chest to the base of the neck, the
        /// ribbon over the shoulders and round the back of the neck. A guide curve inside the body is laid on the skin.
        /// </summary>
        private static void WornShape(ChestFrame f, BodyHull hull, Vector3[] pts, Vector3[] outward, out Vector3 medalPos, out Quaternion medalRot)
        {
            Vector3 fwd = f.Dir(Vector3.forward), up = f.Dir(Vector3.up), right = f.Dir(Vector3.right);
            // the medal lies on the chest
            Vector3 onChest = f.Point(new Vector3(0f, MedalHeight, 0f));
            Vector3 n = fwd;
            if (hull.Ray(onChest + fwd * 0.5f, -fwd, 0.8f, out float d, out Vector3 nn)) { onChest = onChest + fwd * (0.5f - d); n = Vector3.Slerp(fwd, nn, 0.6f); }
            medalRot = Quaternion.LookRotation(n, up);
            medalPos = onChest + n * 0.011f * MedalScale;
            Vector3 top = medalPos + medalRot * Vector3.up * StubTop;

            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 start = top + medalRot * Vector3.right * (0.012f * side);
                for (int i = 0; i < StripPts; i++)
                {
                    float u = (i + 1) / (float)(StripPts + 1);
                    // up the chest to the base of the neck, a little to the side
                    Vector3 guide = f.Point(new Vector3(side * Mathf.Lerp(0.014f, 0.045f, u), Mathf.Lerp(0.83f, 0.975f, u * u), 0f));
                    Vector3 dir = (fwd + up * (0.9f * u * u) + right * (side * 0.35f * u)).normalized;
                    int idx = side < 0 ? i : RibbonPts - 1 - i;
                    Vector3 laid = hull.LayOn(guide, dir, SkinGap);
                    pts[idx] = i == 0 ? Vector3.Lerp(start, laid, 0.5f) : laid;
                    outward[idx] = dir;
                }
            }
            for (int i = 0; i < LoopPts; i++)
            {
                // round the back of the neck from the left strap to the right one, resting on the shoulders
                float phi = Mathf.Lerp(0.85f, 2f * Mathf.PI - 0.85f, i / (float)(LoopPts - 1));
                Vector3 radial = -right * Mathf.Sin(phi) + fwd * Mathf.Cos(phi);
                Vector3 guide = f.Point(new Vector3(0f, 0.985f, -0.008f)) + radial * 0.03f;
                Vector3 dir = (radial + up * 0.9f).normalized;
                pts[StripPts + i] = hull.LayOn(guide, dir, SkinGap);
                outward[StripPts + i] = dir;
            }
            Smooth(pts, hull, outward);
        }

        private static readonly Vector3[] smoothTmp = new Vector3[RibbonPts];

        private static void Smooth(Vector3[] pts, BodyHull hull, Vector3[] outward)
        {
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < RibbonPts; i++)
                    smoothTmp[i] = i == 0 || i == RibbonPts - 1 ? pts[i] : (pts[i - 1] + pts[i] * 2f + pts[i + 1]) * 0.25f;
                for (int i = 1; i < RibbonPts - 1; i++) pts[i] = hull.KeepOut(smoothTmp[i], outward[i], SkinGap);
            }
        }

        /// <summary>
        /// Carried: the loop keeps one size. Pak RT holds it at its two front sides (angle ±HoldAngle from the medal);
        /// d points from the front of the loop to its back and turns from straight up (held up in front of him) over
        /// the hero's head to behind his neck. The front half hangs a little as the loop lies flat. Pushed out of the
        /// head and shoulders wherever it would cut them.
        /// </summary>
        private const float LoopA = 0.20f, LoopB = 0.25f, HoldAngle = 0.7f, Gap = 0.12f;

        private static void LoopShape(Vector3 hL, Vector3 hR, Vector3 d, Vector3 heroRight, BodyHull hull, Func<Vector3, Vector3> outDir, Vector3[] pts, Vector3[] outward, out Vector3 medalPos, out Quaternion medalRot, Vector3 heroFwd)
        {
            Vector3 side = -heroRight;                               // theta > 0 is the hero's left
            Vector3 mid = (hL + hR) * 0.5f;
            Vector3 c = mid + d * (LoopB * Mathf.Cos(HoldAngle));
            Vector3 normal = Vector3.Cross(side, d);
            float lie = 1f - Mathf.Abs(Vector3.Dot(d, Vector3.up));  // 0 held upright, 1 flat
            for (int i = 0; i < RibbonPts; i++)
            {
                float th = Mathf.Lerp(Gap, 2f * Mathf.PI - Gap, i / (float)(RibbonPts - 1));
                float cs = Mathf.Cos(th);
                Vector3 p = c - d * (LoopB * cs) + side * (LoopA * Mathf.Sin(th));
                if (cs > 0f) p += Vector3.down * (0.10f * cs * cs * lie);
                Vector3 o = outDir(p);
                pts[i] = hull.KeepStripOut(p, o, Vector3.up, CarryGap);
                outward[i] = o;
            }
            Vector3 front = (pts[0] + pts[RibbonPts - 1]) * 0.5f;
            medalRot = Quaternion.LookRotation(heroFwd, Vector3.up);
            medalPos = front + Vector3.down * StubTop;
        }

        private static Vector3 Bezier(Vector3 a, Vector3 b, Vector3 c, float u)
        {
            return Vector3.Lerp(Vector3.Lerp(a, b, u), Vector3.Lerp(b, c, u), u);
        }

        private Vector3 ChestPoint(Actor hero)
        {
            return new ChestFrame(hero).Point(new Vector3(0f, MedalHeight, 0.12f));
        }

        private IEnumerator GiveMedal(GameObject medal, Actor giver, Actor hero)
        {
            if (hero == null || giver == null)
            {
                if (medal != null) Destroy(medal);
                yield break;
            }
            MeshRenderer medalMr = medal.GetComponentInChildren<MeshRenderer>();
            Material red = null, white = null;
            if (medalMr != null)
                foreach (Material m in medalMr.sharedMaterials)
                {
                    if (m == null) continue;
                    if (m.name.Contains("PitaMerah")) red = m;
                    else if (m.name.Contains("PitaPutih")) white = m;
                }
            var ribbon = new Ribbon(medal.transform.parent, red, white);
            var frame = new ChestFrame(hero);
            var hull = new BodyHull(hero);
            Transform hr = hero.root, gr = giver.root;
            Vector3[] loopPts = new Vector3[RibbonPts], wornPts = new Vector3[RibbonPts], pts = new Vector3[RibbonPts];
            Vector3[] loopOut = new Vector3[RibbonPts], wornOut = new Vector3[RibbonPts], outs = new Vector3[RibbonPts];

            // the choreography state, read every frame by lateTick (after the clips, the bow and the arm IK)
            float turn = 0f;      // the loop's front-to-back direction: 0 up, 1 back over the head, 1.15 back and down
            float settle = 0f;    // 0 carried, 1 worn
            float shown = 0f;     // the medal comes out of Pak RT's pocket
            // away from the hero's body axis (chest up to the middle of his head): the way out of the skin for any
            // point near him, sideways past the ears, forward past the face, up over the top of the head
            Func<Vector3, Vector3> outDir = p =>
            {
                Vector3 a0 = hero.chest != null ? hero.chest.position : hr.position + hr.up * 0.78f;
                Vector3 a1 = (hero.head != null ? hero.head.position : a0 + hr.up * 0.26f) + hr.up * 0.18f;
                Vector3 ab = a1 - a0;
                Vector3 q = a0 + ab * Mathf.Clamp01(Vector3.Dot(p - a0, ab) / ab.sqrMagnitude);
                Vector3 o = p - q;
                return o.sqrMagnitude > 1e-6f ? o.normalized : hr.forward;
            };
            lateTick = () =>
            {
                if (medal == null || hr == null || gr == null) { lateTick = null; return; }
                hull.Bake();
                // Pak RT's right hand holds the hero's left side of the loop: they face each other
                Vector3 hL = giver.rGrip != null ? giver.rGrip.position : gr.position;
                Vector3 hR = giver.lGrip != null ? giver.lGrip.position : gr.position;
                float ang = turn * 90f * Mathf.Deg2Rad;
                Vector3 d = (hr.up * Mathf.Cos(ang) - hr.forward * Mathf.Sin(ang)).normalized;
                Vector3 mp = medal.transform.position;
                Quaternion mq = medal.transform.rotation;
                float s = Mathf.SmoothStep(0f, 1f, settle);
                if (s < 0.999f) LoopShape(hL, hR, d, hr.right, hull, outDir, loopPts, loopOut, out mp, out mq, hr.forward);
                if (s > 0.001f)
                {
                    WornShape(frame, hull, wornPts, wornOut, out Vector3 wp, out Quaternion wq);
                    if (s >= 0.999f)
                    {
                        mp = wp;
                        mq = wq * Quaternion.Euler(0f, 0f, Mathf.Sin(Time.unscaledTime * 2.2f) * 2f);
                    }
                    else
                    {
                        mp = Vector3.Lerp(mp, wp, s);
                        mq = Quaternion.Slerp(mq, wq, s);
                    }
                }
                for (int i = 0; i < RibbonPts; i++)
                {
                    Vector3 b = Vector3.Lerp(loopPts[i], wornPts[i], s);
                    pts[i] = s <= 0.001f ? loopPts[i] : s >= 0.999f ? wornPts[i] : (s < 0.9f ? hull.KeepStripOut(b, outDir(b), hr.up, Mathf.Lerp(CarryGap, SkinGap, s * s)) : hull.KeepOut(b, outDir(b), Mathf.Lerp(CarryGap, SkinGap, s * s)));
                    outs[i] = s <= 0.001f ? loopOut[i] : s >= 0.999f ? wornOut[i] : Vector3.Slerp(loopOut[i], wornOut[i], s);
                }
                medal.transform.SetPositionAndRotation(mp, mq);
                medal.transform.localScale = Vector3.one * MedalScale * Mathf.Lerp(0.2f, 1f, shown);
                ribbon.go.SetActive(shown > 0.98f);
                if (shown > 0.98f) ribbon.Set(pts, outs);
            };

            Vector3 Hl(float x, float y, float z) => frame.Point(new Vector3(x, y, z));

            // 1. Pak RT takes the medal out and holds the ribbon loop up in front of him
            medal.SetActive(true);
            giver.Play(giver.idle);
            for (float t = 0f; t < 0.5f; t += Dt)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / 0.5f);
                giver.reach = k;
                shown = k;
                giver.reachR = gr.TransformPoint(new Vector3(0.13f, 0.92f, 0.26f));
                giver.reachL = gr.TransformPoint(new Vector3(-0.13f, 0.92f, 0.26f));
                yield return null;
            }
            shown = 1f;
            giver.reach = 1f;
            KaliRiverSweeper.Audio.KaliCues.Play(KaliRiverSweeper.Audio.KaliCue.Stamp);

            // 2. he steps up to the hero, holding it up
            Vector3 close = hr.position + hr.forward * 0.62f;   // the heads are big: no closer
            Coroutine holdArms = StartCoroutine(HoldInFront(giver));
            yield return Walk(giver, gr.position, close, 0.7f);
            StopCoroutine(holdArms);
            FaceTowards(giver, hr.position);

            // 3. the hero dips his head; the loop goes up in front of his face and its back over the top of his head
            Vector3 pair = (hr.position + gr.position) * 0.5f + Vector3.up * 1.0f;
            Vector3 camNear = pair + (cam.transform.position - pair).normalized * 1.75f;
            StartCam(MoveRoutine(cam.transform.position, Clear(pair, camNear), cam.transform.position + cam.transform.forward, pair, 2.2f));
            Vector3 startL = giver.reachL, startR = giver.reachR;
            Vector3 upL = Hl(-0.13f, 1.24f, 0.30f), upR = Hl(0.13f, 1.24f, 0.30f);
            for (float t = 0f; t < 1.5f; t += Dt)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / 1.5f);
                hero.bow = Mathf.SmoothStep(0f, 0.7f, t / 0.8f);
                giver.bow = k * 0.35f;
                turn = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.35f) / 1.15f));
                giver.reachR = Vector3.Lerp(startR, upL, k);
                giver.reachL = Vector3.Lerp(startL, upR, k);
                yield return null;
            }

            // 4. straight down from over his head onto his neck and shoulders, the medal onto his chest; Pak RT's hands
            // follow the ribbon down and let go near the end, the hero straightens up
            Vector3 downL = Hl(-0.10f, 1.0f, 0.24f), downR = Hl(0.10f, 1.0f, 0.24f);
            for (float t = 0f; t < 1.6f; t += Dt)
            {
                float u = t / 1.6f;
                float k = Mathf.SmoothStep(0f, 1f, u);
                settle = k;
                giver.reachR = Vector3.Lerp(upL, downL, k);
                giver.reachL = Vector3.Lerp(upR, downR, k);
                float letGo = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((u - 0.55f) / 0.45f));
                giver.reach = 1f - letGo;
                giver.bow = 0.35f * (1f - letGo);
                hero.bow = 0.7f * (1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((u - 0.4f) / 0.6f)));
                yield return null;
            }
            settle = 1f;
            giver.reach = 0f;
            giver.bow = 0f;
            hero.bow = 0f;

            // 6. Pak RT steps back to look at it
            yield return StepBack(giver, 0.5f, 0.9f);

            // slow push in on the hero while the title shows
            Vector3 from = cam.transform.position;
            Vector3 look0 = from + cam.transform.forward;
            Vector3 heroChest = ChestPoint(hero);
            Vector3 near = heroChest + (from - heroChest).normalized * 1.3f + Vector3.up * 0.1f;
            Title("PENGHARGAAN WARGA KAMPUNG", "MEDALI PAHLAWAN KALI");
            StartCam(MoveRoutine(from, near, look0, heroChest + Vector3.up * 0.2f, 3.2f));
            for (float t = 0f; t < 3.4f; t += Dt)
            {
                if (t > 0.5f && AdvancePressed()) break;
                yield return null;
            }
            Title(null, null);
        }

        // Keeps both hands in front of the body (the ribbon held open) while the actor walks.
        private IEnumerator HoldInFront(Actor a)
        {
            while (a != null && a.root != null)
            {
                a.reachR = a.root.TransformPoint(new Vector3(0.13f, 0.92f, 0.26f));
                a.reachL = a.root.TransformPoint(new Vector3(-0.13f, 0.92f, 0.26f));
                yield return null;
            }
        }

        // A couple of small steps backwards, still facing the same way.
        private IEnumerator StepBack(Actor a, float dist, float time)
        {
            if (a == null) yield break;
            Vector3 from = a.root.position, to = from - a.root.forward * dist;
            for (float t = 0f; t < time; t += Dt)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / time);
                Vector3 p = Vector3.Lerp(from, to, k);
                p.y = GroundY(p, groundY);
                a.root.position = p;
                a.walk = Mathf.Sin(Mathf.PI * t / time) * 0.7f;
                a.phase -= Dt * 2f * Mathf.PI * 1.6f;
                yield return null;
            }
            a.walk = 0f;
        }

        // ---------------- camera ----------------

        private void Place(Vector3 pos, Vector3 lookAt)
        {
            pos = KeepOutOfSolids(pos);
            cam.transform.position = pos;
            Vector3 view = lookAt - pos;
            if (view.sqrMagnitude > 0.0001f) cam.transform.rotation = Quaternion.LookRotation(view, Vector3.up);
        }

        // ---------------- camera never inside a model ----------------
        // Wesley 7 Dec: every camera spot, held or moving (the crane rises too), is pushed out of whatever it would
        // end up inside: colliders, the houses and stalls that have no collider (their mesh box), the ground and
        // the river surface. Shots are framed with Clear() first; this is the last guard, run on every frame.

        private const float CamRadius = 0.32f;
        private readonly List<Bounds> solidBounds = new List<Bounds>();
        private readonly Collider[] overlapHits = new Collider[24];
        private SphereCollider probe;

        // Buildings and big props drawn without any collider: remember their box in the world. (Their mesh is no use:
        // static batching hands back the whole combined batch.)
        private void CollectSolids()
        {
            solidBounds.Clear();
            foreach (MeshRenderer r in FindObjectsOfType<MeshRenderer>())
            {
                Bounds b = r.bounds;
                if (!r.enabled || !r.gameObject.activeInHierarchy || b.size.y < 1f) continue;
                if (b.size.x > 30f || b.size.z > 30f) continue; // terrain, hills: a box that big would swallow the shot
                if (r.name.StartsWith("Backdrop_") || r.transform.IsChildOf(transform)) continue; // far scenery, our actors
                if (r.GetComponentInParent<Collider>() != null || r.GetComponentInChildren<Collider>() != null) continue;
                solidBounds.Add(b);
            }
        }

        private SphereCollider Probe()
        {
            if (probe != null) return probe;
            var go = new GameObject("CutsceneCameraProbe");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(0f, -5000f, 0f); // active (ComputePenetration needs it) but far away
            probe = go.AddComponent<SphereCollider>();
            probe.isTrigger = true;
            probe.radius = CamRadius;
            return probe;
        }

        private void ReleaseProbe()
        {
            if (probe != null) Destroy(probe.gameObject);
            probe = null;
        }

        private Vector3 KeepOutOfSolids(Vector3 pos)
        {
            for (int pass = 0; pass < 3; pass++)
            {
                Vector3 before = pos;
                pos = PushOutOfColliders(pos);
                pos = PushOutOfBoxes(pos);
                pos = AboveGroundAndWater(pos);
                if ((pos - before).sqrMagnitude < 0.0001f) break;
            }
            return pos;
        }

        private Vector3 PushOutOfColliders(Vector3 pos)
        {
            int n = Physics.OverlapSphereNonAlloc(pos, CamRadius, overlapHits, ~0, QueryTriggerInteraction.Ignore);
            if (n == 0) return pos;
            SphereCollider p = Probe();
            for (int i = 0; i < n; i++)
            {
                Collider c = overlapHits[i];
                if (c == null || c == p || c.transform.IsChildOf(transform)) continue;
                if (c.transform.IsChildOf(player.transform)) continue; // the hidden player body
                if (Physics.ComputePenetration(p, pos, Quaternion.identity, c, c.transform.position, c.transform.rotation,
                        out Vector3 dir, out float dist))
                    pos += dir * (dist + 0.02f);
            }
            return pos;
        }

        private Vector3 PushOutOfBoxes(Vector3 pos)
        {
            for (int i = 0; i < solidBounds.Count; i++)
            {
                Bounds b = solidBounds[i];
                b.Expand(CamRadius * 2f);
                if (!b.Contains(pos)) continue;
                // out through the nearest side or the roof (never down into the ground)
                Vector3 min = b.min, max = b.max;
                float best = max.y - pos.y;
                Vector3 outPos = new Vector3(pos.x, max.y, pos.z);
                if (pos.x - min.x < best) { best = pos.x - min.x; outPos = new Vector3(min.x, pos.y, pos.z); }
                if (max.x - pos.x < best) { best = max.x - pos.x; outPos = new Vector3(max.x, pos.y, pos.z); }
                if (pos.z - min.z < best) { best = pos.z - min.z; outPos = new Vector3(pos.x, pos.y, min.z); }
                if (max.z - pos.z < best) { outPos = new Vector3(pos.x, pos.y, max.z); }
                pos = outPos;
            }
            return pos;
        }

        private Vector3 AboveGroundAndWater(Vector3 pos)
        {
            if (!float.IsInfinity(waterY) && pos.y < waterY + 0.3f && IsOverWater(pos)) pos.y = waterY + 0.3f;
            return pos;
        }

        private static bool IsOverWater(Vector3 pos) =>
            Mathf.Abs(pos.x - KaliBundleField.ChannelCenterX(pos.z)) < KaliBundleField.ChannelHalfWidth(pos.z) + 0.5f;

        private IEnumerator MoveRoutine(Vector3 fromPos, Vector3 toPos, Vector3 fromLook, Vector3 toLook, float seconds)
        {
            for (float t = 0f; t < seconds; t += Dt)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / seconds);
                Place(Vector3.Lerp(fromPos, toPos, k), Vector3.Lerp(fromLook, toLook, k));
                yield return null;
            }
        }

        private IEnumerator Move(Vector3 fromPos, Vector3 toPos, Vector3 fromLook, Vector3 toLook, float seconds)
        {
            for (float t = 0f; t < seconds; t += Dt)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / seconds);
                Place(Vector3.Lerp(fromPos, toPos, k), Vector3.Lerp(fromLook, toLook, k));
                if (t > 1f && AdvancePressed()) yield break;
                yield return null;
            }
        }

        private Coroutine camRoutine;

        // One camera move at a time: a new one replaces the one still running.
        private void StartCam(IEnumerator move)
        {
            if (camRoutine != null) StopCoroutine(camRoutine);
            camRoutine = StartCoroutine(move);
        }

        private IEnumerator LookAt(Vector3 target, float seconds)
        {
            Quaternion from = cam.transform.rotation;
            Quaternion to = Quaternion.LookRotation(target - cam.transform.position, Vector3.up);
            for (float t = 0f; t < seconds; t += Dt)
            {
                cam.transform.rotation = Quaternion.Slerp(from, to, Mathf.SmoothStep(0f, 1f, t / seconds));
                yield return null;
            }
            cam.transform.rotation = to;
        }

        // ---------------- talking ----------------

        private IEnumerator Say(Actor who, string name, string line, bool wait = true)
        {
            // Wesley 7 Dec: a line called out on the move keeps the walk clip, or the feet freeze and the body glides
            if (who != null && !Walking(who)) who.Play(who.talk);
            ShowSubtitle(name);
            KaliRiverSweeper.Audio.KaliCues.Play(KaliRiverSweeper.Audio.KaliCue.PageFlip);
            nextText.enabled = false;
            yield return null; // the click that closed the last line must not skip this one

            float shown = 0f;
            while (shown < line.Length)
            {
                shown += Dt * CharsPerSecond;
                lineText.text = line.Substring(0, Mathf.Min(line.Length, Mathf.FloorToInt(shown)));
                if (AdvancePressed()) { shown = line.Length; lineText.text = line; yield return null; break; }
                yield return null;
            }
            lineText.text = line;
            if (who != null && !Walking(who)) who.Play(who.idle);
            if (!wait) yield break;

            nextText.enabled = true;
            float hold = Mathf.Clamp(line.Length * 0.045f, 2.2f, 5f);
            for (float t = 0f; t < hold; t += Dt)
            {
                if (AdvancePressed()) break;
                yield return null;
            }
            nextText.enabled = false;
        }

        private bool Walking(Actor a) => a.current != null && (a.current == walkClip || a.current == runClip);

        private static IEnumerator Wait(float seconds)
        {
            for (float t = 0f; t < seconds; t += Dt) yield return null;
        }

        private static bool AdvancePressed()
        {
#if ENABLE_INPUT_SYSTEM
            Keyboard k = Keyboard.current;
            Mouse m = Mouse.current;
            return (k != null && k.spaceKey.wasPressedThisFrame) || (m != null && m.leftButton.wasPressedThisFrame);
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(KeyCode.Space) || Input.GetMouseButtonDown(0);
#else
            return false;
#endif
        }

        private static bool SkipPressed()
        {
#if ENABLE_INPUT_SYSTEM
            Keyboard k = Keyboard.current;
            return k != null && (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame);
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
#else
            return false;
#endif
        }

        // ---------------- UI ----------------

        private const float BarH = 118f;

        private void BuildUi()
        {
            Canvas canvas = Kalkir.NewCanvas("CutsceneCanvas", transform, 60);
            uiCanvas = canvas;

            barTop = Kalkir.Box("BarTop", canvas.transform, Color.black);
            Kalkir.At(barTop, 0.5f, 1f, 0f, 0f, 0f, BarH);
            barTop.rectTransform.anchorMin = new Vector2(0f, 1f);
            barTop.rectTransform.anchorMax = new Vector2(1f, 1f);
            barTop.rectTransform.sizeDelta = new Vector2(0f, BarH);

            barBottom = Kalkir.Box("BarBottom", canvas.transform, Color.black);
            Kalkir.At(barBottom, 0.5f, 0f, 0f, 0f, 0f, BarH);
            barBottom.rectTransform.anchorMin = new Vector2(0f, 0f);
            barBottom.rectTransform.anchorMax = new Vector2(1f, 0f);
            barBottom.rectTransform.sizeDelta = new Vector2(0f, BarH);

            barLabel = Kalkir.Text("Label", barTop.transform, mono, 17, Kalkir.Line, TextAnchor.MiddleCenter);
            Kalkir.At(barLabel, 0.5f, 0.5f, 0f, 24f, 1200f, 24f);
            barTitle = Kalkir.Text("Title", barTop.transform, heading, 48, Kalkir.Cream, TextAnchor.MiddleCenter);
            Kalkir.At(barTitle, 0.5f, 0.5f, 0f, -12f, 1600f, 60f);

            hint = Kalkir.Text("Hint", barBottom.transform, mono, 16, Kalkir.Line, TextAnchor.MiddleRight);
            Kalkir.At(hint, 1f, 0.5f, -48f, 0f, 700f, 24f);
            hint.text = "[SPASI] LANJUT   [ENTER] LEWATI";

            // subtitle: a kalkir sheet with the speaker's name taped on its top edge
            subtitle = Kalkir.Sheet("Subtitle", canvas.transform, 0.95f);
            Kalkir.At(subtitle, 0.5f, 0f, 0f, BarH + 34f, 1180f, 132f);
            Image tag = Kalkir.Box("Speaker", subtitle, Kalkir.Teal);
            speakerTag = tag.rectTransform;
            Kalkir.TL(speakerTag, 28f, -18f, 200f, 38f);
            speakerText = Kalkir.Text("Name", speakerTag, heading, 26, Kalkir.Paper, TextAnchor.MiddleCenter);
            Kalkir.Stretch(speakerText);
            lineText = Kalkir.Text("Line", subtitle, subhead, 32, Kalkir.Ink, TextAnchor.UpperLeft, true);
            Kalkir.Stretch(lineText, 32f, 36f, 32f, 16f);
            nextText = Kalkir.Text("Next", subtitle, mono, 15, Kalkir.Dim, TextAnchor.LowerRight);
            Kalkir.Stretch(nextText, 0f, 0f, 22f, 12f);
            nextText.text = "SPASI ›";
            subtitle.gameObject.SetActive(false);

            fade = Kalkir.Box("Fade", canvas.transform, Kalkir.Ink);
            Kalkir.Stretch(fade);

            // end card (above the fade)
            endCard = Kalkir.Node("EndCard", canvas.transform);
            Kalkir.Stretch(endCard);
            endGroup = endCard.gameObject.AddComponent<CanvasGroup>();
            endGroup.alpha = 0f;
            endLabel = Kalkir.Text("Label", endCard, mono, 20, Kalkir.Line, TextAnchor.MiddleCenter);
            Kalkir.At(endLabel, 0.5f, 0.5f, 0f, 112f, 1200f, 30f);
            endLabel.text = "PERJALANAN BERLANJUT KE";
            endTitle = Kalkir.Text("Title", endCard, heading, 150, Kalkir.Cream, TextAnchor.MiddleCenter);
            Kalkir.At(endTitle, 0.5f, 0.5f, 0f, 10f, 1600f, 170f);
            endTitle.text = "REEF RESCUE";
            Image rule = Kalkir.Box("Rule", endCard, Kalkir.Fade(Kalkir.Line, 0.6f));
            Kalkir.At(rule, 0.5f, 0.5f, 0f, -92f, 120f, 2f);
            endSub = Kalkir.Text("Sub", endCard, subhead, 30, Kalkir.Line, TextAnchor.MiddleCenter);
            Kalkir.At(endSub, 0.5f, 0.5f, 0f, -132f, 1200f, 40f);
            endSub.text = "bersama Life · bersambung…";

            Title(null, null);
        }

        private void Title(string label, string title)
        {
            barLabel.text = label ?? string.Empty;
            barTitle.text = title ?? string.Empty;
        }

        private void ShowSubtitle(string name)
        {
            subtitle.gameObject.SetActive(true);
            speakerText.text = name.ToUpperInvariant();
            speakerTag.sizeDelta = new Vector2(speakerText.preferredWidth + 36f, speakerTag.sizeDelta.y);
            lineText.text = string.Empty;
        }

        private void HideSubtitle()
        {
            if (subtitle != null) subtitle.gameObject.SetActive(false);
        }

        private IEnumerator Fade(float from, float to, float seconds)
        {
            for (float t = 0f; t < seconds; t += Dt)
            {
                fade.color = Kalkir.Fade(Kalkir.Ink, Mathf.Lerp(from, to, t / seconds));
                yield return null;
            }
            fade.color = Kalkir.Fade(Kalkir.Ink, to);
        }

        private IEnumerator EndCard()
        {
            hint.text = "[SPASI] LANJUT";
            for (float t = 0f; t < 1f; t += Dt)
            {
                endGroup.alpha = t;
                yield return null;
            }
            endGroup.alpha = 1f;
            for (float t = 0f; t < 4f; t += Dt)
            {
                if (t > 0.6f && AdvancePressed()) break;
                yield return null;
            }
        }
    }
}
