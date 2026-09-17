using RimWorld;
using UnityEngine;
using Verse;

namespace LowShieldPopper
{
    /// <summary>
    /// Draws the deployed shield radius during placement so players can judge coverage.
    /// </summary>
    public class PlaceWorker_ShowShieldRadius : PlaceWorker
    {
        public override void DrawGhost(ThingDef def, IntVec3 center, Rot4 rot, Color ghostCol, Thing thing = null)
        {
            ThingDef projectorDef = DefDatabase<ThingDef>.GetNamedSilentFail("BroadshieldProjector");
            float radius = 0f;
            if (projectorDef != null)
            {
                var props = projectorDef.GetCompProperties<CompProperties_ProjectileInterceptor>();
                if (props != null)
                {
                    radius = props.radius;
                }
            }

            if (radius > 0f)
            {
                GenDraw.DrawRadiusRing(center, radius);
            }
        }
    }
}


