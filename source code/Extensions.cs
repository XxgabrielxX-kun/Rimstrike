using Verse;

namespace MisseisTaticos
{
    public enum MissileKind
    {
        None = 0,
        Toxic = 1,
        Incendiary = 2,
        Explosive = 3
    }

    /// <summary>No item (míssil guardado): qual tipo é e qual projétil ele lança.</summary>
    public class MissileItemExtension : DefModExtension
    {
        public MissileKind kind = MissileKind.None;
        public ThingDef projectile;
    }

    /// <summary>No projétil: o efeito do impacto.</summary>
    public class MissileEffectExtension : DefModExtension
    {
        public MissileKind kind = MissileKind.Explosive;
        public float radius = 7.9f;
        public int damage = 100;
        public float armorPenetration = 1f;
        public float fireChance = 0f;
        public int gasAmount = 255;
        public float gasRadius = 7f;
        public SoundDef explosionSound;
        public float trailSize = 1.8f;      // tamanho de cada baforada de fumaça do rastro
        public int trailEveryTicks = 1;     // a cada quantos ticks solta fumaça (1 = todo tick)
        public int trailPuffs = 2;          // baforadas por vez
    }

    /// <summary>No armazém: capacidade de mísseis.</summary>
    public class WarehouseExtension : DefModExtension
    {
        public int capacity = 9;
    }

    /// <summary>No silo: alcance.</summary>
    public class SiloExtension : DefModExtension
    {
        public float maxRange = 90f;
        public float minRange = 6f;
        public SoundDef openSound;
        public SoundDef closeSound;
        public SoundDef couplingSound;
        public SoundDef countdownSound;
        public SoundDef launchSound;
        public int cooldownTicks = 7500;   // recarga depois de um lançamento (60 ticks = 1 s; 2500 = 1 hora do jogo)
        public int launchDelayTicks = 600; // contagem regressiva antes do lançamento (60 ticks = 1 s)
    }

    [RimWorld.DefOf]
    public static class MTDefOf
    {
        public static JobDef MT_LoadMissileSilo;
        public static ThingDef MT_MissileSilo;
        public static ThingDef MT_MissileWarehouse;
        public static JobDef MT_StoreMissileWarehouse;
        public static JobDef MT_LoadSiloFromWarehouse;

        static MTDefOf()
        {
            RimWorld.DefOfHelper.EnsureInitializedInCtor(typeof(MTDefOf));
        }
    }
}
