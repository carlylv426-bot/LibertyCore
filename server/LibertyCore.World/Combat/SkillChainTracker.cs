using LibertyCore.World.Networking;

namespace LibertyCore.World.Combat;

/// <summary>
/// Tracks LMB basic attack combo chains and timed active follow-up skill chain windows per session.
/// </summary>
public static class SkillChainTracker
{
    public const int DefaultComboResetIdleMs = 2600;

    /// <summary>
    /// Resolves the current LMB basic attack step for the active weapon, automatically resetting to step 0
    /// after <see cref="DefaultComboResetIdleMs"/> of idle time.
    /// </summary>
    public static SkillDefinition ResolveBasicAttackStep(
        WorldSessionState session,
        SkillDefinitionRegistry registry,
        DateTimeOffset now,
        int comboResetIdleMs = DefaultComboResetIdleMs)
    {
        if (session.LastAutoAttackUtc != DateTimeOffset.MinValue &&
            (now - session.LastAutoAttackUtc) > TimeSpan.FromMilliseconds(comboResetIdleMs))
        {
            session.AutoAttackComboStep = 0;
        }

        IReadOnlyList<SkillDefinition> chain = session.ActiveWeaponSlot == 1
            ? registry.SecondaryBasicChain
            : registry.GreatswordBasicChain;
        int idx = session.AutoAttackComboStep % chain.Count;
        return chain[idx];
    }

    /// <summary>
    /// Advances the LMB combo index and returns the next combo variant hash for hotbar slot sync (<c>0x12346878</c>).
    /// </summary>
    public static uint AdvanceBasicAttackStep(
        WorldSessionState session,
        SkillDefinitionRegistry registry,
        DateTimeOffset now)
    {
        IReadOnlyList<SkillDefinition> chain = session.ActiveWeaponSlot == 1
            ? registry.SecondaryBasicChain
            : registry.GreatswordBasicChain;
        int nextStep = (session.AutoAttackComboStep + 1) % chain.Count;
        session.AutoAttackComboStep = nextStep;
        session.LastAutoAttackUtc = now;
        return chain[nextStep].SkillHash;
    }

    public static void ResetBasicChain(WorldSessionState session)
    {
        session.AutoAttackComboStep = 0;
    }

    /// <summary>
    /// Opens timed follow-up chain windows for any registered skill whose <see cref="SkillDefinition.ChainPrevHash"/>
    /// matches <paramref name="castSkillHash"/>.
    /// </summary>
    public static void OnActiveSkillCast(
        WorldSessionState session,
        SkillDefinitionRegistry registry,
        uint castSkillHash,
        DateTimeOffset now)
    {
        PruneExpired(session, now);
        session.ActiveSkillChainsUtc.Remove(castSkillHash);

        foreach (SkillDefinition followUp in registry.GetChainFollowUps(castSkillHash))
        {
            if (followUp.IsBasicAttack)
            {
                continue;
            }

            int windowMs = followUp.ChainWindowMs > 0 ? followUp.ChainWindowMs : 3000;
            session.ActiveSkillChainsUtc[followUp.SkillHash] = now.AddMilliseconds(windowMs);
        }
    }

    public static bool IsChainOpen(WorldSessionState session, uint skillHash, DateTimeOffset now) =>
        session.ActiveSkillChainsUtc.TryGetValue(skillHash, out DateTimeOffset expiresAt) && now < expiresAt;

    public static void PruneExpired(WorldSessionState session, DateTimeOffset now)
    {
        if (session.ActiveSkillChainsUtc.Count == 0)
        {
            return;
        }

        List<uint>? expired = null;
        foreach (KeyValuePair<uint, DateTimeOffset> kv in session.ActiveSkillChainsUtc)
        {
            if (now >= kv.Value)
            {
                (expired ??= []).Add(kv.Key);
            }
        }

        if (expired is not null)
        {
            foreach (uint key in expired)
            {
                session.ActiveSkillChainsUtc.Remove(key);
            }
        }
    }
}
