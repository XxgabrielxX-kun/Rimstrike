using RimWorld;
using Verse;
using Verse.AI;

namespace MisseisTaticos
{
    /// <summary>Colonos levam mísseis soltos para o armazém.</summary>
    public class WorkGiver_StoreMissile : WorkGiver_Scanner
    {
        public override ThingRequest PotentialWorkThingRequest
        {
            get { return ThingRequest.ForDef(MTDefOf.MT_MissileWarehouse); }
        }

        public override PathEndMode PathEndMode
        {
            get { return PathEndMode.InteractionCell; }
        }

        public override bool ShouldSkip(Pawn pawn, bool forced = false)
        {
            return pawn.Map.listerThings.ThingsOfDef(MTDefOf.MT_MissileWarehouse).Count == 0;
        }

        private static Thing FindMissile(Pawn pawn, Building_MissileWarehouse wh)
        {
            return GenClosest.ClosestThingReachable(
                pawn.Position, pawn.Map,
                ThingRequest.ForGroup(ThingRequestGroup.HaulableEver),
                PathEndMode.ClosestTouch,
                TraverseParms.For(pawn, Danger.Deadly, TraverseMode.ByPawn, false),
                9999f,
                (Thing x) => wh.AcceptsMissile(x) && !x.IsForbidden(pawn) && pawn.CanReserve(x, 1, 1, null, false));
        }

        public override bool HasJobOnThing(Pawn pawn, Thing t, bool forced = false)
        {
            Building_MissileWarehouse wh = t as Building_MissileWarehouse;
            if (wh == null || wh.Full) return false;
            if (!forced && !wh.autoStore) return false;
            if (t.Faction != pawn.Faction || t.IsForbidden(pawn) || t.IsBurning()) return false;
            if (!pawn.CanReserve(t, 1, -1, null, forced)) return false;
            return FindMissile(pawn, wh) != null;
        }

        public override Job JobOnThing(Pawn pawn, Thing t, bool forced = false)
        {
            Building_MissileWarehouse wh = t as Building_MissileWarehouse;
            if (wh == null) return null;
            Thing missile = FindMissile(pawn, wh);
            if (missile == null) return null;
            Job job = JobMaker.MakeJob(MTDefOf.MT_StoreMissileWarehouse, wh, missile);
            job.count = 1;
            return job;
        }
    }
}
