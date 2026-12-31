using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace MisseisTaticos
{
    /// <summary>Retira um míssil do armazém e leva até o silo.</summary>
    public class JobDriver_LoadSiloFromWarehouse : JobDriver
    {
        private const TargetIndex SiloInd = TargetIndex.A;
        private const TargetIndex WhInd = TargetIndex.B;

        private Building_MissileSilo Silo
        {
            get { return job.GetTarget(SiloInd).Thing as Building_MissileSilo; }
        }

        private Building_MissileWarehouse Wh
        {
            get { return job.GetTarget(WhInd).Thing as Building_MissileWarehouse; }
        }

        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            return pawn.Reserve(job.GetTarget(SiloInd), job, 1, -1, null, errorOnFailed)
                && pawn.Reserve(job.GetTarget(WhInd), job, 1, -1, null, errorOnFailed);
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDespawnedNullOrForbidden(SiloInd);
            this.FailOnDespawnedNullOrForbidden(WhInd);
            this.FailOn(() => Silo == null || Silo.Loaded || Wh == null);

            yield return Toils_Goto.GotoThing(WhInd, PathEndMode.InteractionCell);
            yield return Toils_General.Wait(60).FailOnDespawnedNullOrForbidden(WhInd).WithProgressBarToilDelay(WhInd);

            Toil take = ToilMaker.MakeToil("TakeFromWarehouse");
            take.initAction = delegate
            {
                Building_MissileWarehouse wh = Wh;
                Building_MissileSilo silo = Silo;
                Thing missile = (wh != null && silo != null) ? wh.FindMissileFor(silo) : null;
                if (missile == null)
                {
                    EndJobWith(JobCondition.Incompletable);
                    return;
                }
                wh.GetDirectlyHeldThings().TryTransferToContainer(missile, pawn.carryTracker.innerContainer, 1, true);
            };
            take.defaultCompleteMode = ToilCompleteMode.Instant;
            yield return take;

            yield return Toils_Goto.GotoThing(SiloInd, PathEndMode.Touch);
            yield return Toils_General.Wait(150).FailOnDespawnedNullOrForbidden(SiloInd).WithProgressBarToilDelay(SiloInd);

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
