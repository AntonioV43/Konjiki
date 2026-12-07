using UnityEngine;
using UnityEngine.Tilemaps;
using Unity.Cinemachine; // Jika memakai Cinemachine 2.x, ganti baris ini menjadi: using Cinemachine;

[RequireComponent(typeof(PolygonCollider2D))]
public class RoomCameraConfiner : MonoBehaviour
{
    [Header("Auto Bounds dari Tilemap")]
    [Tooltip("Otomatis membentuk kotak PolygonCollider2D mengikuti ukuran terluar semua Tilemap di room ini.")]
    [SerializeField] private bool autoFitToTilemaps = true;

    [Tooltip("Geser tepi batas kamera dalam satuan unit (misal -0.5 agar sisi luar tembok tidak ikut tersorot).")]
    [SerializeField] private Vector2 edgePadding = Vector2.zero;

    [Header("Runtime Auto-Bind")]
    [Tooltip("Otomatis sambungkan room ini ke CinemachineConfiner2D saat di-spawn atau diaktifkan.")]
    [SerializeField] private bool bindToCinemachineOnEnable = true;

    [Tooltip("Otomatis isi target Follow Cinemachine ke PlayerController jika masih kosong.")]
    [SerializeField] private bool autoAssignPlayerFollow = true;

    private PolygonCollider2D polyCollider;

    private void Awake()
    {
        SetupPolygonCollider();
    }

    private void OnEnable()
    {
        SetupPolygonCollider();

        if (bindToCinemachineOnEnable)
            BindToCinemachine();
    }

    public void SetupPolygonCollider()
    {
        if (polyCollider == null)
            polyCollider = GetComponent<PolygonCollider2D>();

        polyCollider.isTrigger = true;

        // Taruh di layer "Ignore Raycast" (layer 2) agar tidak mengganggu trigger/raycast projectile & musuh
        if (gameObject.layer == 0)
            gameObject.layer = LayerMask.NameToLayer("Ignore Raycast");

        if (!autoFitToTilemaps) return;

        if (TryCalculateTilemapsWorldBounds(out Bounds worldBounds))
        {
            worldBounds.Expand(new Vector3(edgePadding.x * 2f, edgePadding.y * 2f, 0f));

            Vector2 localMin = transform.InverseTransformPoint(worldBounds.min);
            Vector2 localMax = transform.InverseTransformPoint(worldBounds.max);

            polyCollider.pathCount = 1;
            polyCollider.SetPath(0, new Vector2[]
            {
                new Vector2(localMin.x, localMin.y),
                new Vector2(localMax.x, localMin.y),
                new Vector2(localMax.x, localMax.y),
                new Vector2(localMin.x, localMax.y)
            });
        }
    }

    public void BindToCinemachine()
    {
        if (polyCollider == null)
            SetupPolygonCollider();

        // Pastikan transform & collider baru langsung terbaca fisika 2D di frame Instantiate yang sama
        Physics2D.SyncTransforms();

        CinemachineConfiner2D confiner = FindFirstObjectByType<CinemachineConfiner2D>();
        if (confiner == null)
        {
            Debug.LogWarning("[RoomCameraConfiner] CinemachineConfiner2D tidak ditemukan di scene!");
            return;
        }

        // --- Cinemachine 3.x (Unity 6) ---
        confiner.BoundingShape2D = polyCollider;
        confiner.InvalidateBoundingShapeCache();

        // --- Jika memakai Cinemachine 2.x, hapus 2 baris di atas dan aktifkan 2 baris ini: ---
        // confiner.m_BoundingShape2D = polyCollider;
        // confiner.InvalidateCache();

        if (autoAssignPlayerFollow)
        {
            CinemachineCamera cmCam = confiner.GetComponent<CinemachineCamera>();
            if (cmCam != null && cmCam.Target.TrackingTarget == null)
            {
                PlayerController player = FindFirstObjectByType<PlayerController>();
                if (player != null)
                    cmCam.Target.TrackingTarget = player.transform;
            }
        }
    }

    private bool TryCalculateTilemapsWorldBounds(out Bounds combined)
    {
        combined = default;
        bool initialized = false;

        Tilemap[] tilemaps = GetComponentsInChildren<Tilemap>(includeInactive: false);
        foreach (Tilemap tm in tilemaps)
        {
            if (tm == null) continue;

            tm.CompressBounds();
            BoundsInt cellBounds = tm.cellBounds;
            if (cellBounds.size.x <= 0 || cellBounds.size.y <= 0)
                continue;

            Vector3 c0 = tm.CellToWorld(new Vector3Int(cellBounds.min.x, cellBounds.min.y, 0));
            Vector3 c1 = tm.CellToWorld(new Vector3Int(cellBounds.max.x, cellBounds.min.y, 0));
            Vector3 c2 = tm.CellToWorld(new Vector3Int(cellBounds.min.x, cellBounds.max.y, 0));
            Vector3 c3 = tm.CellToWorld(new Vector3Int(cellBounds.max.x, cellBounds.max.y, 0));

            Bounds tmBounds = new Bounds(c0, Vector3.zero);
            tmBounds.Encapsulate(c1);
            tmBounds.Encapsulate(c2);
            tmBounds.Encapsulate(c3);

            if (!initialized)
            {
                combined = tmBounds;
                initialized = true;
            }
            else
            {
                combined.Encapsulate(tmBounds.min);
                combined.Encapsulate(tmBounds.max);
            }
        }

        return initialized;
    }
}