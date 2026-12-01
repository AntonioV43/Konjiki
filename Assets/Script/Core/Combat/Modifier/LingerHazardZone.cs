using System.Collections.Generic;
using UnityEngine;

public class LingerHazardZone : MonoBehaviour
{
    private IStatOwner attacker;
    private LayerMask hitMask;
    private float radius;
    private float duration;
    private float tickInterval;
    private int damagePerTick;

    private float elapsed;
    private float nextTickTime;
    private readonly Collider2D[] overlapBuffer = new Collider2D[24];
    private readonly HashSet<int> damagedThisTick = new HashSet<int>();

    public void Init(
        IStatOwner owner,
        LayerMask targetMask,
        float zoneRadius,
        float zoneDuration,
        float interval,
        int tickDamage,
        Color visualColor,
        bool drawFallbackRing)
    {
        attacker = owner;
        hitMask = targetMask;
        radius = Mathf.Max(0.2f, zoneRadius);
        duration = Mathf.Max(0.1f, zoneDuration);
        tickInterval = Mathf.Max(0.05f, interval);
        damagePerTick = Mathf.Max(1, tickDamage);

        elapsed = 0f;
        nextTickTime = 0f;

        if (drawFallbackRing)
            CreateFallbackVisual(visualColor);
    }

    private void Update()
    {
        elapsed += Time.deltaTime;
        if (elapsed >= duration)
        {
            Destroy(gameObject);
            return;
        }

        if (Time.time >= nextTickTime)
        {
            nextTickTime = Time.time + tickInterval;
            ApplyTickDamage();
        }
    }

    private void ApplyTickDamage()
    {
        if (StatManager.Instance == null) return;

        ContactFilter2D filter = new ContactFilter2D();
        filter.SetLayerMask(hitMask);
        filter.useTriggers = true;

        int count = Physics2D.OverlapCircle(transform.position, radius, filter, overlapBuffer);
        damagedThisTick.Clear();

        for (int i = 0; i < count; i++)
        {
            Collider2D col = overlapBuffer[i];
            if (col == null) continue;

            if (!col.TryGetComponent<EnemyController>(out var enemy) || enemy.Stats.IsDead)
                continue;

            int id = enemy.GetInstanceID();
            if (!damagedThisTick.Add(id))
                continue;

            StatManager.Instance.DealDamageWithDefense(attacker, enemy, damagePerTick);
        }
    }

    private void CreateFallbackVisual(Color color)
    {
        LineRenderer lr = gameObject.AddComponent<LineRenderer>();
        lr.useWorldSpace = false;
        lr.loop = true;
        lr.widthMultiplier = 0.06f;
        lr.sortingOrder = 5;
        lr.material = new Material(Shader.Find("Sprites/Default"));
        lr.startColor = color;
        lr.endColor = color;

        int segments = 32;
        lr.positionCount = segments;
        for (int i = 0; i < segments; i++)
        {
            float rad = (i / (float)segments) * Mathf.PI * 2f;
            lr.SetPosition(i, new Vector3(Mathf.Cos(rad) * radius, Mathf.Sin(rad) * radius, 0f));
        }
    }
}