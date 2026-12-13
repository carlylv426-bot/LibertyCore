using LibertyCore.World.Networking;

namespace LibertyCore.Shared.World;

public readonly record struct CombatHitResult(int Amount, bool IsCritical);

/// <summary>
/// Data-driven combat math, cooldown tolerance, multi-hit stagger timing, and cleave/self-cast
/// target resolution for <see cref="WorldPacketRouter"/> and <see cref="LibertyCore.World.Handlers.CombatAndSkillEngine"/>.
/// </summary>
public static class CombatMath
{
    public const double CriticalMultiplier = 1.5;
    public const double CriticalChanceCap = 0.5;
    public const double DefaultBaseCritChance = 0.12;
    public const int DefenseScale = 1000;
    public const int CheckToleranceMs = 200;
    public const int MinCastGapMs = 200;
    public const int MultiHitStaggerMs = 110;
    public const float SelfCastReachCm = 800.0f;
    public const float MeleeCleaveRadiusCm = 350.0f;
    public const int MeleeCleaveMaxTargets = 3;

    /// <summary>
    /// Computes a single hit's damage with skill multiplier, variance, critical hit roll, and defense mitigation.
    /// </summary>
    public static CombatHitResult ComputeHit(
        int baseDamage,
        float damageMultiplier,
        int targetDefense,
        int attackerLevel = 1,
        int targetLevel = 1,
        double baseCritChance = DefaultBaseCritChance,
        Random? rng = null)
    {
        Random random = rng ?? Random.Shared;
        double mult = damageMultiplier > 0.05f ? damageMultiplier : 1.0;
        double variance = 0.94 + (random.NextDouble() * 0.12); // 0.94..1.06
        double raw = Math.Max(1.0, baseDamage) * mult * variance;

        int levelDiff = Math.Clamp(attackerLevel - Math.Max(1, targetLevel), -10, 10);
        if (levelDiff != 0)
        {
            raw *= 1.0 + (levelDiff * 0.02);
        }

        double critChance = Math.Clamp(baseCritChance, 0.0, CriticalChanceCap);
        bool isCritical = random.NextDouble() < critChance;
        if (isCritical)
        {
            raw *= CriticalMultiplier;
        }

        int defense = Math.Max(0, targetDefense);
        int amount = Math.Max(1, (int)Math.Round(raw * DefenseScale / (DefenseScale + defense)));
        return new CombatHitResult(amount, isCritical);
    }

    /// <summary>
    /// Checks whether a cooldown is ready with <see cref="CheckToleranceMs"/> client/server clock jitter tolerance.
    /// </summary>
    public static bool CooldownReady(DateTimeOffset now, DateTimeOffset readyAtUtc) =>
        now.AddMilliseconds(CheckToleranceMs) >= readyAtUtc;

    /// <summary>
    /// Computes server-side action lock duration from JSON timing without trapping defense blocks or basic swings
    /// in overly long lockouts.
    /// </summary>
    public static int ComputeActionLockMs(
        bool isDefenseBlock,
        bool isBasicAttack,
        int resolvedAnimMs,
        int resolvedCastMs,
        int fallbackLockMs)
    {
        if (isDefenseBlock)
        {
            return Math.Clamp(fallbackLockMs > 0 ? fallbackLockMs : 650, 350, 750);
        }

        int candidate = resolvedAnimMs > 0
            ? resolvedAnimMs
            : (resolvedCastMs > 0 ? resolvedCastMs : fallbackLockMs);

        return isBasicAttack
            ? Math.Clamp(candidate, 450, 1400)
            : Math.Clamp(candidate, 450, 1800);
    }

    /// <summary>
    /// Computes the hit landing offset in milliseconds for hit row <paramref name="hitIndex"/>.
    /// </summary>
    public static int ComputeHitLandMs(int baseImpactDelayMs, int hitIndex) =>
        Math.Max(100, baseImpactDelayMs) + (hitIndex * MultiHitStaggerMs);

    /// <summary>
    /// Resolves primary and optional melee cleave targets:
    /// starts with <paramref name="mainTarget"/> (or nearest living hostile within <see cref="SelfCastReachCm"/>),
    /// then adds nearby living hostiles inside <see cref="MeleeCleaveRadiusCm"/> for melee skills.
    /// </summary>
    public static List<NpcRuntimeState> ResolveCombatTargets(
        WorldSessionState session,
        NpcRuntimeState? mainTarget,
        float casterX,
        float casterY,
        bool allowMeleeCleave)
    {
        List<NpcRuntimeState> chosen = [];
        if (mainTarget is not null && mainTarget.CurrentHp > 0 && mainTarget.IsHostile)
        {
            chosen.Add(mainTarget);
        }
        else
        {
            float reachSq = SelfCastReachCm * SelfCastReachCm;
            NpcRuntimeState? nearest = session.SpawnedNpcs.Values
                .Where(n => n.CurrentHp > 0 && n.IsHostile &&
                            (((n.X - casterX) * (n.X - casterX)) + ((n.Y - casterY) * (n.Y - casterY))) <= reachSq)
                .OrderBy(n => ((n.X - casterX) * (n.X - casterX)) + ((n.Y - casterY) * (n.Y - casterY)))
                .FirstOrDefault();
            if (nearest is not null)
            {
                chosen.Add(nearest);
            }
        }

        if (!allowMeleeCleave || chosen.Count == 0)
        {
            return chosen;
        }

        NpcRuntimeState primary = chosen[0];
        float cleaveRadiusSq = MeleeCleaveRadiusCm * MeleeCleaveRadiusCm;
        foreach (NpcRuntimeState candidate in session.SpawnedNpcs.Values
            .Where(n => n.EntityId != primary.EntityId && n.CurrentHp > 0 && n.IsHostile &&
                        ((((n.X - primary.X) * (n.X - primary.X)) + ((n.Y - primary.Y) * (n.Y - primary.Y))) <= cleaveRadiusSq ||
                         (((n.X - casterX) * (n.X - casterX)) + ((n.Y - casterY) * (n.Y - casterY))) <= cleaveRadiusSq))
            .OrderBy(n => ((n.X - primary.X) * (n.X - primary.X)) + ((n.Y - primary.Y) * (n.Y - primary.Y)))
            .Take(MeleeCleaveMaxTargets - 1))
        {
            chosen.Add(candidate);
        }

        return chosen;
    }
}
