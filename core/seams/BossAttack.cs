using ScopeCreep.Core.enums;

namespace ScopeCreep.Core.seams;



/**
 *  One boss attack. A debuff, if any, can land on each hero the attack hits (never on a dodge or parry).
 */
public record BossAttack(
    string        name,
    int           damage,
    bool          hits_all,
    StatusEffect? debuff        = null,
    double        debuff_chance = 0
);
