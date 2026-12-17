using System.Collections.Generic;
using UnityEngine;

public enum OnHitType
{
    Explode, // Memicu ledakan area di titik tabrakan
    Chain,   // Memantulkan sambaran petir ke musuh terdekat secara berantai
    Linger   // Meninggalkan zona hazard di titik tabrakan yang melukai musuh per detik
}

[CreateAssetMenu(fileName = "NewOnHitModifier", menuName = "Roguelike/Projectile Modifiers/OnHit")]
public class OnHitModifierSO : ProjectileModifierSO
{
    [Header("OnHit Type")]
    public OnHitType onHitType = OnHitType.Explode;

    [Tooltip("Peluang efek aktif saat mengenai musuh (1 = 100% selalu aktif)")]
    [Range(0f, 1f)] public float triggerChance = 1f;

    [Header("Explode Settings")]
    [Tooltip("Radius ledakan di sekitar titik tabrakan")]
    [Min(0.3f)] public float explosionRadius = 2.2f;
    [Tooltip("Pengali damage ledakan dari damage proyektil")]
    [Range(0.1f, 3f)] public float explosionDamageMultiplier = 0.75f;
    [Tooltip("Aktifkan jika musuh utama yang tertembak juga ikut terkena damage ledakan")]
    public bool damagePrimaryTarget = false;
    [Tooltip("Prefab efek visual ledakan (opsional)")]
    public GameObject explosionVfxPrefab;

    [Header("Chain Settings")]
    [Tooltip("Jumlah maksimal lompatan ke musuh lain")]
    [Min(1)] public int chainCount = 3;
    [Tooltip("Jarak maksimal antar musuh untuk sambaran berikutnya")]
    [Min(0.5f)] public float chainRadius = 4.5f;
    [Tooltip("Pengali damage untuk lompatan pertama")]
    [Range(0.1f, 2f)] public float chainDamageMultiplier = 0.7f;
    [Tooltip("Pengali pengurangan damage tiap lompatan berikutnya (misal 0.85 = turun 15% per lompatan)")]
    [Range(0.2f, 1.2f)] public float chainDamageDecay = 0.85f;
    public Color chainLineColor = new Color(0.4f, 0.85f, 1f, 1f);
    [Min(0.05f)] public float chainLineDuration = 0.15f;

    [Header("Linger Settings")]
    [Tooltip("Radius zona hazard yang tertinggal")]
    [Min(0.3f)] public float lingerRadius = 1.8f;
    [Tooltip("Durasi aktif zona hazard (detik)")]
    [Min(0.2f)] public float lingerDuration = 3f;
    [Tooltip("Jeda waktu antar tick damage (detik)")]
    [Min(0.1f)] public float tickInterval = 0.5f;
    [Tooltip("Pengali damage per tick dari damage proyektil")]
    [Range(0.05f, 2f)] public float lingerDamageMultiplier = 0.35f;
    public Color lingerZoneColor = new Color(0.3f, 0.95f, 0.45f, 0.85f);
    [Tooltip("Prefab visual zona hazard (opsional, jika kosong otomatis membuat lingkaran)")]
    public GameObject lingerZonePrefab;

    private static readonly Collider2D[] sharedOverlapBuffer = new Collider2D[32];

    private void Reset()
    {
        category = ModifierCategory.OnHit;
    }

    public override void OnProjectileHit(Projectile projectile, IStatOwner attacker, EnemyController target, Vector2 hitPoint)
    {
        if (StatManager.Instance == null || projectile == null) return;
        if (triggerChance < 1f && Random.value > triggerChance) return;

        switch (onHitType)
        {
            case OnHitType.Explode:
                TriggerExplode(projectile, attacker, target, hitPoint);
                break;

            case OnHitType.Chain:
                TriggerChain(projectile, attacker, target, hitPoint);
                break;

            case OnHitType.Linger:
                TriggerLinger(projectile, attacker, hitPoint);
                break;
        }
    }

    private void TriggerExplode(Projectile projectile, IStatOwner attacker, EnemyController primaryTarget, Vector2 hitPoint)
    {
        ContactFilter2D filter = new ContactFilter2D();
        filter.SetLayerMask(projectile.hitMask);
        filter.useTriggers = true;

        int count = Physics2D.OverlapCircle(hitPoint, explosionRadius, filter, sharedOverlapBuffer);
        int aoeDamage = Mathf.Max(1, Mathf.RoundToInt(projectile.Damage * explosionDamageMultiplier));
        HashSet<int> hitIds = new HashSet<int>();

        for (int i = 0; i < count; i++)
        {
            Collider2D col = sharedOverlapBuffer[i];
            if (col == null) continue;

            if (!col.TryGetComponent<EnemyController>(out var enemy) || enemy.Stats.IsDead)
                continue;

            if (!damagePrimaryTarget && enemy == primaryTarget)
                continue;

            if (!hitIds.Add(enemy.GetInstanceID()))
                continue;

            StatManager.Instance.DealDamageWithDefense(attacker, enemy, aoeDamage);
        }

        if (explosionVfxPrefab != null)
        {
            GameObject vfx = Instantiate(explosionVfxPrefab, hitPoint, Quaternion.identity);
            vfx.transform.localScale = Vector3.one * (explosionRadius * 2f);
        }
    }

    private void TriggerChain(Projectile projectile, IStatOwner attacker, EnemyController primaryTarget, Vector2 hitPoint)
    {
        ContactFilter2D filter = new ContactFilter2D();
        filter.SetLayerMask(projectile.hitMask);
        filter.useTriggers = true;

        HashSet<int> visitedIds = new HashSet<int>();
        if (primaryTarget != null)
            visitedIds.Add(primaryTarget.GetInstanceID());

        List<Vector3> arcPoints = new List<Vector3>
        {
            primaryTarget != null ? primaryTarget.transform.position : (Vector3)hitPoint
        };

        Vector2 currentOrigin = arcPoints[0];
        float currentDamage = projectile.Damage * chainDamageMultiplier;

        for (int hop = 0; hop < chainCount; hop++)
        {
            int count = Physics2D.OverlapCircle(currentOrigin, chainRadius, filter, sharedOverlapBuffer);
            EnemyController nextEnemy = null;
            float closestSqrDist = float.PositiveInfinity;

            for (int i = 0; i < count; i++)
            {
                Collider2D col = sharedOverlapBuffer[i];
                if (col == null) continue;

                if (!col.TryGetComponent<EnemyController>(out var candidate) || candidate.Stats.IsDead)
                    continue;

                if (visitedIds.Contains(candidate.GetInstanceID()))
                    continue;

                float sqrDist = ((Vector2)candidate.transform.position - currentOrigin).sqrMagnitude;
                if (sqrDist < closestSqrDist)
                {
                    closestSqrDist = sqrDist;
                    nextEnemy = candidate;
                }
            }

            if (nextEnemy == null)
                break;

            visitedIds.Add(nextEnemy.GetInstanceID());
            int hopDamage = Mathf.Max(1, Mathf.RoundToInt(currentDamage));
            StatManager.Instance.DealDamageWithDefense(attacker, nextEnemy, hopDamage);

            currentOrigin = nextEnemy.transform.position;
            arcPoints.Add(currentOrigin);
            currentDamage *= chainDamageDecay;
        }

        if (arcPoints.Count > 1)
            SpawnChainVisual(arcPoints);
    }

    private void SpawnChainVisual(List<Vector3> points)
    {
        GameObject lineObj = new GameObject("ChainLightningVFX");
        LineRenderer lr = lineObj.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.positionCount = points.Count;
        lr.SetPositions(points.ToArray());
        lr.widthMultiplier = 0.08f;
        lr.sortingOrder = 10;
        lr.material = new Material(Shader.Find("Sprites/Default"));
        lr.startColor = chainLineColor;
        lr.endColor = chainLineColor;

        Destroy(lineObj, chainLineDuration);
    }

    private void TriggerLinger(Projectile projectile, IStatOwner attacker, Vector2 hitPoint)
    {
        GameObject zoneObj = lingerZonePrefab != null
            ? Instantiate(lingerZonePrefab, hitPoint, Quaternion.identity)
            : new GameObject("LingerHazardZone");

        zoneObj.transform.position = hitPoint;

        if (lingerZonePrefab != null)
            zoneObj.transform.localScale = Vector3.one * (lingerRadius * 2f);

        LingerHazardZone zone = zoneObj.GetComponent<LingerHazardZone>();
        if (zone == null)
            zone = zoneObj.AddComponent<LingerHazardZone>();

        int tickDamage = Mathf.Max(1, Mathf.RoundToInt(projectile.Damage * lingerDamageMultiplier));
        zone.Init(
            attacker,
            projectile.hitMask,
            lingerRadius,
            lingerDuration,
            tickInterval,
            tickDamage,
            lingerZoneColor,
            drawFallbackRing: lingerZonePrefab == null
        );
    }
}