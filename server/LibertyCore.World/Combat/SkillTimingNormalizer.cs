namespace LibertyCore.Shared.World;

/// <summary>
/// Shared unit-normalization helpers ensuring skill timing fields are always consistent milliseconds
/// (never resolving to 0ms due to seconds-vs-milliseconds scaling).
/// </summary>
public static class SkillTimingNormalizer
{
    public const float RetailAttackSpeedBaseMs = 1350.0f;

    /// <summary>
    /// Converts a raw timing value that may be expressed in seconds (e.g. <c>0.385</c> or <c>1.035</c>)
    /// or already in milliseconds (e.g. <c>520</c> or <c>1398</c>) into integer milliseconds.
    /// </summary>
    public static int NormalizeToMilliseconds(double rawValue, int fallbackMs, int minMs = 100, int maxMs = 600000)
    {
        if (double.IsNaN(rawValue) || double.IsInfinity(rawValue) || rawValue <= 0.0)
        {
            return fallbackMs;
        }

        // Values <= 30.0 with fractional seconds or small integer seconds are treated as seconds -> ms.
        int ms = rawValue <= 30.0
            ? (int)Math.Round(rawValue * 1000.0)
            : (int)Math.Round(rawValue);

        return ms <= 0 ? fallbackMs : Math.Clamp(ms, minMs, maxMs);
    }

    public static (int CastTimeMs, int HitFrameMs, int AnimationDurationMs, int TimerAMs, int HitTimeMs) NormalizeSkillTimings(
        float skillDelaySec,
        float hitDelaySec,
        int explicitCastTimeMs,
        int explicitHitFrameMs,
        int explicitAnimationDurationMs,
        int explicitTimerAMs,
        int explicitHitTimeMs)
    {
        int timerAMs = explicitTimerAMs > 0
            ? explicitTimerAMs
            : (skillDelaySec > 0.05f && skillDelaySec <= 10.0f
                ? (int)MathF.Round(skillDelaySec * RetailAttackSpeedBaseMs)
                : 0);

        int hitTimeMs = explicitHitTimeMs > 0
            ? explicitHitTimeMs
            : (hitDelaySec > 0.01f && hitDelaySec <= 10.0f
                ? (int)MathF.Round(hitDelaySec * RetailAttackSpeedBaseMs)
                : 0);

        int animDurationMs = explicitAnimationDurationMs > 0
            ? explicitAnimationDurationMs
            : (timerAMs > 0
                ? timerAMs
                : (skillDelaySec > 0.05f ? NormalizeToMilliseconds(skillDelaySec, 1200, 120, 15000) : 0));

        int castTimeMs = explicitCastTimeMs > 0
            ? explicitCastTimeMs
            : (animDurationMs > 0 ? animDurationMs : 0);

        int hitFrameMs = explicitHitFrameMs > 0
            ? explicitHitFrameMs
            : (hitDelaySec > 0.01f && hitDelaySec <= 5.0f
                ? Math.Clamp((int)MathF.Round(hitDelaySec * 1000.0f), 120, 900)
                : (hitTimeMs > 0 ? Math.Clamp((int)MathF.Round(hitTimeMs / 1.35f), 120, 900) : 0));

        return (castTimeMs, hitFrameMs, animDurationMs, timerAMs, hitTimeMs);
    }
}
