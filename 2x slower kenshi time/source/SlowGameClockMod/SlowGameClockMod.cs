using Meitou.Modding;

namespace SlowGameClock;

/// <summary>
/// Makes Meitou's in-game clock and engine-owned game-hour conversions run at 50% speed.
/// This is a Harmony-only code mod; it does not replace any Meitou game files.
/// </summary>
public sealed class SlowGameClockMod : IMod
{
    public void Initialize(ModContext context)
    {
        TimeConstantPatcher.Install(context.Harmony, message => context.Log(message));
    }
}
