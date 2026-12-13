using LibertyCore.World.Networking;

namespace LibertyCore.World.Combat;

/// <summary>
/// Applies structured non-damage <see cref="SkillEffectSpec"/> effects (Stun, Bind, DefenseGuard, HpHeal, MpRestore)
/// onto NPC targets or the player session.
/// </summary>
public static class SkillEffectProcessor
{
    public static void ApplyCastEffects(
        WorldSessionState session,
        IReadOnlyList<SkillEffectSpec> effects,
        DateTimeOffset now)
    {
        for (int i = 0; i < effects.Count; i++)
        {
            SkillEffectSpec eff = effects[i];
            switch (eff.Kind)
            {
                case SkillEffectKind.DefenseGuard:
                    session.BlockActiveUntilUtc = now.AddMilliseconds(eff.DurationMs > 0 ? eff.DurationMs : 2500);
                    break;

                case SkillEffectKind.HpHeal when eff.Magnitude > 0:
                    int maxHp = session.MaxHp > 0 ? session.MaxHp : 5562;
                    session.CurrentHp = Math.Min(maxHp, session.CurrentHp + eff.Magnitude);
                    break;

                case SkillEffectKind.MpRestore when eff.Magnitude > 0:
                    int maxMp = session.MaxMp > 0 ? session.MaxMp : 450;
                    session.CurrentMp = Math.Min(maxMp, session.CurrentMp + eff.Magnitude);
                    break;
            }
        }
    }

    public static void ApplyTargetHitEffects(
        NpcRuntimeState targetNpc,
        IReadOnlyList<SkillEffectSpec> effects,
        DateTimeOffset now,
        Random? rng = null)
    {
        if (effects.Count == 0 || targetNpc.CurrentHp <= 0)
        {
            return;
        }

        Random random = rng ?? Random.Shared;
        for (int i = 0; i < effects.Count; i++)
        {
            SkillEffectSpec eff = effects[i];
            if (eff.Chance < 1.0 && random.NextDouble() >= eff.Chance)
            {
                continue;
            }

            switch (eff.Kind)
            {
                case SkillEffectKind.Stun when eff.DurationMs > 0:
                {
                    DateTimeOffset until = now.AddMilliseconds(eff.DurationMs);
                    if (until > targetNpc.StunnedUntilUtc)
                    {
                        targetNpc.StunnedUntilUtc = until;
                        targetNpc.PendingHitAtUtc = null;
                    }
                    break;
                }

                case SkillEffectKind.Bind when eff.DurationMs > 0:
                {
                    DateTimeOffset until = now.AddMilliseconds(eff.DurationMs);
                    if (until > targetNpc.BoundUntilUtc)
                    {
                        targetNpc.BoundUntilUtc = until;
                    }
                    break;
                }
            }
        }
    }
}
