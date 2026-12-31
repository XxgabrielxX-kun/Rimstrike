using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace MisseisTaticos
{
    public class JobDriver_StoreMissile : JobDriver
    {
        private const TargetIndex WhInd = TargetIndex.A;
        private const TargetIndex MissileInd = TargetIndex.B;

        private Building_MissileWarehouse Wh
        {
            get { return job.GetTarget(WhInd).Thing as Building_MissileWarehouse; }
        }

        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            return pawn.Reserve(job.GetTarget(WhInd), job, 1, -1, null, errorOnFailed)
                && pawn.Reserve(job.GetTarget(MissileInd), job, 1, 1, null, errorOnFailed);
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDespawnedNullOrForbidden(WhInd);
            this.FailOn(() => Wh == null || Wh.Full);

            yield return Toils_Goto.GotoThing(MissileInd, PathEndMode.ClosestTouch)
                .FailOnDespawnedNullOrForbidden(MissileInd);
            yield return Toils_Haul.StartCarryThing(MissileInd);
            yield return Toils_Goto.GotoThing(WhInd, PathEndMode.InteractionCell);
            yield return Toils_General.Wait(90).FailOnDespawnedNullOrForbidden(WhInd).WithProgressBarToilDelay(WhInd);

            Toil deposit = ToilMaker.MakeToil("StoreMissile");
            deposit.initAction = delegate
            {
                Thing carried = pawn.carryTracker.CarriedThing;
                Building_MissileWarehouse wh = Wh;
                if (carried == null || wh == null || !wh.AcceptsMissile(carried))
                {
                    EndJobWith(JobCondition.Incompletable);
                    return;
                }
                pawn.carryTracker.innerContainer.TryTransferToContainer(carried, wh.GetDirectlyHeldThings(), 1, true);
            };
            deposit.defaultCompleteMode = ToilCompleteMode.Instant;
            yield return deposit;
        }
    }
}
