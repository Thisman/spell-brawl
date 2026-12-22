using System;

namespace SpellBrawl
{
    // Per-match experiment. The live catalogue and room checkpoints remain unchanged.
    public sealed class SpellTuning
    {
        public readonly string Spell;
        public readonly double Damage, Cooldown;

        public SpellTuning(string spell, double damage = 1, double cooldown = 1)
        {
            if (!Array.Exists(Cards.All, card => card.id == spell && card.category != "item"))
                throw new ArgumentException("Expected a spell ID (including bolt or an ultimate).", nameof(spell));
            if (!(damage >= 0 && damage <= 100)) throw new ArgumentOutOfRangeException(nameof(damage));
            if (!(cooldown > 0 && cooldown <= 100)) throw new ArgumentOutOfRangeException(nameof(cooldown));
            Spell = spell;
            Damage = damage;
            Cooldown = cooldown;
        }
    }
}
