using ScopeCreep.Core.model;
using ScopeCreep.Core.seams;

namespace ScopeCreep.Core.boss;



/**
 *  The boss AI from the GDD: each turn, pick one of the current phase's attacks at random.
 */
public class BossBrain : I_BossBrain
{
    private readonly Random rng;


    public BossBrain(Random rng)
    {
        this.rng = rng;
    }


    public BossAttack pickAttack(BattleState state)
    {
        var attacks = BossAttacks.forPhase(state.boss.phase);
        return attacks[rng.Next(attacks.Count)];
    }
}
