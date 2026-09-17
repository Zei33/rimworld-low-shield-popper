using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace LowShieldPopper
{
    /// <summary>
    /// Single-use building that, when triggered, deploys a temporary ground-projectile shield
    /// (a projector with CompProjectileInterceptor configured for ground projectiles) at its
    /// position, then destroys itself.
    /// </summary>
    public class Building_LowShieldPopper : Building
    {
        private bool used;

        /// <summary>
        /// ThingDef of the shield projector to spawn when triggered.
        /// </summary>
        public ThingDef ProjectorDef => DefDatabase<ThingDef>.GetNamedSilentFail("BroadshieldProjector");

        /// <summary>
        /// Radius of the deployed shield, sourced from the projector's CompProjectileInterceptor.
        /// </summary>
        public float ShieldRadius
        {
            get
            {
                CompProperties_ProjectileInterceptor props = ProjectorDef?.GetCompProperties<CompProperties_ProjectileInterceptor>();
                return props != null ? props.radius : 0f;
            }
        }

        public bool CanTrigger => !used && Spawned;

        public override IEnumerable<Gizmo> GetGizmos()
        {
            foreach (var g in base.GetGizmos())
            {
                yield return g;
            }

            if (Faction == Faction.OfPlayer)
            {
                yield return new Command_Action
                {
                    defaultLabel = "LSP_Command_TriggerNow_Label".Translate(),
                    defaultDesc = "LSP_Command_TriggerNow_Desc".Translate(),
                    icon = ContentFinder<UnityEngine.Texture2D>.Get("UI/Commands/DesirePower", true),
                    action = () => TryTrigger(null)
                };
            }
        }

        public override IEnumerable<FloatMenuOption> GetFloatMenuOptions(Pawn selPawn)
        {
            foreach (var opt in base.GetFloatMenuOptions(selPawn))
            {
                yield return opt;
            }

            if (!CanTrigger || selPawn == null || selPawn.Downed || selPawn.Dead)
            {
                yield break;
            }

            if (selPawn.CanReach(this, PathEndMode.Touch, Danger.Deadly))
            {
                yield return new FloatMenuOption("LSP_Float_TriggerNow".Translate(), delegate
                {
                    Job job = JobMaker.MakeJob(DefDatabase<JobDef>.GetNamed("LSP_TriggerLowShieldPopper"), this);
                    selPawn.jobs.TryTakeOrderedJob(job);
                });
            }
            else
            {
                yield return new FloatMenuOption("CannotReach".Translate(), null);
            }
        }

        /// <summary>
        /// Attempts to trigger the popper. If successful, spawns the projector and consumes the popper.
        /// </summary>
        public bool TryTrigger(Pawn usedBy)
        {
            if (!CanTrigger)
            {
                return false;
            }

            if (!ModLister.CheckRoyalty("Projectile interceptors"))
            {
                Messages.Message("LSP_Message_RoyaltyRequired".Translate(), new TargetInfo(Position, Map), MessageTypeDefOf.RejectInput);
                return false;
            }

            // Mark as used immediately so concurrent checks won't attempt to trigger again this tick
            used = true;

            // Spawning the projector in the same cell can wipe this popper (via WipeMode.Vanish)
            // so we only call Destroy() afterwards if it hasn't already been destroyed by the spawn.
            ThingDef projectorDef = ProjectorDef;
            if (projectorDef == null)
            {
                // Royalty should provide BroadshieldProjector; if missing, abort safely.
                used = false;
                return false;
            }

            Thing projector = GenSpawn.Spawn(projectorDef, Position, Map, WipeMode.Vanish);
            CompProjectileInterceptor comp = projector.TryGetComp<CompProjectileInterceptor>();
            if (comp != null)
            {
                comp.Activate();
            }

            if (!Destroyed)
            {
                Destroy(DestroyMode.KillFinalize);
            }
            return true;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref used, "used", false);
        }
    }
}


