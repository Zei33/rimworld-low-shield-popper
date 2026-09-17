using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace LowShieldPopper
{
    /// <summary>
    /// Map component that watches active projectiles and triggers nearby low-shield poppers if a threat
    /// is projected to land within the shield radius or its explosion would encompass the popper.
    /// Performance considerations:
    /// - Caches which projectile defs qualify as threats (explosive, ground-interceptable)
    /// - Checks only when such projectiles are present on the map, using ThingRequestGroup.Projectile
    /// - Uses simple destination estimation for vanilla (Projectile.DestinationCell) and CE (ProjectileCE.Destination)
    /// </summary>
    public class LowShieldPopperTracker : MapComponent
    {
        private static HashSet<ThingDef> threatProjectileDefsCache;
        private static int lastThreatCacheBuildTick;

        private readonly List<Building_LowShieldPopper> activePoppers = new List<Building_LowShieldPopper>();

        private const int CacheRebuildIntervalTicks = 6000; // 1 in-game minute
        private const int ScanIntervalTicks = 10;            // check every 10 ticks for cheap cadence

        public LowShieldPopperTracker(Map map) : base(map)
        {
        }

        public override void MapComponentTick()
        {
            base.MapComponentTick();

            if (map == null || map.IsPlayerHome == false)
            {
                return;
            }

            if (Find.TickManager.TicksGame % ScanIntervalTicks != 0)
            {
                return;
            }

            if (threatProjectileDefsCache == null || Find.TickManager.TicksGame - lastThreatCacheBuildTick > CacheRebuildIntervalTicks)
            {
                RebuildThreatCache();
            }

            // Quick exit if no active poppers
            RefreshActivePoppers();
            if (activePoppers.Count == 0)
            {
                return;
            }

            // Scan projectiles only if we have poppers
            var projectiles = map.listerThings.ThingsInGroup(ThingRequestGroup.Projectile);
            if (projectiles == null || projectiles.Count == 0)
            {
                return;
            }

            for (int i = 0; i < projectiles.Count; i++)
            {
                Thing t = projectiles[i];
                if (t?.def?.projectile == null)
                {
                    continue;
                }

                if (!threatProjectileDefsCache.Contains(t.def))
                {
                    continue;
                }

                // Hostility filter: only react to hostile projectiles
                if (!IsHostileToPlayer(t))
                {
                    continue;
                }

                // Compute projected impact cell and explosion radius
                IntVec3? impactCell = TryGetProjectedImpactCell(t);
                if (impactCell == null)
                {
                    continue;
                }

                float explosionRadius = t.def.projectile.explosionRadius;
                // Prefer CE explosive comp radius if present
                TryGetCEExplosiveStats(t.def, out float ceRadius, out _);
                if (ceRadius > 0f)
                {
                    explosionRadius = Mathf.Max(explosionRadius, ceRadius);
                }
                for (int p = 0; p < activePoppers.Count; p++)
                {
                    Building_LowShieldPopper popper = activePoppers[p];
                    if (popper == null || !popper.Spawned || !popper.CanTrigger)
                    {
                        continue;
                    }

                    float shieldRadius = popper.ShieldRadius;
                    IntVec3 popperCell = popper.Position;

                    // Trigger if impact is within shield radius
                    if (impactCell.Value.InHorDistOf(popperCell, shieldRadius))
                    {
                        popper.TryTrigger(null);
                        continue;
                    }

                    // Or trigger if explosion radius around impact would reach the popper center
                    if (explosionRadius > 0f && popperCell.InHorDistOf(impactCell.Value, explosionRadius))
                    {
                        popper.TryTrigger(null);
                        continue;
                    }

                    // New condition: trigger if the projectile's trajectory between its current position
                    // and the projected impact point will pass through the shield radius.
                    if (WillTrajectoryCrossShield(t, impactCell.Value, popperCell, shieldRadius))
                    {
                        popper.TryTrigger(null);
                        continue;
                    }
                }
            }
        }

        private void RefreshActivePoppers()
        {
            activePoppers.Clear();
            var things = map.listerThings.ThingsMatching(ThingRequest.ForDef(DefDatabase<ThingDef>.GetNamedSilentFail("LSP_LowShieldPopper")));
            if (things == null)
            {
                return;
            }
            for (int i = 0; i < things.Count; i++)
            {
                if (things[i] is Building_LowShieldPopper p && p.CanTrigger)
                {
                    activePoppers.Add(p);
                }
            }
        }

		private static void RebuildThreatCache()
        {
            lastThreatCacheBuildTick = Find.TickManager.TicksGame;
            if (threatProjectileDefsCache == null)
            {
                threatProjectileDefsCache = new HashSet<ThingDef>();
            }
            else
            {
                threatProjectileDefsCache.Clear();
            }

			// Collect all projectile defs that are: interceptable by ground shield, and explosive/dangerous
            List<ThingDef> all = DefDatabase<ThingDef>.AllDefsListForReading;
            for (int i = 0; i < all.Count; i++)
            {
                ThingDef td = all[i];
                if (td?.projectile == null)
                {
                    continue;
                }

                // Only consider ground projectiles (not flyOverhead)
                if (td.projectile.flyOverhead)
                {
                    continue;
                }

                // Heuristic threat score factoring in damage and explosion radius.
				// Benchmarks (vanilla):
				// - Triple rocket: radius 3.9, Bomb damage 50
				// - Doomsday rocket: radius 7.8, Bomb damage 50 (+ extra fire blasts)
                bool isExplosive = td.projectile.damageDef != null && td.projectile.damageDef.isExplosive;
                float radius = td.projectile.explosionRadius;
                int damageAmount = 0;
				try
				{
					// Use projectile's configured damage amount (falls back to damageDef.defaultDamage)
					damageAmount = td.projectile.GetDamageAmount(null);
				}
				catch
				{
					// Safeguard: if a modded projectile lacks sane damage data, treat as 0
					damageAmount = 0;
				}

                // CE compatibility: prefer CE explosive comp stats when present
                if (TryGetCEExplosiveStats(td, out float ceRadius, out int ceDamage))
                {
                    if (ceRadius > 0f)
                    {
                        radius = Mathf.Max(radius, ceRadius);
                    }
                    if (ceDamage > 0)
                    {
                        // Prefer the explosion payload over kinetic/bullet damage for threat evaluation
                        damageAmount = Math.Max(damageAmount, ceDamage);
                    }
                    isExplosive = true;
                }

				const float TripleRadius = 3.9f;
				const float TripleDamage = 50f;
				const float DoomsdayRadius = 7.8f;

				float normalizedRadius = radius > 0f ? radius / TripleRadius : 0f;
				float normalizedDamage = damageAmount > 0 ? damageAmount / TripleDamage : 0f;

				// Small boost if this is a doomsday-like projectile class
				float doomsdayBoost = 0f;
				if (td.thingClass != null && typeof(RimWorld.Projectile_DoomsdayRocket).IsAssignableFrom(td.thingClass))
				{
					doomsdayBoost = 0.5f;
				}

				// Weighted score: tuned so Triple ≈ 1.0, Doomsday > 1.0, grenades < 1.0
                float threatScore = 0.5f * normalizedRadius + 0.5f * normalizedDamage + doomsdayBoost;

                // CE fragments modestly increase lethality; add a small boost if present
                if (HasCEFragments(td))
                {
                    threatScore += 0.02f;
                }

				// Consider a projectile a threat if:
				// - It is explosive AND meets or exceeds Triple's combined profile, or
				// - Its radius alone is close to Doomsday scale (covers very large blasts)
				if (isExplosive && (threatScore >= 1.0f || radius >= DoomsdayRadius * 0.8f))
				{
					threatProjectileDefsCache.Add(td);
				}
            }
        }

        private static bool IsHostileToPlayer(Thing projectileThing)
        {
            try
            {
                if (projectileThing is Projectile vanilla)
                {
                    Thing l = vanilla.Launcher;
                    if (l == null)
                    {
                        return false;
                    }
                    if (l.Faction == null)
                    {
                        return true; // animals, mech clusters, etc.
                    }
                    return l.Faction.HostileTo(Faction.OfPlayer);
                }

                // CE projectile: read launcher field
                var field = projectileThing.GetType().GetField("launcher");
                if (field != null)
                {
                    var launcherObj = field.GetValue(projectileThing) as Thing;
                    if (launcherObj == null)
                    {
                        return false;
                    }
                    if (launcherObj.Faction == null)
                    {
                        return true;
                    }
                    return launcherObj.Faction.HostileTo(Faction.OfPlayer);
                }
            }
            catch
            {
            }
            return false;
        }

        private static IntVec3? TryGetProjectedImpactCell(Thing projectileThing)
        {
                if (projectileThing is Projectile vanilla)
                {
                    // Vanilla: estimate by intended target first, else current destination by reading internal field
                    if (vanilla.intendedTarget.IsValid)
                    {
                        return vanilla.intendedTarget.Cell;
                    }
                    // Fallback to private field via reflection: 'destination' Vector3
                    var destFieldVanilla = typeof(Projectile).GetField("destination", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                    if (destFieldVanilla != null)
                    {
                        Vector3 v = (Vector3)destFieldVanilla.GetValue(vanilla);
                        return new IntVec3(v);
                    }
                    return null;
                }

            // Combat Extended projectiles are not Verse.Projectile; read their Destination via reflection
            Type ceType = projectileThing.GetType();
            // Expect a public Vector2 Destination; convert to IntVec3 on map plane
            var destField = ceType.GetField("Destination");
            if (destField != null)
            {
                try
                {
                    Vector2 v2 = (Vector2)destField.GetValue(projectileThing);
                    return new IntVec3(v2);
                }
                catch
                {
                }
            }

            // Fallback: intended target if present
            var intendedTargetField = ceType.GetField("intendedTarget");
            if (intendedTargetField != null)
            {
                try
                {
                    LocalTargetInfo lti = (LocalTargetInfo)intendedTargetField.GetValue(projectileThing);
                    if (lti.IsValid)
                    {
                        return lti.Cell;
                    }
                }
                catch
                {
                }
            }

            return null;
        }

        private static bool WillTrajectoryCrossShield(Thing projectileThing, IntVec3 impactCell, IntVec3 popperCell, float shieldRadius)
        {
            try
            {
                // Use exact draw positions for continuous 2D geometry on the map plane (x,z)
                Vector3 projPos = projectileThing.DrawPos;
                Vector3 impactCenter = new Vector3(impactCell.x + 0.5f, 0f, impactCell.z + 0.5f);
                Vector3 popperCenter = new Vector3(popperCell.x + 0.5f, 0f, popperCell.z + 0.5f);

                Vector2 a = new Vector2(projPos.x, projPos.z);
                Vector2 b = new Vector2(impactCenter.x, impactCenter.z);
                Vector2 c = new Vector2(popperCenter.x, popperCenter.z);

                return SegmentIntersectsCircle(a, b, c, shieldRadius);
            }
            catch
            {
                return false;
            }
        }

        private static bool SegmentIntersectsCircle(Vector2 a, Vector2 b, Vector2 center, float radius)
        {
            Vector2 ab = b - a;
            float abLenSq = ab.sqrMagnitude;
            if (abLenSq <= 1e-6f)
            {
                // Degenerate segment; just test distance from point to center
                float distSq0 = (a - center).sqrMagnitude;
                return distSq0 <= radius * radius;
            }

            Vector2 ac = center - a;
            float t = Mathf.Clamp01(Vector2.Dot(ac, ab) / abLenSq);
            Vector2 closest = a + t * ab;
            float distSq = (closest - center).sqrMagnitude;
            return distSq <= radius * radius;
        }

        // --- CE helpers (no hard dependency on CE types) ---
        private static bool TryGetCEExplosiveStats(ThingDef thingDef, out float explosiveRadius, out int explosiveDamage)
        {
            explosiveRadius = 0f;
            explosiveDamage = 0;
            try
            {
                var comps = thingDef.comps;
                if (comps == null || comps.Count == 0)
                {
                    return false;
                }
                for (int i = 0; i < comps.Count; i++)
                {
                    CompProperties cp = comps[i];
                    if (cp == null)
                    {
                        continue;
                    }
                    Type t = cp.GetType();
                    // Match by full name to avoid compile-time dependency
                    if (string.Equals(t.FullName, "CombatExtended.CompProperties_ExplosiveCE", StringComparison.Ordinal))
                    {
                        var radiusField = t.GetField("explosiveRadius");
                        var damageField = t.GetField("damageAmountBase");
                        if (radiusField != null)
                        {
                            object rv = radiusField.GetValue(cp);
                            if (rv is float rf && rf > 0f)
                            {
                                explosiveRadius = rf;
                            }
                        }
                        if (damageField != null)
                        {
                            object dv = damageField.GetValue(cp);
                            if (dv is float df)
                            {
                                explosiveDamage = Mathf.RoundToInt(df);
                            }
                            else if (dv is int di)
                            {
                                explosiveDamage = di;
                            }
                        }
                        return explosiveRadius > 0f || explosiveDamage > 0;
                    }
                }
            }
            catch
            {
            }
            return false;
        }

        private static bool HasCEFragments(ThingDef thingDef)
        {
            try
            {
                var comps = thingDef.comps;
                if (comps == null || comps.Count == 0)
                {
                    return false;
                }
                for (int i = 0; i < comps.Count; i++)
                {
                    CompProperties cp = comps[i];
                    if (cp == null)
                    {
                        continue;
                    }
                    Type t = cp.GetType();
                    if (string.Equals(t.FullName, "CombatExtended.CompProperties_Fragments", StringComparison.Ordinal))
                    {
                        return true;
                    }
                }
            }
            catch
            {
            }
            return false;
        }
    }
}


