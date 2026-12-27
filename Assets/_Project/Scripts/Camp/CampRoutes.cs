using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Chameleon.Camp
{
    // One asynchronous bake on the host per session. Local steering remains usable while it runs.
    internal sealed class CampRoutes
    {
        private NavMeshData _data;
        private AsyncOperation _building;
        private NavMeshDataInstance _instance;
        private readonly List<NavMeshBuildSource> _sources = new List<NavMeshBuildSource>();

        internal void Build()
        {
            if (_data || NavMesh.GetSettingsCount() == 0) return;
            var settings = NavMesh.GetSettingsByIndex(0);
            settings.agentHeight = .76f;
            settings.agentRadius = .24f;
            settings.agentClimb = .17f;
            settings.agentSlope = 45;
            settings.overrideVoxelSize = true;
            settings.voxelSize = .09f;
            var bounds = new Bounds(Vector3.zero, new Vector3(102, 38, 102));
            NavMeshBuilder.CollectSources(bounds, ~0, NavMeshCollectGeometry.PhysicsColliders, 0,
                new List<NavMeshBuildMarkup>(), _sources);
            _sources.RemoveAll(s => s.component is CharacterController || (s.component is Collider c && c.isTrigger));
            _data = new NavMeshData(settings.agentTypeID);
            _building = NavMeshBuilder.UpdateNavMeshDataAsync(_data, settings, _sources, bounds);
        }

        internal bool Path(Vector3 from, Vector3 to, NavMeshPath path)
        {
            if (_building != null && _building.isDone)
            {
                _instance = NavMesh.AddNavMeshData(_data);
                _building = null;
                _sources.Clear();
            }
            return _instance.valid && NavMesh.SamplePosition(from, out var a, .72f, NavMesh.AllAreas) &&
                NavMesh.SamplePosition(to, out var b, 2, NavMesh.AllAreas) &&
                NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path) &&
                path.status == NavMeshPathStatus.PathComplete;
        }

        internal void Clear()
        {
            if (_building != null) NavMeshBuilder.Cancel(_data);
            _building = null;
            _sources.Clear();
            if (_instance.valid) _instance.Remove();
            if (_data) Object.Destroy(_data);
            _data = null;
        }
    }
}
