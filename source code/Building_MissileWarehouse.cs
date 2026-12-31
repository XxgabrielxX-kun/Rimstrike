using System.Collections.Generic;
using System.Text;
using RimWorld;
using UnityEngine;
using Verse;

namespace MisseisTaticos
{
    /// <summary>Armazém reforçado: guarda mísseis dentro da estrutura.</summary>
    public class Building_MissileWarehouse : Building, IThingHolder
    {
        private ThingOwner<Thing> innerContainer;
        public bool autoStore = true;

        public Building_MissileWarehouse()
        {
            innerContainer = new ThingOwner<Thing>(this, false, LookMode.Deep);
        }

        public int Capacity
        {
            get
            {
                WarehouseExtension ext = def.GetModExtension<WarehouseExtension>();
                return ext != null ? ext.capacity : 9;
            }
        }

        public int Count { get { return innerContainer.Count; } }
        public bool Full { get { return innerContainer.Count >= Capacity; } }

        public bool AcceptsMissile(Thing t)
        {
            if (t == null || Full) return false;
            MissileItemExtension ext = t.def.GetModExtension<MissileItemExtension>();
            return ext != null && ext.projectile != null;
        }

        public int CountOf(MissileKind kind)
        {
            int n = 0;
            for (int i = 0; i < innerContainer.Count; i++)
            {
                MissileItemExtension ext = innerContainer[i].def.GetModExtension<MissileItemExtension>();
                if (ext != null && ext.kind == kind) n++;
            }
            return n;
        }

        /// <summary>Primeiro míssil guardado que o silo aceita (respeita o tipo escolhido no silo).</summary>
        public Thing FindMissileFor(Building_MissileSilo silo)
        {
            for (int i = 0; i < innerContainer.Count; i++)
            {
                if (silo.AcceptsMissile(innerContainer[i])) return innerContainer[i];
            }
            return null;
        }

        public bool Store(Thing carried)
        {
            if (!AcceptsMissile(carried)) return false;
            return innerContainer.TryAdd(carried, true);
        }

        private void EjectKind(MissileKind kind)
        {
            for (int i = 0; i < innerContainer.Count; i++)
            {
                Thing t = innerContainer[i];
                MissileItemExtension ext = t.def.GetModExtension<MissileItemExtension>();
                if (ext != null && ext.kind == kind)
                {
                    innerContainer.Remove(t);
                    GenPlace.TryPlaceThing(t, InteractionCell, Map, ThingPlaceMode.Near);
                    return;
                }
            }
        }

        private static string KindName(MissileKind k) { return Building_MissileSilo.KindLabel(k); }

        public override IEnumerable<Gizmo> GetGizmos()
        {
            foreach (Gizmo g in base.GetGizmos()) yield return g;
            if (Faction != Faction.OfPlayer) yield break;

            Command_Toggle auto = new Command_Toggle();
            auto.defaultLabel = "MT_WhAutoLabel".Translate();
            auto.defaultDesc = "MT_WhAutoDesc".Translate();
            auto.icon = ContentFinder<Texture2D>.Get("UI/MT_Icon_Warehouse", true);
            auto.isActive = () => autoStore;
            auto.toggleAction = delegate { autoStore = !autoStore; };
            yield return auto;

            MissileKind[] kinds = { MissileKind.Toxic, MissileKind.Incendiary, MissileKind.Explosive };
            string[] icons = { "UI/MT_Icon_Toxic", "UI/MT_Icon_Incendiary", "UI/MT_Icon_Explosive" };
            for (int i = 0; i < kinds.Length; i++)
            {
                MissileKind k = kinds[i];
                Command_Action take = new Command_Action();
                take.defaultLabel = "MT_WhTakeLabel".Translate(KindName(k)).ToString() + " (" + CountOf(k) + ")";
                take.defaultDesc = "MT_WhTakeDesc".Translate();
                take.icon = ContentFinder<Texture2D>.Get(icons[i], true);
                if (CountOf(k) == 0) take.Disable("MT_WhTakeNone".Translate().ToString());
                take.action = delegate { EjectKind(k); };
                yield return take;
            }
        }

        public override string GetInspectString()
        {
            string s = base.GetInspectString();
            StringBuilder sb = new StringBuilder();
            sb.Append("MT_WhInspStored".Translate(Count, Capacity).ToString());
            sb.Append("\n");
            sb.Append("MT_WhInspKinds".Translate(CountOf(MissileKind.Toxic), CountOf(MissileKind.Incendiary), CountOf(MissileKind.Explosive)).ToString());
            if (!autoStore) sb.Append("\n" + "MT_WhInspAutoOff".Translate().ToString());
            string extra = sb.ToString();
            return string.IsNullOrEmpty(s) ? extra : s + "\n" + extra;
        }

        // ---------- IThingHolder ----------

        public ThingOwner GetDirectlyHeldThings() { return innerContainer; }

        public void GetChildHolders(List<IThingHolder> outChildren)
        {
            ThingOwnerUtility.AppendThingHoldersFromThings(outChildren, GetDirectlyHeldThings());
        }

        // ---------- Ciclo de vida ----------

        public override void DeSpawn(DestroyMode mode = DestroyMode.Vanish)
        {
            if (Map != null && innerContainer.Count > 0)
            {
                innerContainer.TryDropAll(Position, Map, ThingPlaceMode.Near);
            }
            base.DeSpawn(mode);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Deep.Look(ref innerContainer, "innerContainer", this);
            Scribe_Values.Look(ref autoStore, "autoStore", true);
        }
    }
}
