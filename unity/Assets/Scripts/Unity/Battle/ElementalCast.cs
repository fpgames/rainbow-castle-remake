using RainbowEngine.Unity.HD2D;

namespace RainbowEngine.Unity.Battle
{
    // Values are also the family selector in HD2DCastSigil.
    public enum CastElement { None, Fire, Blast, Wind, Lightning }

    public readonly struct ElementalCast
    {
        public readonly CastElement Element;
        public readonly int Tier;
        public bool Enabled => Tier != 0;
        public float RadiusInHeights => Tier == 1 ? .69f : Tier == 2 ? .88f : 1.04f;

        // Lisa's second pose already has the extended wand. Keep it through release.
        public bool Channels => Tier == 3 && (Element == CastElement.Wind || Element == CastElement.Lightning);
        public HeroBattlePose ChargePose => Tier == 3 && !Channels ? HeroBattlePose.CastRelease :
            Tier == 2 ? HeroBattlePose.AttackStrike : HeroBattlePose.CastChant;
        public HeroBattlePose ReleasePose => Tier == 2 ? HeroBattlePose.AttackStrike : HeroBattlePose.CastRelease;

        private ElementalCast(CastElement element, int tier)
        {
            Element = element;
            Tier = tier;
        }

        // Enemy spells can borrow the same impact keys. Only the player spell families
        // below opt in. In particular, meteor and healing keep their own charge.
        public static ElementalCast Resolve(int skillId, bool playerSpell)
        {
            if (!playerSpell) return default;
            if (skillId >= 40 && skillId <= 42) return new ElementalCast(CastElement.Fire, skillId - 39);
            if (skillId >= 44 && skillId <= 46) return new ElementalCast(CastElement.Wind, skillId - 43);
            if (skillId >= 47 && skillId <= 49) return new ElementalCast(CastElement.Lightning, skillId - 46);
            if (skillId >= 50 && skillId <= 52) return new ElementalCast(CastElement.Blast, skillId - 49);
            return default;
        }
    }
}
