using UnityEngine;

public enum BehaviourType
{
    Homing,   // Membelokkan arah peluru mengejar musuh terdekat
    Piercing, // Menembus N musuh sebelum hancur
    Boomerang // Terbang sampai batas range (atau saat kena musuh), lalu berbalik kembali ke player
}

[CreateAssetMenu(fileName = "NewBehaviourModifier", menuName = "Roguelike/Projectile Modifiers/Behaviour")]
public class BehaviourModifierSO : ProjectileModifierSO
{
    [Header("Behaviour Type")]
    public BehaviourType behaviourType = BehaviourType.Homing;

    [Header("Homing Settings")]
    [Tooltip("Radius deteksi musuh di sekitar peluru")]
    [Min(0.5f)] public float homingRadius = 6f;
    [Tooltip("Kecepatan belok peluru mengejar target (derajat per detik)")]
    [Min(10f)] public float homingTurnSpeed = 360f;

    [Header("Piercing Settings")]
    [Tooltip("Jumlah musuh tambahan yang dapat ditembus")]
    [Min(1)] public int pierceCount = 2;
    [Tooltip("Pengali damage setiap kali menembus musuh (1 = 100% utuh, 0.8 = berkurang 20%)")]
    [Range(0.2f, 1.5f)] public float pierceDamageMultiplier = 1f;

    [Header("Boomerang Settings")]
    [Tooltip("Pengali kecepatan saat peluru berbalik pulang ke player")]
    [Range(0.5f, 2.5f)] public float returnSpeedMultiplier = 1.2f;
    [Tooltip("Jarak tangkap saat peluru kembali menyentuh player")]
    [Min(0.2f)] public float catchRadius = 0.6f;

    private void Reset()
    {
        category = ModifierCategory.Behaviour;
    }

    public override void OnProjectileInit(Projectile projectile, ProjectileRuntimeState state)
    {
        switch (behaviourType)
        {
            case BehaviourType.Homing:
                state.homingRadius = Mathf.Max(state.homingRadius, homingRadius);
                state.homingTurnSpeed += homingTurnSpeed;
                break;

            case BehaviourType.Piercing:
                state.remainingPierce += pierceCount;
                state.pierceDamageMultiplier = Mathf.Min(state.pierceDamageMultiplier, pierceDamageMultiplier);
                break;

            case BehaviourType.Boomerang:
                state.isBoomerang = true;
                state.boomerangReturnSpeedMult = Mathf.Max(state.boomerangReturnSpeedMult, returnSpeedMultiplier);
                state.boomerangCatchRadius = Mathf.Max(state.boomerangCatchRadius, catchRadius);
                break;
        }
    }
}