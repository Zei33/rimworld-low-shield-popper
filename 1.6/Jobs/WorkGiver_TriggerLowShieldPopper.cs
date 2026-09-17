using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace LowShieldPopper
{
    public class WorkGiver_TriggerLowShieldPopper : WorkGiver_Scanner
    {
        public override PathEndMode PathEndMode => PathEndMode.Touch;

        public override IEnumerable<Thing> PotentialWorkThingsGlobal(Pawn pawn)
        {
            var map = pawn.Map;
            if (map == null)
            {
                yield break;
            }
            List<Thing> list = map.listerThings.ThingsMatching(ThingRequest.ForDef(DefDatabase<ThingDef>.GetNamedSilentFail("LSP_LowShieldPopper")));
            if (list == null)
            {
                yield break;
            }
            for (int i = 0; i < list.Count; i++)
            {
                yield return list[i];
            }
        }

        public override bool HasJobOnThing(Pawn pawn, Thing t, bool forced = false)
        {
            if (pawn.Downed || pawn.Dead)
            {
                return false;
            }
            if (t is not Building_LowShieldPopper popper || !popper.CanTrigger)
            {
                return false;
            }
            if (!pawn.CanReserveAndReach(popper, PathEndMode.Touch, Danger.Deadly))
            {
                return false;
            }
            return true;
        }

        public override Job JobOnThing(Pawn pawn, Thing t, bool forced = false)
        {
            return JobMaker.MakeJob(LSP_JobDefOf.LSP_TriggerLowShieldPopper, t);
        }
    }
}


