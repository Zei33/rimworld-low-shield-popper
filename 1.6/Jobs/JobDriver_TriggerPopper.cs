using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace LowShieldPopper
{
    public class JobDriver_TriggerPopper : JobDriver
    {
        private Building_LowShieldPopper Popper => job.targetA.Thing as Building_LowShieldPopper;

        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            return pawn.Reserve(job.targetA, job, 1, -1, null, errorOnFailed);
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDespawnedNullOrForbidden(TargetIndex.A);
            this.FailOn(() => Popper == null || !Popper.CanTrigger);

            yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.Touch);

            Toil trigger = new Toil();
            trigger.initAction = delegate
            {
                Popper?.TryTrigger(pawn);
            };
            trigger.defaultCompleteMode = ToilCompleteMode.Instant;

            yield return trigger;
        }
    }
}


