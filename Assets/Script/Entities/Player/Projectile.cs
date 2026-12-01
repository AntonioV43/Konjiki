using System.Collections.Generic;
using UnityEngine;

public class Projectile : MonoBehaviour
{
    [Header("Collision Layers")]
    public LayerMask hitMask;  // Set ke layer "Enemy"
    public LayerMask wallMask; // Set ke layer "Wall" pada Tilemap tembok

    private IStatOwner attacker;
    private Transform attackerTransform;
    private Vector2 direction;
    private float speed;
    private float maxRange;
    private float traveledDistance;
    private int damage;
    private float elapsedTime;
    private Rigidbody2D rb;
    private CircleCollider2D circleCol;
    private ProjectileRuntimeState state;
    private readonly Dictionary<int, float> hitNextAllowedTime = new Dictionary<int, float>();
    private readonly Collider2D[] targetBuffer = new Collider2D[16];

    public Vector2 Direction => direction;
    public float Speed => speed;
    public float MaxRange => maxRange;
    public float TraveledDistance => traveledDistance;
    public int Damage => damage;
    public ProjectileRuntimeState State => state;

    private void Awake()
    {
        TryGetComponent(out circleCol);

        if (TryGetComponent(out rb))
        {
            rb.bodyType = RigidbodyType2D.Kinematic;
            rb.gravityScale = 0f;
            rb.linearDamping = 0f;
        }
    }

    public void Init(IStatOwner owner, Vector2 dir, float moveSpeed, float travelRange, int dmg, ProjectileRuntimeState runtimeState = null)
    {
        attacker = owner;
        attackerTransform = (owner as MonoBehaviour)?.transform;
        direction = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector2.up;
        speed = Mathf.Max(0.1f, moveSpeed);
        maxRange = Mathf.Max(0.1f, travelRange);
        traveledDistance = 0f;
        damage = dmg;
        elapsedTime = 0f;
        state = runtimeState ?? new ProjectileRuntimeState();
        hitNextAllowedTime.Clear();

        foreach (var mod in state.activeModifiers)
            mod.OnProjectileInit(this, state);

        UpdateRotation(direction);

        if (!state.isOrbiting)
        {
            if (wallMask.value != 0 && IsOverlappingWall())
            {
                Destroy(gameObject);
                return;
            }

            float maxLifetime = state.isBoomerang
                ? ((maxRange / speed) * 3f) + 2f
                : (maxRange / speed) + 2f;

            Destroy(gameObject, maxLifetime);
        }
    }

    public void SetDirection(Vector2 newDir)
    {
        if (newDir.sqrMagnitude <= 0.0001f) return;
        direction = newDir.normalized;
        UpdateRotation(direction);
    }

    public void SetOrbitTransform(Vector2 worldPos, Vector2 tangentDir)
    {
        if (rb != null)
            rb.MovePosition(worldPos);
        else
            transform.position = worldPos;

        if (tangentDir.sqrMagnitude > 0.0001f)
        {
            direction = tangentDir.normalized;
            UpdateRotation(direction);
        }
    }

    private float GetColliderRadius()
    {
        return circleCol != null
            ? circleCol.radius * Mathf.Max(transform.lossyScale.x, transform.lossyScale.y)
            : 0.1f;
    }

    private bool IsOverlappingWall()
    {
        ContactFilter2D filter = new ContactFilter2D();
        filter.SetLayerMask(wallMask);
        filter.useTriggers = true;

        Collider2D[] overlaps = new Collider2D[1];
        return Physics2D.OverlapCircle(transform.position, GetColliderRadius(), filter, overlaps) > 0;
    }

    private void FixedUpdate()
    {
        if (state != null && state.isOrbiting)
            return;

        float dt = Time.fixedDeltaTime;
        elapsedTime += dt;

        // 1. Fase Boomerang Return: arahkan peluru kembali ke posisi Player
        if (state != null && state.isBoomerang && state.isReturning)
        {
            if (attackerTransform == null)
            {
                Destroy(gameObject);
                return;
            }

            Vector2 toOwner = (Vector2)attackerTransform.position - (Vector2)transform.position;
            float distToOwner = toOwner.magnitude;

            if (distToOwner <= state.boomerangCatchRadius)
            {
                Destroy(gameObject);
                return;
            }

            direction = toOwner.normalized;
        }
        // 2. Behaviour Homing: belok mengejar musuh terdekat (aktif saat terbang maju maupun saat boomerang pulang)
        else if (state != null && state.homingRadius > 0f && state.homingTurnSpeed > 0f)
        {
            ApplyHomingSteering(dt);
        }

        float currentSpeed = (state != null && state.isBoomerang && state.isReturning)
            ? speed * state.boomerangReturnSpeedMult
            : speed;

        Vector2 moveStep;
        if (state != null && state.waveFrequency > 0f && state.waveAmplitude > 0f)
        {
            Vector2 perpendicular = new Vector2(-direction.y, direction.x);
            float waveOffset = Mathf.Sin(elapsedTime * state.waveFrequency) * state.waveAmplitude;
            Vector2 finalVelocity = (direction * currentSpeed) + (perpendicular * waveOffset);
            moveStep = finalVelocity * dt;
        }
        else
        {
            moveStep = direction * (currentSpeed * dt);
        }

        float stepDistance = moveStep.magnitude;
        if (stepDistance <= 0.0001f) return;

        // Cek batas jarak tempuh untuk fase maju
        if (state == null || !state.isBoomerang || !state.isReturning)
        {
            float remainingRange = maxRange - traveledDistance;
            if (stepDistance >= remainingRange)
            {
                moveStep = moveStep.normalized * remainingRange;
                stepDistance = remainingRange;
            }
        }

        if (wallMask.value != 0 && TryHandleWallSweep(moveStep.normalized, stepDistance))
            return;

        Vector2 nextPos = (Vector2)transform.position + moveStep;
        if (rb != null)
            rb.MovePosition(nextPos);
        else
            transform.position = nextPos;

        traveledDistance += stepDistance;
        UpdateRotation(moveStep);

        if (traveledDistance >= maxRange)
        {
            if (state != null && state.isBoomerang && !state.isReturning)
            {
                StartBoomerangReturn();
                return;
            }

            if (state == null || !state.isBoomerang)
                Destroy(gameObject);
        }
    }

    private void ApplyHomingSteering(float dt)
    {
        ContactFilter2D filter = new ContactFilter2D();
        filter.SetLayerMask(hitMask);
        filter.useTriggers = true;

        int count = Physics2D.OverlapCircle(transform.position, state.homingRadius, filter, targetBuffer);
        if (count <= 0) return;

        Transform bestTarget = null;
        float bestSqrDist = float.PositiveInfinity;
        Vector2 currentPos = transform.position;

        for (int i = 0; i < count; i++)
        {
            Collider2D col = targetBuffer[i];
            if (col == null) continue;

            if (!col.TryGetComponent<EnemyController>(out var enemy) || enemy.Stats.IsDead)
                continue;

            // Abaikan target yang baru saja ditusuk (kecuali boomerang yang sedang pulang)
            if (hitNextAllowedTime.TryGetValue(enemy.GetInstanceID(), out float nextTime) && Time.time < nextTime)
                continue;

            float sqrDist = ((Vector2)enemy.transform.position - currentPos).sqrMagnitude;
            if (sqrDist < bestSqrDist)
            {
                bestSqrDist = sqrDist;
                bestTarget = enemy.transform;
            }
        }

        if (bestTarget == null) return;

        Vector2 desiredDir = ((Vector2)bestTarget.position - currentPos).normalized;
        float currentAngle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        float targetAngle = Mathf.Atan2(desiredDir.y, desiredDir.x) * Mathf.Rad2Deg;

        float nextAngle = Mathf.MoveTowardsAngle(currentAngle, targetAngle, state.homingTurnSpeed * dt);
        float rad = nextAngle * Mathf.Deg2Rad;
        direction = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)).normalized;
    }

    private void StartBoomerangReturn()
    {
        if (state == null || state.isReturning) return;

        state.isReturning = true;
        // Reset daftar musuh yang pernah kena agar bisa terkena damage lagi saat peluru berbalik pulang
        hitNextAllowedTime.Clear();

        if (attackerTransform != null)
        {
            Vector2 toOwner = (Vector2)attackerTransform.position - (Vector2)transform.position;
            if (toOwner.sqrMagnitude > 0.0001f)
                SetDirection(toOwner.normalized);
        }
        else
        {
            SetDirection(-direction);
        }
    }

    private bool TryHandleWallSweep(Vector2 moveDir, float distance)
    {
        ContactFilter2D filter = new ContactFilter2D();
        filter.SetLayerMask(wallMask);
        filter.useTriggers = true;

        RaycastHit2D[] hits = new RaycastHit2D[1];
        int hitCount = Physics2D.CircleCast(transform.position, GetColliderRadius(), moveDir, filter, hits, distance + 0.02f);

        if (hitCount == 0) return false;

        RaycastHit2D hit = hits[0];
        if (Vector2.Dot(moveDir, hit.normal) >= 0f) return false;

        traveledDistance += hit.distance;

        if (state != null && state.remainingBounce > 0)
        {
            state.remainingBounce--;
            Vector2 safePos = hit.centroid + hit.normal * 0.02f;

            if (rb != null)
                rb.MovePosition(safePos);
            else
                transform.position = safePos;

            Vector2 reflected = Vector2.Reflect(direction, hit.normal).normalized;
            SetDirection(reflected);
            return true;
        }

        Destroy(gameObject);
        return true;
    }

    private void UpdateRotation(Vector2 lookDir)
    {
        if (lookDir.sqrMagnitude <= 0.0001f) return;
        float angle = Mathf.Atan2(lookDir.y, lookDir.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0f, 0f, angle - 90f);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        int otherLayerBit = 1 << other.gameObject.layer;

        if ((otherLayerBit & wallMask) != 0)
        {
            if (state != null && state.isOrbiting) return;
            if (state == null || state.remainingBounce <= 0)
                Destroy(gameObject);
            return;
        }

        if ((otherLayerBit & hitMask) == 0)
            return;

        if (!other.TryGetComponent<EnemyController>(out var enemy))
            return;

        int targetId = enemy.GetInstanceID();
        if (hitNextAllowedTime.TryGetValue(targetId, out float nextAllowed) && Time.time < nextAllowed)
            return;

        hitNextAllowedTime[targetId] = state.isOrbiting ? Time.time + 0.45f : float.PositiveInfinity;

        if (StatManager.Instance != null)
            StatManager.Instance.DealDamageWithDefense(attacker, enemy, damage);

        Vector2 hitPoint = other.ClosestPoint(transform.position);
        foreach (var mod in state.activeModifiers)
            mod.OnProjectileHit(this, attacker, enemy, hitPoint);

        // Prioritas 1: Piercing menembus musuh
        if (state.remainingPierce > 0)
        {
            state.remainingPierce--;
            damage = Mathf.Max(1, Mathf.RoundToInt(damage * state.pierceDamageMultiplier));
            return;
        }

        // Prioritas 2: Boomerang langsung berbalik pulang jika mengenai musuh saat fase maju
        if (!state.isOrbiting && state.isBoomerang && !state.isReturning)
        {
            StartBoomerangReturn();
            return;
        }

        // Prioritas 3: Bounce memantul dari musuh
        if (!state.isOrbiting && state.bounceOnEnemy && state.remainingBounce > 0)
        {
            state.remainingBounce--;
            Vector2 normal = ((Vector2)transform.position - hitPoint).normalized;
            if (normal.sqrMagnitude < 0.001f) normal = -direction;

            Vector2 reflected = Vector2.Reflect(direction, normal).normalized;
            transform.position += (Vector3)(normal * 0.1f);
            SetDirection(reflected);
            return;
        }

        Destroy(gameObject);
    }
}