using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Joak.World
{
    /// <summary>Harita kodla üretildiği için gezinme ağı da çalışma anında pişirilir.</summary>
    public sealed class RuntimeNavMesh : MonoBehaviour
    {
        private readonly List<NavMeshDataInstance> instances = new List<NavMeshDataInstance>();

        public void Build(Bounds bounds)
        {
            int mask = Physics.DefaultRaycastLayers & ~LayerMask.GetMask("Player", "Squad", "Enemy", "Ragdoll");
            var sources = new List<NavMeshBuildSource>();
            NavMeshBuilder.CollectSources(bounds, mask, NavMeshCollectGeometry.PhysicsColliders, 0,
                new List<NavMeshBuildMarkup>(), sources);

            NavMeshBuildSettings settings = NavMesh.GetSettingsByID(0);
            settings.agentRadius = 0.32f;
            settings.agentHeight = 1.8f;
            settings.agentSlope = 45f;
            settings.agentClimb = 0.35f;

            NavMeshData data = NavMeshBuilder.BuildNavMeshData(settings, sources, bounds, Vector3.zero,
                Quaternion.identity);
            if (data != null) instances.Add(NavMesh.AddNavMeshData(data));
            else Debug.LogError("[JOAK] NavMesh üretilemedi.");
        }

        private void OnDestroy()
        {
            foreach (NavMeshDataInstance instance in instances)
                if (instance.valid) instance.Remove();
        }
    }
}
