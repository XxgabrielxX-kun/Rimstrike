using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace MisseisTaticos
{
    public class JobDriver_LoadMissileSilo : JobDriver
    {
        private const TargetIndex SiloInd = TargetIndex.A;
        private const TargetIndex MissileInd = TargetIndex.B;

        private Building_MissileSilo Silo
        {
            get { return job.GetTarget(SiloInd).Thing as Building_MissileSilo; }
        }

        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            return pawn.Reserve(job.GetTarget(SiloInd), job, 1, -1, null, errorOnFailed)
                && pawn.Reserve(job.GetTarget(MissileInd), job, 1, 1, null, errorOnFailed);
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDespawnedNullOrForbidden(SiloInd);
            this.FailOn(() => Silo == null || Silo.Loaded);

            yield return Toils_Goto.GotoThing(MissileInd, PathEndMode.ClosestTouch)
                .FailOnDespawnedNullOrForbidden(MissileInd);
            yield return Toils_Haul.StartCarryThing(MissileInd);
            yield return Toils_Goto.GotoThing(SiloInd, PathEndMode.Touch);

            Toil load = Toils_General.Wait(150).FailOnDespawnedNullOrForbidden(SiloInd).WithProgressBarToilDelay(SiloInd);
            yield return load;

            Toil deposit = ToilMaker.MakeToil("DepositMissile");
            deposit.initAction = delegate
            {
                Thing carried = pawn.carryTracker.CarriedThing;
                Building_MissileSilo silo = Silo;
                if (carried == null || silo == null || !silo.AcceptsMissile(carried))
                {
                    EndJobWith(JobCondition.Incompletable);
                    return;
                }
                pawn.carryTracker.innerContainer.TryTransferToContainer(carried, silo.GetDirectlyHeldThings(), 1, true);
                silo.NotifyLoaded();
            };
            deposit.defaultCompleteMode = ToilCompleteMode.Instant;
            yield return deposit;
        }
    }
}
