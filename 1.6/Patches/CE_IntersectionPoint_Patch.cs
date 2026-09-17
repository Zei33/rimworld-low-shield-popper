using System;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace LowShieldPopper
{
    /// <summary>
    /// CE compatibility: clamp near-zero negative determinant in CE_Utility.IntersectionPoint to avoid log spam
    /// when projectiles intersect shields at boundary due to floating point error.
    /// Only applied if Combat Extended is loaded.
    /// </summary>
    [StaticConstructorOnStartup]
    public static class CE_IntersectionPoint_Patch
    {
        private const float DeterminantEpsilon = 1e-4f;

        static CE_IntersectionPoint_Patch()
        {
            try
            {
                Type ceUtil = AccessTools.TypeByName("CombatExtended.CE_Utility");
                if (ceUtil == null)
                {
                    return; // CE not loaded
                }

                MethodInfo target = AccessTools.Method(
                    ceUtil,
                    "IntersectionPoint",
                    new Type[]
                    {
                        typeof(Vector3), typeof(Vector3), typeof(Vector3), typeof(float),
                        typeof(Vector3[]).MakeByRefType(), typeof(bool), typeof(bool), typeof(Map)
                    });
                if (target == null)
                {
                    return;
                }

                var harmony = new Harmony("lowshieldpopper.ce.intersection.epsilonfix");
                var prefix = new HarmonyMethod(typeof(CE_IntersectionPoint_Patch), nameof(IntersectionPointPrefix));
                harmony.Patch(target, prefix: prefix);
            }
            catch
            {
            }
        }

        // Signature must match CE method signature to receive args.
        // Return true to run original. Return false to skip original (we set __result ourselves).
        public static bool IntersectionPointPrefix(
            Vector3 p1,
            Vector3 p2,
            Vector3 center,
            float radius,
            ref Vector3[] sect,
            bool catchOutbound,
            bool spherical,
            Map map,
            ref bool __result)
        {
            try
            {
                // Copy of CE logic with a small fix: clamp tiny negative determinants to zero
                sect = new Vector3[2];
                float radSq = radius * radius;

                Vector3 lp1 = p1 - center;
                Vector3 lp2 = p2 - center;
                if (!spherical)
                {
                    lp1.y = 0;
                    lp2.y = 0;
                }

                float lp1sq = lp1.sqrMagnitude;
                float lp2sq = lp2.sqrMagnitude;

                Vector3 displacement = (lp2 - lp1);
                float displacementSq = displacement.sqrMagnitude;

                if (lp1sq < radSq)
                {
                    if (!catchOutbound || lp2sq < radSq)
                    {
                        __result = false;
                        return false;
                    }
                }
                else
                {
                    if (lp2sq > radSq)
                    {
                        float length = Mathf.Sqrt(displacementSq);
                        if (length <= 1e-6f)
                        {
                            __result = false;
                            return false;
                        }
                        Vector3 direction = displacement / length;
                        float projectionDistance = -lp1.x * direction.x - lp1.y * direction.y - lp1.z * direction.z;
                        if (projectionDistance <= 0 || projectionDistance >= length)
                        {
                            __result = false;
                            return false;
                        }
                        Vector3 closestPoint = lp1 + (projectionDistance / length) * displacement;
                        if (closestPoint.sqrMagnitude > radSq)
                        {
                            __result = false;
                            return false;
                        }
                    }
                }

                float a = displacementSq;
                float b = 2 * (displacement.x * lp1.x + displacement.y * lp1.y + displacement.z * lp1.z);
                float c = lp1sq - radSq;

                float det = b * b - 4 * a * c;
                if (det < 0f && det > -DeterminantEpsilon)
                {
                    det = 0f; // epsilon clamp to avoid false negative underflow
                }
                if (det < 0f)
                {
                    __result = false;
                    return false;
                }

                float sqrtdet = Mathf.Sqrt(det);
                float mu1 = (-b + sqrtdet) / (2 * a);
                float mu2 = (-b - sqrtdet) / (2 * a);
                sect[0] = new Vector3(p1.x + mu1 * displacement.x, p1.y + mu1 * displacement.y, p1.z + mu1 * displacement.z);
                sect[1] = new Vector3(p1.x + mu2 * displacement.x, p1.y + mu2 * displacement.y, p1.z + mu2 * displacement.z);
                __result = true;
                return false; // handled
            }
            catch
            {
                // If anything goes wrong, fall back to original implementation
                return true;
            }
        }
    }
}


