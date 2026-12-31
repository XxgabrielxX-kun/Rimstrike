using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace MisseisTaticos
{
    public class WorkGiver_LoadMissileSilo : WorkGiver_Scanner
    {
        public override ThingRequest PotentialWorkThingRequest
        {
            get { return ThingRequest.ForDef(MTDefOf.MT_MissileSilo); }
        }

        public override PathEndMode PathEndMode
        {
            get { return PathEndMode.Touch; }
        }

        public override bool ShouldSkip(Pawn pawn, bool forced = false)
        {
            List<Thing> silos = pawn.Map.listerThings.ThingsOfDef(MTDefOf.MT_MissileSilo);
            return silos.Count == 0;
        }

        private static Thing FindMissile(Pawn pawn, Building_MissileSilo silo)
        {
            return GenClosest.ClosestThingReachable(
                pawn.Position, pawn.Map,
                ThingRequest.ForGroup(ThingRequestGroup.HaulableEver),
                PathEndMode.ClosestTouch,
                TraverseParms.For(pawn, Danger.Deadly, TraverseMode.ByPawn, false),
                9999f,
                (Thing x) => silo.AcceptsMissile(x) && !x.IsForbidden(pawn) && pawn.CanReserve(x, 1, 1, null, false));
        }

        private static Building_MissileWarehouse FindWarehouse(Pawn pawn, Building_MissileSilo silo)
        {
            Building_MissileWarehouse best = null;
            float bestDist = float.MaxValue;
            List<Thing> list = pawn.Map.listerThings.ThingsOfDef(MTDefOf.MT_MissileWarehouse);
            for (int i = 0; i < list.Count; i++)
            {
                Building_MissileWarehouse wh = list[i] as Building_MissileWarehouse;
                if (wh == null || wh.Faction != pawn.Faction || wh.FindMissileFor(silo) == null) continue;
                if (wh.IsForbidden(pawn) || wh.IsBurning()) continue;
                if (!pawn.CanReserve(wh, 1, -1, null, false)) continue;
                if (!pawn.CanReach(wh, PathEndMode.InteractionCell, Danger.Deadly)) continue;
                float d = (wh.Position - pawn.Position).LengthHorizontalSquared;
                if (d < bestDist) { bestDist = d; best = wh; }
            }
            return best;
        }

        public override bool HasJobOnThing(Pawn pawn, Thing t, bool forced = false)
        {
            Building_MissileSilo silo = t as Building_MissileSilo;
            if (silo == null || silo.Loaded) return false;
            if (!forced && !silo.autoLoad) return false;
            if (t.Faction != pawn.Faction) return false;
            if (t.IsForbidden(pawn)) return false;
            if (!pawn.CanReserve(t, 1, -1, null, forced)) return false;
            if (t.IsBurning()) return false;
            return FindMissile(pawn, silo) != null || FindWarehouse(pawn, silo) != null;
        }

        public override Job JobOnThing(Pawn pawn, Thing t, bool forced = false)
        {
            Building_MissileSilo silo = t as Building_MissileSilo;
            if (silo == null) return null;
            Thing missile = FindMissile(pawn, silo);
            if (missile == null)
            {
                Building_MissileWarehouse wh = FindWarehouse(pawn, silo);
                if (wh == null) return null;
                return JobMaker.MakeJob(MTDefOf.MT_LoadSiloFromWarehouse, silo, wh);
            }
            Job job = JobMaker.MakeJob(MTDefOf.MT_LoadMissileSilo, silo, missile);
            job.count = 1;
            return job;
        }
    }
}
