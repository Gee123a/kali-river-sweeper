using UnityEngine;
using KaliRiverSweeper.Core;

namespace KaliRiverSweeper.Player
{
    // Jembatan angkat on Jembatan Utama. The centre span is two leaves (Jembatan_Daun_Barat / _Timur) that turn about
    // their hinges at the river piers to 75 degrees in about 2 s. They open while the player is aboard the excavator
    // within 20 m along the river, and close beyond 24 m or when nobody is aboard. They never close while the excavator
    // footprint or the player is under or on a leaf. Lifting is never held back: it only moves away from what is below.
    public class KaliDrawbridge : MonoBehaviour
    {
        public const float OpenAngleDeg = 75f;
        public const float SwingSeconds = 2f;
        public const float OpenWithinM = 20f;
        public const float CloseBeyondM = 24f;
        public const float LeafHalfWidth = 2.25f;        // leaf is 4.44 m wide (bounds +-2.22)
        public const float ExcavatorHalfLength = 5.75f;  // 9.34 m box centred 1.07 m ahead of the pivot: the nose reaches 5.74
        public const float ExcavatorHalfWidth = 2.4f;    // 4.8 m wide
        public const float PlayerRadius = 0.5f;
        public const string BridgeName = "Jembatan Utama";
        public const string LeafWestName = "Jembatan_Daun_Barat", LeafEastName = "Jembatan_Daun_Timur";
        public const string MsgOpened = "Jembatan angkat dibuka", MsgClosed = "Jembatan angkat ditutup";
        private const string ExcavatorName = "Landasan Ekskavator";

        private RiverGameManager gm;
        private KaliPlayerController player;
        private Transform parkedExcavator;
        private Transform[] leaves;          // [0] west, [1] east
        private Vector3[] hingeAxis;         // world axis per leaf; positive angle lifts its free end
        private Quaternion[] closedRot;
        private KaliGameState lastState = KaliGameState.Title;
        private bool commandOpen;
        private float angle;

        /// <summary>0 closed .. 1 fully lifted (JC 10 Dec: the orange cat runs off when it starts to rise).</summary>
        public float OpenFraction => angle / OpenAngleDeg;

        // Runs after the scene loads in play mode and attaches the controller to the bridge, so the scene needs no re-bake.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AttachToBridge()
        {
            GameObject bridge = GameObject.Find(BridgeName);
            if (bridge != null && bridge.GetComponent<KaliDrawbridge>() == null) bridge.AddComponent<KaliDrawbridge>();
        }

        private void Awake()
        {
            leaves = new[] { FindDescendant(transform, LeafWestName), FindDescendant(transform, LeafEastName) };
            if (leaves[0] == null || leaves[1] == null)
            {
                leaves = null; // built at runtime without leaves (fallback bridge): nothing to swing
                enabled = false;
                return;
            }
            AddLeafColliders();
            hingeAxis = new Vector3[2];
            closedRot = new Quaternion[2];
            for (int i = 0; i < 2; i++)
            {
                hingeAxis[i] = LiftAxis(leaves[i]);
                closedRot[i] = leaves[i].rotation;
            }
        }

        private void Start()
        {
            gm = RiverGameManager.Instance;
            player = FindObjectOfType<KaliPlayerController>();
            if (gm != null)
            {
                lastState = gm.State;
                gm.OnGameStateChanged += OnGameStateChanged;
                gm.OnRunReset += CloseImmediately;
            }
        }

        private void OnDestroy()
        {
            if (gm != null)
            {
                gm.OnGameStateChanged -= OnGameStateChanged;
                gm.OnRunReset -= CloseImmediately;
            }
        }

        private void Update()
        {
            if (gm == null || leaves == null || gm.State != KaliGameState.Playing) return;
            if (player == null) player = FindObjectOfType<KaliPlayerController>();
            if (player == null) return;

            Transform excavator = Excavator();
            Vector3 focus = excavator != null ? excavator.position : player.transform.position;
            bool blocked = IsBlocked(player.transform.position, excavator);
            bool next = ShouldOpen(commandOpen, gm.isPlayerAboardExcavator, AlongRiverM(focus, transform.position), blocked);
            if (next != commandOpen)
            {
                commandOpen = next;
                gm.NotifyInfo(commandOpen ? MsgOpened : MsgClosed);
            }

            if (blocked && !commandOpen) return; // a closing leaf waits; an opening one keeps rising
            float a = StepAngle(angle, commandOpen, Time.deltaTime);
            if (a != angle)
            {
                angle = a;
                ApplyAngle();
            }
        }

        // Title, or a restart from any state (including Paused/Ended), puts the bridge back to closed.
        private void OnGameStateChanged(KaliGameState next)
        {
            bool fresh = next == KaliGameState.Title || (next == KaliGameState.Playing && lastState == KaliGameState.Ended);
            lastState = next;
            if (fresh) CloseImmediately();
        }

        private void CloseImmediately()
        {
            commandOpen = false;
            angle = 0f;
            ApplyAngle();
        }

        public static float StepAngle(float current, bool open, float dt) =>
            Mathf.MoveTowards(current, open ? OpenAngleDeg : 0f, OpenAngleDeg / SwingSeconds * dt);

        // Open with the excavator aboard within 20 m (24 m once open), even while it is already at the leaves.
        // Otherwise close, except that an open bridge stays open while blocked.
        public static bool ShouldOpen(bool isOpen, bool aboard, float alongRiverM, bool blocked)
        {
            if (aboard && alongRiverM <= (isOpen ? CloseBeyondM : OpenWithinM)) return true;
            return isOpen && blocked;
        }

        public static float AlongRiverM(Vector3 from, Vector3 bridgeCenter) => Mathf.Abs(from.z - bridgeCenter.z);

        // Separating-axis test of two rectangles in XZ: A is axis-aligned, B has unit axes bU and bV.
        public static bool OverlapXZ(Vector2 aCenter, Vector2 aHalf, Vector2 bCenter, Vector2 bU, float hu, Vector2 bV, float hv)
        {
            Vector2 d = bCenter - aCenter;
            return !(Separated(d, Vector2.right, aHalf, bU, hu, bV, hv)
                  || Separated(d, Vector2.up, aHalf, bU, hu, bV, hv)
                  || Separated(d, bU, aHalf, bU, hu, bV, hv)
                  || Separated(d, bV, aHalf, bU, hu, bV, hv));
        }

        private static bool Separated(Vector2 d, Vector2 n, Vector2 aHalf, Vector2 bU, float hu, Vector2 bV, float hv)
        {
            float ra = aHalf.x * Mathf.Abs(n.x) + aHalf.y * Mathf.Abs(n.y);
            float rb = hu * Mathf.Abs(Vector2.Dot(bU, n)) + hv * Mathf.Abs(Vector2.Dot(bV, n));
            return Mathf.Abs(Vector2.Dot(d, n)) > ra + rb;
        }

        private void ApplyAngle()
        {
            if (leaves == null) return;
            for (int i = 0; i < leaves.Length; i++)
            {
                leaves[i].rotation = Quaternion.AngleAxis(angle, hingeAxis[i]) * closedRot[i];
            }
            Physics.SyncTransforms();
        }

        // Closed footprint of a leaf in bridge-local XZ: from the hinge to x = 0, +-LeafHalfWidth.
        private void LeafFootprint(Transform leaf, out Vector2 center, out Vector2 half)
        {
            Vector3 hinge = transform.InverseTransformPoint(leaf.position);
            center = new Vector2(hinge.x * 0.5f, hinge.z);
            half = new Vector2(Mathf.Abs(hinge.x) * 0.5f, LeafHalfWidth);
        }

        private bool IsBlocked(Vector3 playerPos, Transform excavator)
        {
            Vector3 p = transform.InverseTransformPoint(playerPos);
            Vector2 pl = new Vector2(p.x, p.z);
            for (int i = 0; i < leaves.Length; i++)
            {
                LeafFootprint(leaves[i], out Vector2 c, out Vector2 h);
                if (OverlapXZ(c, h, pl, Vector2.right, PlayerRadius, Vector2.up, PlayerRadius)) return true;
                if (excavator != null && ExcavatorOverlaps(excavator, c, h)) return true;
            }
            return false;
        }

        private bool ExcavatorOverlaps(Transform excavator, Vector2 c, Vector2 h)
        {
            Vector3 e = transform.InverseTransformPoint(excavator.position);
            Vector3 f = transform.InverseTransformDirection(excavator.forward);
            Vector2 fwd = new Vector2(f.x, f.z).normalized;
            if (fwd == Vector2.zero) fwd = Vector2.up;
            Vector2 side = new Vector2(fwd.y, -fwd.x);
            return OverlapXZ(c, h, new Vector2(e.x, e.z), fwd, ExcavatorHalfLength, side, ExcavatorHalfWidth);
        }

        private Transform Excavator()
        {
            if (parkedExcavator == null)
            {
                GameObject found = GameObject.Find(ExcavatorName);
                parkedExcavator = found != null ? found.transform : null;
            }
            return parkedExcavator;
        }

        // Horizontal hinge axis: the leaf's short side (its width). Its sign is chosen so a positive angle lifts the free end.
        public static Vector3 LiftAxis(Transform leaf)
        {
            MeshFilter mf = leaf != null ? leaf.GetComponent<MeshFilter>() : null;
            Mesh mesh = mf != null ? mf.sharedMesh : null;
            if (mesh == null) return Vector3.forward;
            Vector3 size = mesh.bounds.size;
            bool widthIsZ = size.z <= size.x;
            Vector3 axis = Vector3.ProjectOnPlane(leaf.TransformDirection(widthIsZ ? Vector3.forward : Vector3.right), Vector3.up).normalized;
            float freeCoord = widthIsZ ? mesh.bounds.center.x : mesh.bounds.center.z;
            Vector3 localFree = widthIsZ
                ? new Vector3(Mathf.Sign(freeCoord), 0f, 0f)
                : new Vector3(0f, 0f, Mathf.Sign(freeCoord));
            Vector3 free = Vector3.ProjectOnPlane(leaf.TransformDirection(localFree), Vector3.up);
            if (Vector3.Dot(Vector3.Cross(axis, free), Vector3.up) < 0f) axis = -axis;
            return axis;
        }

        // The scene's baked collider uses the root mesh, which is now the fixed deck only. The leaves get their own,
        // on kinematic bodies so they can move.
        private void AddLeafColliders()
        {
            foreach (Transform leaf in leaves)
            {
                // Body first: Unity rejects a non-kinematic body on a concave mesh collider.
                if (leaf.GetComponent<Rigidbody>() == null) leaf.gameObject.AddComponent<Rigidbody>().isKinematic = true;
                if (leaf.GetComponent<Collider>() == null)
                {
                    MeshFilter mf = leaf.GetComponent<MeshFilter>();
                    if (mf != null && mf.sharedMesh != null)
                        leaf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
                }
            }
        }

        private static Transform FindDescendant(Transform root, string name)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == name) return t;
            }
            return null;
        }
    }
}
