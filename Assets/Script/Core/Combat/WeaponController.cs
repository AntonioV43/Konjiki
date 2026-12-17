using System.Collections;
using UnityEngine;

public class WeaponController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private WeaponSO currentWeapon;
    [SerializeField] private Transform firePoint;
    [SerializeField] private SpriteRenderer weaponRenderer;
    [SerializeField] private AudioSource audioSource;

    private IStatOwner statOwner;
    private ProjectileModifierHandler modifierHandler;

    private int currentAmmo;
    private bool isReloading;
    private float nextFireTime;
    private Coroutine burstCoroutine;
    private Vector2 currentAimDir = Vector2.right;

    public WeaponSO CurrentWeapon => currentWeapon;
    public int CurrentAmmo => currentAmmo;
    public bool IsReloading => isReloading;

    private void Awake()
    {
        statOwner = GetComponentInParent<IStatOwner>();
        modifierHandler = GetComponentInParent<ProjectileModifierHandler>();

        if (currentWeapon != null)
            EquipWeapon(currentWeapon);
    }

    public void EquipWeapon(WeaponSO newWeapon)
    {
        if (newWeapon == null) return;

        currentWeapon = newWeapon;
        currentAmmo = newWeapon.maxAmmo;
        isReloading = false;

        if (burstCoroutine != null)
        {
            StopCoroutine(burstCoroutine);
            burstCoroutine = null;
        }

        if (weaponRenderer != null && newWeapon.worldSprite != null)
            weaponRenderer.sprite = newWeapon.worldSprite;

        if (firePoint != null)
            firePoint.localPosition = newWeapon.muzzleOffset;
    }

    public void AimAt(Vector2 aimDir)
    {
        if (currentWeapon == null || aimDir.sqrMagnitude <= 0.0001f) return;

        currentAimDir = aimDir.normalized;
        UpdateWeaponVisual(currentAimDir);
    }

    public void RequestFire(Vector2 aimDir)
    {
        if (currentWeapon == null || isReloading || Time.time < nextFireTime) return;

        AimAt(aimDir);
        TryFire(currentAimDir);
    }

    public void RequestReload()
    {
        if (currentWeapon == null || !currentWeapon.useAmmo || isReloading) return;

        if (currentAmmo < currentWeapon.maxAmmo)
            StartCoroutine(ReloadRoutine());
    }

    private void UpdateWeaponVisual(Vector2 aimDir)
    {
        float angle = Mathf.Atan2(aimDir.y, aimDir.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0f, 0f, angle);

        // Balik sprite jika membidik ke kiri agar tidak terbalik
        if (weaponRenderer != null)
            weaponRenderer.flipY = (angle > 90f || angle < -90f);
    }

    private void TryFire(Vector2 aimDir)
    {
        if (currentWeapon.useAmmo && currentAmmo <= 0)
        {
            RequestReload();
            return;
        }

        if (currentWeapon.useAmmo)
            currentAmmo--;

        nextFireTime = Time.time + (1f / Mathf.Max(0.1f, currentWeapon.fireRate));

        int baseDamage = GetBaseDamage();

        ProjectileSpawnPlan plan;
        if (modifierHandler != null)
        {
            plan = modifierHandler.BuildSpawnPlan(
                currentWeapon.projectileSpeed,
                currentWeapon.projectileRange,
                baseDamage
            );
        }
        else
        {
            plan = new ProjectileSpawnPlan
            {
                burstCount = 1,
                radialCount = 1,
                spreadCount = 1,
                spreadAngle = 0f,
                burstInterval = 0f,
                speed = currentWeapon.projectileSpeed,
                range = currentWeapon.projectileRange,
                sizeMultiplier = 1f,
                damage = baseDamage
            };
        }

        // Gabungkan jumlah peluru & spread bawaan senjata dengan modifier
        plan.spreadCount = Mathf.Max(1, plan.spreadCount + (currentWeapon.baseProjectileCount - 1));
        if (plan.spreadAngle <= 0f)
            plan.spreadAngle = currentWeapon.baseSpreadAngle;

        if (burstCoroutine != null)
            StopCoroutine(burstCoroutine);

        if (plan.burstCount > 1 && plan.burstInterval > 0f)
            burstCoroutine = StartCoroutine(BurstFireRoutine(plan));
        else
            FireVolley(aimDir, plan);
    }

    private IEnumerator BurstFireRoutine(ProjectileSpawnPlan plan)
    {
        for (int b = 0; b < plan.burstCount; b++)
        {
            FireVolley(currentAimDir, plan);

            if (b < plan.burstCount - 1)
                yield return new WaitForSeconds(plan.burstInterval);
        }

        burstCoroutine = null;
    }

    private void FireVolley(Vector2 aimDir, ProjectileSpawnPlan plan)
    {
        if (currentWeapon.projectilePrefab == null) return;

        Vector3 spawnBasePos = firePoint != null ? firePoint.position : transform.position;
        int totalProjectiles = plan.radialCount * plan.spreadCount;
        int globalIndex = 0;

        float radialStep = 360f / plan.radialCount;

        for (int r = 0; r < plan.radialCount; r++)
        {
            Vector2 radialBaseDir = RotateVector(aimDir, radialStep * r);

            for (int s = 0; s < plan.spreadCount; s++)
            {
                float spreadOffset = 0f;
                if (plan.spreadCount > 1)
                {
                    float startAngle = -plan.spreadAngle * 0.5f;
                    float step = plan.spreadAngle / (plan.spreadCount - 1);
                    spreadOffset = startAngle + (step * s);
                }

                float randomJitter = Random.Range(-currentWeapon.inaccuracyAngle, currentWeapon.inaccuracyAngle);
                Vector2 dir = RotateVector(radialBaseDir, spreadOffset + randomJitter);
                Vector3 spawnOffset = Vector3.zero;

                if (modifierHandler != null)
                    modifierHandler.ApplyTrajectoryModifiers(globalIndex, totalProjectiles, ref dir, ref spawnOffset);

                SpawnSingleProjectile(spawnBasePos + spawnOffset, dir, plan);
                globalIndex++;
            }
        }

        PlayFireFeedback(spawnBasePos);
    }

    private void SpawnSingleProjectile(Vector3 pos, Vector2 dir, ProjectileSpawnPlan plan)
    {
        float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        Quaternion rot = Quaternion.Euler(0f, 0f, angle - 90f);

        GameObject projObj = Instantiate(currentWeapon.projectilePrefab, pos, rot);
        projObj.transform.localScale *= plan.sizeMultiplier;

        if (projObj.TryGetComponent<Projectile>(out var proj))
        {
            ProjectileRuntimeState state = modifierHandler != null
                ? modifierHandler.CreateRuntimeState(isOrbiting: false)
                : new ProjectileRuntimeState();

            proj.Init(statOwner, dir, plan.speed, plan.range, plan.damage, state);
        }
    }

    private IEnumerator ReloadRoutine()
    {
        isReloading = true;

        if (audioSource != null && currentWeapon.reloadSfx != null)
            audioSource.PlayOneShot(currentWeapon.reloadSfx);

        yield return new WaitForSeconds(currentWeapon.reloadDuration);

        currentAmmo = currentWeapon.maxAmmo;
        isReloading = false;
    }

    private void PlayFireFeedback(Vector3 pos)
    {
        if (currentWeapon.muzzleFlashPrefab != null)
        {
            GameObject flash = Instantiate(currentWeapon.muzzleFlashPrefab, pos, transform.rotation);
            Destroy(flash, 0.1f);
        }

        if (audioSource != null && currentWeapon.fireSfx != null)
            audioSource.PlayOneShot(currentWeapon.fireSfx);
    }

    private int GetBaseDamage()
    {
        if (statOwner is PlayerController pc && pc.Stats != null)
            return Mathf.Max(1, Mathf.RoundToInt(pc.Stats.Attack * currentWeapon.damageMultiplier));

        return Mathf.Max(1, Mathf.RoundToInt(10 * currentWeapon.damageMultiplier));
    }

    private static Vector2 RotateVector(Vector2 v, float degrees)
    {
        float rad = degrees * Mathf.Deg2Rad;
        float cos = Mathf.Cos(rad);
        float sin = Mathf.Sin(rad);
        return new Vector2(v.x * cos - v.y * sin, v.x * sin + v.y * cos).normalized;
    }
}