using System.Collections.Generic;
using GrannyRacer.Walker;
using UnityEngine;

namespace GrannyRacer.Racing
{
    /// <summary>Shares the existing v3 animation rig and sockets while changing character meshes.</summary>
    public sealed class GrannyAppearance : MonoBehaviour
    {
        private readonly Dictionary<string, Transform> bones = new Dictionary<string, Transform>();
        private readonly Dictionary<string, SkinnedMeshRenderer> renderers = new Dictionary<string, SkinnedMeshRenderer>();
        private Transform rig;
        private GrannyRacerProfile applied;

        private void Awake()
        {
            var all = GetComponentsInChildren<Transform>(true);
            for (var i = 0; i < all.Length; i++)
            {
                if (!bones.ContainsKey(all[i].name)) bones.Add(all[i].name, all[i]);
                if (all[i].name == "GrannyRig") rig = all[i];
            }
            var meshes = GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (var i = 0; i < meshes.Length; i++)
                if (IsRosterMesh(meshes[i].name)) renderers[meshes[i].name] = meshes[i];
        }

        public void Apply(GrannyRacerProfile profile)
        {
            if (profile == applied || profile == null || profile.Model == null || rig == null) return;
            var sources = profile.Model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            foreach (var pair in renderers) pair.Value.enabled = false;
            for (var i = 0; i < sources.Length; i++)
            {
                var source = sources[i];
                if (!IsRosterMesh(source.name)) continue;
                if (!renderers.TryGetValue(source.name, out var target))
                {
                    var obj = new GameObject(source.name); obj.transform.SetParent(rig, false);
                    target = obj.AddComponent<SkinnedMeshRenderer>(); renderers.Add(source.name, target);
                    obj.transform.SetLocalPositionAndRotation(source.transform.localPosition, source.transform.localRotation);
                    obj.transform.localScale = source.transform.localScale;
                }
                var sourceBones = source.bones;
                var mapped = new Transform[sourceBones.Length];
                for (var b = 0; b < mapped.Length; b++)
                {
                    if (sourceBones[b] == null || !bones.TryGetValue(sourceBones[b].name, out mapped[b]))
                        throw new System.InvalidOperationException("Roster model has an incompatible bone: " + source.name);
                }
                target.sharedMesh = source.sharedMesh;
                target.sharedMaterials = source.sharedMaterials;
                target.bones = mapped;
                if (source.rootBone != null && bones.TryGetValue(source.rootBone.name, out var rootBone)) target.rootBone = rootBone;
                target.localBounds = source.localBounds; target.enabled = true;
                target.updateWhenOffscreen = false;
            }
            applied = profile;
        }
        private static bool IsRosterMesh(string meshName) => meshName == "VEH_Walker"
            || meshName.StartsWith("CHR_", System.StringComparison.Ordinal);
    }
}
