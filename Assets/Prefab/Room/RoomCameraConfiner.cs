using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;
using Unity.Cinemachine; // Jika memakai Cinemachine 2.x, ganti menjadi: using Cinemachine;

[RequireComponent(typeof(PolygonCollider2D))]
public class RoomCameraConfiner : MonoBehaviour
{
    [Header("Auto Polygon dari Tilemap")]
    [Tooltip("Otomatis membentuk PolygonCollider2D mengikuti bentuk asli Tilemap (mendukung L-shape & bentuk tidak beraturan).")]
    [SerializeField] private bool autoFitToTilemaps = true;

    [Tooltip("Isi lubang di bagian tengah ruangan agar polygon tidak berlubang.")]
    [SerializeField] private bool fillInteriorHoles = true;

    [Tooltip("Tumpulkan sudut dalam (cekung) pada ruangan bentuk L/T/U dalam satuan unit agar kamera tidak snap saat berbelok.")]
    [Min(0f)] [SerializeField] private float innerCornerBevel = 1.75f;

    [Tooltip("Geser tepi batas kamera dalam satuan unit (misal -0.5 agar sisi luar tembok tidak ikut tersorot).")]
    [SerializeField] private Vector2 edgePadding = Vector2.zero;

    [Header("Smooth Corner Transition")]
    [Tooltip("Damping confiner saat kamera berbelok di sudut L (mencegah kamera teleport 1 frame).")]
    [Range(0f, 1.5f)] [SerializeField] private float cornerDamping = 0.35f;

    [Header("Runtime Auto-Bind")]
    [Tooltip("Otomatis sambungkan room ini ke CinemachineConfiner2D saat di-spawn atau diaktifkan.")]
    [SerializeField] private bool bindToCinemachineOnEnable = true;

    [Tooltip("Otomatis isi target Follow Cinemachine ke PlayerController jika masih kosong.")]
    [SerializeField] private bool autoAssignPlayerFollow = true;

    private PolygonCollider2D polyCollider;
    private Coroutine dampingRoutine;

    private struct GridEdge
    {
        public Vector2Int from;
        public Vector2Int to;
        public Vector2Int dir;

        public GridEdge(Vector2Int from, Vector2Int to)
        {
            this.from = from;
            this.to = to;
            this.dir = to - from;
        }
    }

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

    private void OnDisable()
    {
        if (dampingRoutine != null)
        {
            StopCoroutine(dampingRoutine);
            dampingRoutine = null;
        }
    }

    [ContextMenu("Rebuild Room Polygon")]
    public void SetupPolygonCollider()
    {
        if (polyCollider == null)
            polyCollider = GetComponent<PolygonCollider2D>();

        polyCollider.isTrigger = true;

        if (gameObject.layer == 0)
            gameObject.layer = LayerMask.NameToLayer("Ignore Raycast");

        if (!autoFitToTilemaps) return;

        if (TryBuildExactTilemapPaths(out List<Vector2[]> localPaths) && localPaths.Count > 0)
        {
            polyCollider.pathCount = localPaths.Count;
            for (int i = 0; i < localPaths.Count; i++)
                polyCollider.SetPath(i, localPaths[i]);
        }
    }

    public void BindToCinemachine()
    {
        if (polyCollider == null)
            SetupPolygonCollider();

        Physics2D.SyncTransforms();

        CinemachineConfiner2D confiner = FindFirstObjectByType<CinemachineConfiner2D>();
        if (confiner == null)
        {
            Debug.LogWarning("[RoomCameraConfiner] CinemachineConfiner2D tidak ditemukan di scene!");
            return;
        }

        CinemachineCamera cmCam = confiner.GetComponent<CinemachineCamera>();

        if (autoAssignPlayerFollow && cmCam != null && cmCam.Target.TrackingTarget == null)
        {
            PlayerController player = FindFirstObjectByType<PlayerController>();
            if (player != null)
                cmCam.Target.TrackingTarget = player.transform;
        }

        // Set Damping = 0 sementara di frame pertama agar kamera langsung pindah ke room baru tanpa melayang
        // --- Cinemachine 3.x (Unity 6) ---
        confiner.Damping = 0f;
        confiner.BoundingShape2D = polyCollider;
        confiner.InvalidateBoundingShapeCache();
        if (cmCam != null)
            cmCam.PreviousStateIsValid = false;

        // --- Jika memakai Cinemachine 2.x, hapus blok di atas dan aktifkan blok ini: ---
        // confiner.m_Damping = 0f;
        // confiner.m_BoundingShape2D = polyCollider;
        // confiner.InvalidateCache();
        // if (cmCam != null) cmCam.PreviousStateIsValid = false;

        if (dampingRoutine != null)
            StopCoroutine(dampingRoutine);
        dampingRoutine = StartCoroutine(EnableCornerDampingNextFrame(confiner));
    }

    private IEnumerator EnableCornerDampingNextFrame(CinemachineConfiner2D confiner)
    {
        yield return null;

        if (confiner != null)
        {
            // Cinemachine 3.x (jika Cinemachine 2.x ganti menjadi: confiner.m_Damping = cornerDamping;)
            confiner.Damping = cornerDamping;
        }

        dampingRoutine = null;
    }

    private bool TryBuildExactTilemapPaths(out List<Vector2[]> paths)
    {
        paths = new List<Vector2[]>();

        Tilemap[] tilemaps = GetComponentsInChildren<Tilemap>(includeInactive: false);
        if (tilemaps == null || tilemaps.Length == 0) return false;

        Grid referenceGrid = GetComponentInChildren<Grid>();
        if (referenceGrid == null)
            referenceGrid = tilemaps[0].layoutGrid;

        HashSet<Vector2Int> occupiedCells = new HashSet<Vector2Int>();
        int minX = int.MaxValue, maxX = int.MinValue;
        int minY = int.MaxValue, maxY = int.MinValue;

        foreach (Tilemap tm in tilemaps)
        {
            if (tm == null) continue;

            tm.CompressBounds();
            BoundsInt bounds = tm.cellBounds;

            foreach (Vector3Int pos in bounds.allPositionsWithin)
            {
                if (!tm.HasTile(pos)) continue;

                Vector3 worldCenter = tm.GetCellCenterWorld(pos);
                Vector3Int gridPos = referenceGrid != null
                    ? referenceGrid.WorldToCell(worldCenter)
                    : pos;

                Vector2Int cell = new Vector2Int(gridPos.x, gridPos.y);
                if (occupiedCells.Add(cell))
                {
                    if (cell.x < minX) minX = cell.x;
                    if (cell.x > maxX) maxX = cell.x;
                    if (cell.y < minY) minY = cell.y;
                    if (cell.y > maxY) maxY = cell.y;
                }
            }
        }

        if (occupiedCells.Count == 0) return false;

        if (fillInteriorHoles)
            FillHoles(occupiedCells, minX, maxX, minY, maxY);

        List<GridEdge> allEdges = new List<GridEdge>();
        foreach (Vector2Int c in occupiedCells)
        {
            if (!occupiedCells.Contains(new Vector2Int(c.x, c.y - 1)))
                allEdges.Add(new GridEdge(new Vector2Int(c.x, c.y), new Vector2Int(c.x + 1, c.y)));

            if (!occupiedCells.Contains(new Vector2Int(c.x + 1, c.y)))
                allEdges.Add(new GridEdge(new Vector2Int(c.x + 1, c.y), new Vector2Int(c.x + 1, c.y + 1)));

            if (!occupiedCells.Contains(new Vector2Int(c.x, c.y + 1)))
                allEdges.Add(new GridEdge(new Vector2Int(c.x + 1, c.y + 1), new Vector2Int(c.x, c.y + 1)));

            if (!occupiedCells.Contains(new Vector2Int(c.x - 1, c.y)))
                allEdges.Add(new GridEdge(new Vector2Int(c.x, c.y + 1), new Vector2Int(c.x, c.y)));
        }

        Dictionary<Vector2Int, List<int>> outgoing = new Dictionary<Vector2Int, List<int>>();
        for (int i = 0; i < allEdges.Count; i++)
        {
            Vector2Int start = allEdges[i].from;
            if (!outgoing.TryGetValue(start, out var list))
            {
                list = new List<int>(2);
                outgoing[start] = list;
            }
            list.Add(i);
        }

        bool[] used = new bool[allEdges.Count];

        for (int i = 0; i < allEdges.Count; i++)
        {
            if (used[i]) continue;

            List<Vector2Int> loopVertices = new List<Vector2Int>();
            int currentIdx = i;
            Vector2Int startVertex = allEdges[i].from;

            int safety = 0;
            while (!used[currentIdx] && safety++ <= allEdges.Count)
            {
                used[currentIdx] = true;
                GridEdge edge = allEdges[currentIdx];
                loopVertices.Add(edge.from);

                if (edge.to == startVertex)
                    break;

                if (!outgoing.TryGetValue(edge.to, out var candidates))
                    break;

                int nextIdx = -1;
                if (candidates.Count == 1)
                {
                    if (!used[candidates[0]]) nextIdx = candidates[0];
                }
                else
                {
                    int bestScore = int.MinValue;
                    for (int c = 0; c < candidates.Count; c++)
                    {
                        int candIdx = candidates[c];
                        if (used[candIdx]) continue;

                        int score = GetRightmostTurnPriority(edge.dir, allEdges[candIdx].dir);
                        if (score > bestScore)
                        {
                            bestScore = score;
                            nextIdx = candIdx;
                        }
                    }
                }

                if (nextIdx == -1) break;
                currentIdx = nextIdx;
            }

            if (loopVertices.Count < 3) continue;

            List<Vector2Int> simplified = SimplifyCollinear(loopVertices);
            if (simplified.Count < 3) continue;

            Vector2[] localPts = ConvertPadAndBevelLoop(simplified, referenceGrid);
            paths.Add(localPts);
        }

        return paths.Count > 0;
    }

    private Vector2[] ConvertPadAndBevelLoop(List<Vector2Int> gridLoop, Grid referenceGrid)
    {
        int count = gridLoop.Count;
        Vector2[] rawLocal = new Vector2[count];

        for (int i = 0; i < count; i++)
        {
            Vector3Int cellCorner = new Vector3Int(gridLoop[i].x, gridLoop[i].y, 0);
            Vector3 worldCorner = referenceGrid != null
                ? referenceGrid.CellToWorld(cellCorner)
                : (Vector3)(Vector2)gridLoop[i];

            rawLocal[i] = transform.InverseTransformPoint(worldCorner);
        }

        // Terapkan edgePadding jika diisi
        if (edgePadding != Vector2.zero)
        {
            Vector2[] padded = new Vector2[count];
            for (int i = 0; i < count; i++)
            {
                Vector2 prev = rawLocal[(i - 1 + count) % count];
                Vector2 curr = rawLocal[i];
                Vector2 next = rawLocal[(i + 1) % count];

                Vector2 tPrev = (curr - prev).normalized;
                Vector2 tCurr = (next - curr).normalized;

                Vector2 nPrev = new Vector2(tPrev.y, -tPrev.x);
                Vector2 nCurr = new Vector2(tCurr.y, -tCurr.x);

                Vector2 shiftPrev = new Vector2(nPrev.x * edgePadding.x, nPrev.y * edgePadding.y);
                Vector2 shiftCurr = new Vector2(nCurr.x * edgePadding.x, nCurr.y * edgePadding.y);

                padded[i] = curr + shiftPrev + shiftCurr;
            }
            rawLocal = padded;
        }

        // Tumpulkan sudut dalam (cekung) pada bentuk L/T/U menjadi kemiringan 45 derajat
        if (innerCornerBevel <= 0.01f)
            return rawLocal;

        List<Vector2> beveled = new List<Vector2>(count + 4);
        for (int i = 0; i < count; i++)
        {
            Vector2 prev = rawLocal[(i - 1 + count) % count];
            Vector2 curr = rawLocal[i];
            Vector2 next = rawLocal[(i + 1) % count];

            Vector2 e1 = curr - prev;
            Vector2 e2 = next - curr;
            float len1 = e1.magnitude;
            float len2 = e2.magnitude;

            if (len1 > 0.001f && len2 > 0.001f)
            {
                Vector2 u1 = e1 / len1;
                Vector2 u2 = e2 / len2;

                // Pada loop CCW, cross product negatif menandakan sudut cekung (sudut dalam huruf L)
                float cross = u1.x * u2.y - u1.y * u2.x;
                if (cross < -0.1f)
                {
                    float maxSafeBevel = Mathf.Min(len1, len2) * 0.45f;
                    float bevel = Mathf.Min(innerCornerBevel, maxSafeBevel);

                    beveled.Add(curr - u1 * bevel);
                    beveled.Add(curr + u2 * bevel);
                    continue;
                }
            }

            beveled.Add(curr);
        }

        return beveled.ToArray();
    }

    private static void FillHoles(HashSet<Vector2Int> occupied, int minX, int maxX, int minY, int maxY)
    {
        int padMinX = minX - 1;
        int padMaxX = maxX + 1;
        int padMinY = minY - 1;
        int padMaxY = maxY + 1;

        HashSet<Vector2Int> outside = new HashSet<Vector2Int>();
        Queue<Vector2Int> queue = new Queue<Vector2Int>();

        Vector2Int seed = new Vector2Int(padMinX, padMinY);
        outside.Add(seed);
        queue.Enqueue(seed);

        Vector2Int[] dirs = { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down };

        while (queue.Count > 0)
        {
            Vector2Int curr = queue.Dequeue();
            for (int i = 0; i < 4; i++)
            {
                Vector2Int next = curr + dirs[i];
                if (next.x < padMinX || next.x > padMaxX || next.y < padMinY || next.y > padMaxY)
                    continue;
                if (occupied.Contains(next) || !outside.Add(next))
                    continue;

                queue.Enqueue(next);
            }
        }

        for (int x = minX; x <= maxX; x++)
        {
            for (int y = minY; y <= maxY; y++)
            {
                Vector2Int cell = new Vector2Int(x, y);
                if (!outside.Contains(cell))
                    occupied.Add(cell);
            }
        }
    }

    private static int GetRightmostTurnPriority(Vector2Int inDir, Vector2Int outDir)
    {
        int cross = inDir.x * outDir.y - inDir.y * outDir.x;
        if (cross < 0) return 3;
        if (cross == 0 && inDir == outDir) return 2;
        if (cross > 0) return 1;
        return 0;
    }

    private static List<Vector2Int> SimplifyCollinear(List<Vector2Int> pts)
    {
        int count = pts.Count;
        List<Vector2Int> result = new List<Vector2Int>(count);

        for (int i = 0; i < count; i++)
        {
            Vector2Int prev = pts[(i - 1 + count) % count];
            Vector2Int curr = pts[i];
            Vector2Int next = pts[(i + 1) % count];

            Vector2Int d1 = curr - prev;
            Vector2Int d2 = next - curr;

            if (d1.x * d2.y - d1.y * d2.x != 0)
                result.Add(curr);
        }

        return result;
    }
}