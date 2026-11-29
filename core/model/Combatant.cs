using System.Diagnostics;
using ScopeCreep.Core.enums;

namespace ScopeCreep.Core.model;



public abstract class Combatant
{
    public string name { get; }
    public int    hp { get; private set; }
    public int    max_hp { get; }

    public bool is_down => hp <= 0;

    /** Active status effects and how many rounds each one has left. */
    public IReadOnlyDictionary<StatusEffect, int> statuses => status_rounds;

    private readonly Dictionary<StatusEffect, int> status_rounds = new();


    private Combatant(string name, int max_hp)
    {
        this.name = name;
        this.max_hp = max_hp;
        this.hp = max_hp;
    }

    internal void takeDamage(int amount) => hp = Math.Max(0, hp - amount);
    internal void heal(int amount)       => hp = Math.Min(hp + amount, max_hp);
    private void restoreFullHp()         => hp = max_hp;

    public bool hasStatus(StatusEffect effect) => status_rounds.ContainsKey(effect);

    /** Reapplying an effect refreshes its duration, it never stacks. */
    internal void applyStatus(StatusEffect effect, int rounds) => status_rounds[effect] = rounds;
    internal void removeStatus(StatusEffect effect)            => status_rounds.Remove(effect);


    /**
     *  Count one round off the effect. Returns true when the effect ran out and was removed.
     */
    internal bool tickStatus(StatusEffect effect)
    {
        int rounds_left = status_rounds[effect] - 1;

        if (rounds_left > 0)
        {
            status_rounds[effect] = rounds_left;
            return false;
        }

        status_rounds.Remove(effect);
        return true;
    }

    
    public sealed class Boss() : Combatant("The Ramen Bowl", MAX_HP)
    {
        /** HP per phase. Tuned so a phase lasts about 5 rounds at ~30 hero damage a round. */
        public const int MAX_HP = 150;

        public BossPhase phase { get; private set; } = BossPhase.PHASE_1;
        
        public bool can_advance_phase => phase == BossPhase.PHASE_1;
        
        public Element weakness => phase switch
        {
            BossPhase.PHASE_1 => Element.ICE,
            BossPhase.PHASE_2 => Element.FIRE,
            _ => throw new UnreachableException()
        };


        public void advancePhase()
        {
            phase = BossPhase.PHASE_2;
            
            this.restoreFullHp();
        }
    }


    public sealed class Hero : Combatant
    {
        public IReadOnlyList<Ability> abilities { get; }
        public bool                   has_acted { get; internal set; }
        public char                   parry_key { get; }
        public char                   dodge_key { get; }
        
        
        private Hero(string name, List<Ability> abilities, int max_hp, char parry_key, char dodge_key) : base(name, max_hp)
        {
            this.abilities = abilities;
            this.has_acted = false;
            this.parry_key = parry_key;
            this.dodge_key = dodge_key;
        }


        public static Hero coder() => new Hero(
            "The Coder",
            [
                new Ability.Self.CoffeeBreak(),
                new Ability.Offensive.Firewall(),
                new Ability.Support.GitRevert(),
                new Ability.Support.Hotfix()
            ],
            40,
            parry_key: 'q',
            dodge_key: 'w'
        );


        public static Hero designer() => new Hero(
            "The Designer",
            [
                new Ability.Self.CoffeeBreak(),
                new Ability.Offensive.FreezeFrame(),
                new Ability.Offensive.NegativeSpace(),
                new Ability.Offensive.PixelPerfect()
            ],
            40,
            parry_key: 'o',
            dodge_key: 'p'
        );
    }
}