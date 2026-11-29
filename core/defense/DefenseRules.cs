using ScopeCreep.Core.enums;

namespace ScopeCreep.Core.defense;



/**
 *  The timing rules of the dodge & parry quick time event. All tuning numbers for it live here.
 *
 *  Every boss attack has an impact moment, and each targeted hero gets two ways to answer it:
 *    - dodge: the hero's own key (F / J), pressed close to the impact. No damage, no reward.
 *    - parry: a random key from Z X C V B N M, shown with a closing ring, pressed right on the impact.
 *      No damage, +SP, and the boss takes the damage it would have dealt. A wrong key, or the parry key
 *      at the wrong time, means taking the hit: going for the parry is a gamble.
 *  The first press decides, so mashing doesn't work.
 */
public static class DefenseRules
{
    /** How far from the impact (in seconds, either side) the parry key still counts. */
    public const double PARRY_WINDOW = 0.035;

    /** How far from the impact (in seconds, either side) the dodge key still counts. */
    public const double DODGE_WINDOW = 0.12;

    /** The keys a parry can ask for: the bottom letter row of a QWERTY keyboard. */
    public const string PARRY_KEYS = "ZXCVBNM";

    /** The boss winds up for a random time before throwing, so the timing can't be memorized. */
    public const double MIN_TELL = 0.15;
    public const double MAX_TELL = 0.5;

    /** How long the projectile flies, from leaving the boss to the impact. Always the same, so the player learns to read it. */
    public const double FLIGHT_TIME = 0.35;

    /** Spirit Points a parry adds to the shared pool. Besides this, the boss takes the damage it would have dealt. */
    public const int PARRY_SP_GAIN = 1;


    /**
     *  Judge a press of the hero's dodge key by how far it was from the impact, in seconds
     *  (negative = early, positive = late).
     */
    public static DefenseResult judgeDodge(double press_offset) =>
        Math.Abs(press_offset) <= DODGE_WINDOW ? DefenseResult.DODGE : DefenseResult.HIT;


    /**
     *  Judge a press of the right parry key the same way. Off the beat, it's a hit.
     */
    public static DefenseResult judgeParry(double press_offset) =>
        Math.Abs(press_offset) <= PARRY_WINDOW ? DefenseResult.PARRY : DefenseResult.HIT;


    /**
     *  Pick the parry key for one hero. Heroes targeted by the same attack never share a key.
     */
    public static char rollParryKey(Random rng, IEnumerable<char> taken)
    {
        var free = PARRY_KEYS.Except(taken).ToArray();
        return free[rng.Next(free.Length)];
    }


    /**
     *  Pick a random wind-up time before the boss throws.
     */
    public static double rollTell(Random rng) => MIN_TELL + rng.NextDouble() * (MAX_TELL - MIN_TELL);
}
