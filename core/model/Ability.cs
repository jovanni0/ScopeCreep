using ScopeCreep.Core.enums;
using ScopeCreep.Core.status;

namespace ScopeCreep.Core.model;



public abstract record Ability
{
    public string name { get; }
    public int cost { get; }


    private Ability(string name, int cost)
    {
        this.name = name;
        this.cost = cost;
    }

    
    /**
     *  Offensive abilities deal damage only to the boss.
     */
    public abstract record Offensive : Ability
    {
        private Offensive(string name, int cost) : base(name, cost)
        { }
        
        public abstract void execute(Battle battle, Combatant.Hero user, Combatant.Boss target);


        /**
         *  Fire attack damage to the boss, with a chance to set it on fire when it hits.
         *  On a frozen boss the fire goes into the Thermal Shock instead, so it leaves no burn behind.
         */
        public sealed record Firewall() : Offensive("Firewall", 2)
        {
            public const int DAMAGE = 10;

            public override void execute(Battle battle, Combatant.Hero user, Combatant.Boss target)
            {
                bool is_thermal_shock = Battle.isThermalShock(target, Element.FIRE);
                bool is_hit           = battle.dealDamageToBoss(user, this, DAMAGE, Element.FIRE);

                if (is_hit && !is_thermal_shock)
                {
                    battle.tryApplyStatus(target, StatusEffect.BURN, StatusRules.BURN_CHANCE);
                }
            }
        }


        /**
         *  Ice attack damage to the boss, with a chance to freeze it when it hits.
         */
        public sealed record FreezeFrame() : Offensive("Freeze Frame", 2)
        {
            public const int DAMAGE = 10;

            public override void execute(Battle battle, Combatant.Hero user, Combatant.Boss target)
            {
                bool is_hit = battle.dealDamageToBoss(user, this, DAMAGE, Element.ICE);

                if (is_hit)
                {
                    battle.tryApplyStatus(target, StatusEffect.FREEZE, StatusRules.FREEZE_CHANCE);
                }
            }
        }


        /**
         *  Big hitter attack damage, with high change of the boss dodging it.
         */
        public sealed record PixelPerfect() : Offensive("Pixel Perfect", 3)
        {
            public const int DAMAGE = 20;

            public override void execute(Battle battle, Combatant.Hero user, Combatant.Boss target)
            {
                battle.dealDamageToBoss(user, this, DAMAGE, Element.NONE);
            }
        }


        /**
         *  Defense drop and attack drop on the boss. Recasting it only refreshes the durations.
         */
        public sealed record NegativeSpace() : Offensive("Negative Space", 3)
        {
            public override void execute(Battle battle, Combatant.Hero user, Combatant.Boss target)
            {
                if (!battle.tryHit(user, this)) return;

                battle.applyStatus(target, StatusEffect.DEFENSE_DROP);
                battle.applyStatus(target, StatusEffect.ATTACK_DROP);
            }
        }
    }


    /**
     *  Support abilities help other heroes.
     */
    public abstract record Support : Ability
    {
        private Support(string name, int cost) : base(name, cost)
        { }

        public abstract void execute(Battle battle, Combatant.Hero receiver);


        /**
         *  Heals one teammate.
         */
        public sealed record Hotfix() : Support("Hotfix", 3)
        {
            public const int HEAL = 15;

            public override void execute(Battle battle, Combatant.Hero receiver)
            {
                battle.heal(receiver, HEAL);
            }
        }


        /**
         *  Removes every debuff from one ally. A frozen ally thaws in time to act this round.
         */
        public sealed record GitRevert() : Support("Git Revert", 1)
        {
            public override void execute(Battle battle, Combatant.Hero receiver)
            {
                battle.cleanse(receiver);
            }
        }
    }


    /**
     *  Self abilities are used by the hero on themselves.
     */
    public abstract record Self : Ability
    {
        private Self(string name, int cost) : base(name, cost)
        { }

        public abstract void execute(Battle battle, Combatant.Hero user);


        /**
         *  The hero skips their turn and gain +2SP to the pool.
         */
        public sealed record CoffeeBreak() : Self("Coffee Break", 0)
        {
            public const int SP_GAIN = 2;

            public override void execute(Battle battle, Combatant.Hero user)
            {
                battle.gainSpiritPoints(SP_GAIN);
            }
        }
    }
}
