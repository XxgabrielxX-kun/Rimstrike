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

        public override bool HasJobOnThing(Pawn pawn, Thing t, bool forced = false)
        {
            Building_MissileSilo silo = t as Building_MissileSilo;
            if (silo == null || silo.Loaded) return false;
            if (!forced && !silo.autoLoad) return false;
            if (t.Faction != pawn.Faction) return false;
            if (t.IsForbidden(pawn)) return false;
            if (!pawn.CanReserve(t, 1, -1, null, forced)) return false;
            if (t.IsBurning()) return false;
            return FindMissile(pawn, silo) != null;
        }

        public override Job JobOnThing(Pawn pawn, Thing t, bool forced = false)
        {
            Building_MissileSilo silo = t as Building_MissileSilo;
            if (silo == null) return null;
            Thing missile = FindMissile(pawn, silo);
            if (missile == null) return null;
            Job job = JobMaker.MakeJob(MTDefOf.MT_LoadMissileSilo, silo, missile);
            job.count = 1;
            return job;
        }
    }
}
