using UnityEngine;

[CreateAssetMenu(fileName = "NewWeapon", menuName = "Roguelike/Weapons/Gun")]
public class WeaponSO : ScriptableObject
{
    [Header("Weapon Info")]
    public string weaponName = "Pistol";
    public Sprite icon;
    public Sprite worldSprite;

    [Header("Projectile Settings")]
    public GameObject projectilePrefab;
    [Min(0.1f)] public float fireRate = 4f; // Tembakan per detik
    [Min(0.1f)] public float projectileSpeed = 14f;
    [Min(0.1f)] public float projectileRange = 10f;
    [Range(0.1f, 5f)] public float damageMultiplier = 1f; // Pengali dari Attack player

    [Header("Weapon Base Spread")]
    [Min(1)] public int baseProjectileCount = 1; // Misal Shotgun = 5
    [Range(0f, 180f)] public float baseSpreadAngle = 0f;
    [Tooltip("Ketidakakuratan acak per tembakan (derajat)")]
    [Range(0f, 45f)] public float inaccuracyAngle = 2f;

    [Header("Ammo & Reload")]
    public bool useAmmo = true;
    [Min(1)] public int maxAmmo = 12;
    [Min(0.1f)] public float reloadDuration = 1.2f;

    [Header("Visual & Audio")]
    public Vector2 muzzleOffset = new Vector2(0.5f, 0f);
    public GameObject muzzleFlashPrefab;
    public AudioClip fireSfx;
    public AudioClip reloadSfx;
}