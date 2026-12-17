using System.Collections.Generic;
using UnityEngine;

public enum ModifierCategory
{
    Quantity,
    Trajectory,
    Behaviour,
    Elemental,
    OnHit,
    Utils
}

public struct ProjectileSpawnPlan
{
    public int burstCount;
    public int radialCount;
    public int spreadCount;
    public float spreadAngle;
    public float burstInterval;
    public float speed;
    public float range;
    public float sizeMultiplier;
    public int damage;
}

public class ProjectileRuntimeState
{
    // Trajectory state
    public int remainingBounce = 0;
    public bool bounceOnEnemy = false;
    public float waveFrequency = 0f;
    public float waveAmplitude = 0f;
    public bool isOrbiting = false;

    // Behaviour: Piercing
    public int remainingPierce = 0;
    public float pierceDamageMultiplier = 1f;

    // Behaviour: Homing
    public float homingRadius = 0f;
    public float homingTurnSpeed = 0f;

    // Behaviour: Boomerang
    public bool isBoomerang = false;
    public bool isReturning = false;
    public float boomerangReturnSpeedMult = 1.2f;
    public float boomerangCatchRadius = 0.6f;

    public List<ProjectileModifierSO> activeModifiers = new List<ProjectileModifierSO>();
}