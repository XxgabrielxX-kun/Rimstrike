using System;
using RimWorld;
using UnityEngine;
using Verse;

namespace MisseisTaticos
{
    /// <summary>
    /// Míssil em voo: segue a trajetória em arco do projétil vanilla (animação do voo),
    /// deixa rastro de fumaça/fogo e detona no ponto de impacto conforme o tipo.
    /// </summary>
    public class Projectile_Missile : Projectile
    {
        public IntVec3 impactCell = IntVec3.Invalid;
        public Vector3 originPos = Vector3.zero;

        private MissileEffectExtension Fx
        {
            get { return def.GetModExtension<MissileEffectExtension>(); }
        }

        protected override void Tick()
        {
            base.Tick();
            if (!Spawned) return;

            MissileEffectExtension fx = Fx;
            Vector3 pos = DrawPos;
            float size = fx != null ? fx.trailSize : 1.8f;
            int every = fx != null ? Math.Max(1, fx.trailEveryTicks) : 1;
            int puffs = fx != null ? Math.Max(1, fx.trailPuffs) : 2;
            if (this.IsHashIntervalTick(every))
            {
                for (int i = 0; i < puffs; i++)
                {
                    Vector3 offset = new Vector3(Rand.Range(-0.25f, 0.25f), 0f, Rand.Range(-0.25f, 0.25f));
                    FleckMaker.ThrowSmoke(pos + offset, Map, size * Rand.Range(0.8f, 1.3f));
                }
            }
            if (fx != null && fx.kind == MissileKind.Incendiary && this.IsHashIntervalTick(2))
            {
                FleckMaker.ThrowFireGlow(pos, Map, 1.4f);
            }
        }

        /// <summary>
        /// Desenha o míssil com o drawSize do XML (Defs/MT_Missiles.xml), seguindo o arco do voo.
        /// Assim o tamanho do míssil voando é exatamente o que está no XML.
        /// </summary>
        protected override void DrawAt(Vector3 drawLoc, bool flip = false)
        {
            Vector2 size = def.graphicData != null ? def.graphicData.drawSize : Vector2.one;
            Vector3 dest = (impactCell.IsValid ? impactCell : Position).ToVector3Shifted();
            Vector3 dir = dest - originPos;
            dir.y = 0f;
            float dist = dir.magnitude;

            Vector3 pos = drawLoc;
            float angle = 0f;
            if (dist > 0.01f)
            {
                angle = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
                Vector3 cur = drawLoc - originPos;
                cur.y = 0f;
                float p = Mathf.Clamp01(cur.magnitude / dist);
                float f = def.projectile != null ? def.projectile.arcHeightFactor : 0f;
                if (f * f > dist * dist * 0.04f) f = dist * 0.2f;
                pos.z += f * 4f * p * (1f - p);
            }
            pos.y = AltitudeLayer.Skyfaller.AltitudeFor();
            Graphics.DrawMesh(MeshPool.GridPlane(size), pos, Quaternion.AngleAxis(angle, Vector3.up), Graphic.MatSingle, 0);
        }

        protected override void Impact(Thing hitThing, bool blockedByShield = false)
        {
            Map map = Map;
            IntVec3 cell = impactCell.IsValid ? impactCell : Position;
            Thing instigator = launcher;
            MissileEffectExtension fx = Fx;
            Destroy(DestroyMode.Vanish);

            if (map == null || fx == null) return;
            if (!cell.InBounds(map)) return;

            switch (fx.kind)
            {
                case MissileKind.Toxic:
                    DetonateToxic(map, cell, instigator, fx);
                    break;
                case MissileKind.Incendiary:
                    DetonateIncendiary(map, cell, instigator, fx);
                    break;
                default:
                    DetonateExplosive(map, cell, instigator, fx);
                    break;
            }
        }

        private void DetonateExplosive(Map map, IntVec3 cell, Thing instigator, MissileEffectExtension fx)
        {
            GenExplosion.DoExplosion(cell, map, fx.radius, DamageDefOf.Bomb, instigator,
                damAmount: fx.damage,
                armorPenetration: fx.armorPenetration,
                explosionSound: fx.explosionSound,
                chanceToStartFire: fx.fireChance,
                damageFalloff: true);
        }

        private void DetonateIncendiary(Map map, IntVec3 cell, Thing instigator, MissileEffectExtension fx)
        {
            ThingDef fuel = DefDatabase<ThingDef>.GetNamedSilentFail("Filth_Fuel");
            GenExplosion.DoExplosion(cell, map, fx.radius, DamageDefOf.Flame, instigator,
                damAmount: fx.damage,
                armorPenetration: fx.armorPenetration,
                explosionSound: fx.explosionSound,
                postExplosionSpawnThingDef: fuel,
                postExplosionSpawnChance: fuel != null ? 0.6f : 0f,
                postExplosionSpawnThingCount: 1,
                chanceToStartFire: fx.fireChance,
                damageFalloff: false);
        }

        private void DetonateToxic(Map map, IntVec3 cell, Thing instigator, MissileEffectExtension fx)
        {
            // GasType.ToxGas vem do jogo base; resolvido por nome para não quebrar caso mude.
            object gasType = null;
            try { gasType = Enum.Parse(typeof(GasType), "ToxGas"); }
            catch (Exception) { gasType = null; }

            if (gasType != null)
            {
                GenExplosion.DoExplosion(cell, map, fx.radius, DamageDefOf.Bomb, instigator,
                    damAmount: fx.damage,
                    armorPenetration: fx.armorPenetration,
                    explosionSound: fx.explosionSound,
                    postExplosionGasType: (GasType)gasType,
                    postExplosionGasRadiusOverride: fx.gasRadius,
                    postExplosionGasAmount: fx.gasAmount);
            }
            else
            {
                Log.Warning("[Tactical Missiles] GasType.ToxGas not found; the toxic missile made only a small explosion.");
                GenExplosion.DoExplosion(cell, map, fx.radius, DamageDefOf.Bomb, instigator,
                    damAmount: fx.damage, armorPenetration: fx.armorPenetration);
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref impactCell, "impactCell", IntVec3.Invalid);
            Scribe_Values.Look(ref originPos, "originPos", Vector3.zero);
        }
    }
}
