using System;
using UnityEngine;

namespace TowerSystem
{
    internal static class TowerOverlap
    {
        // A full non-alloc buffer may contain only a subset of the wave.
        internal static int Query(Vector3 center, float radius, LayerMask layers, ref Collider[] results)
        {
            results ??= new Collider[32];
            int count;
            while((count = Physics.OverlapSphereNonAlloc(center, radius, results, layers)) == results.Length)
                Array.Resize(ref results, results.Length * 2);
            return count;
        }
    }
}
