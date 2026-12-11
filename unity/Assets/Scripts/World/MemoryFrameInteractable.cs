using UnityEngine;

namespace NoteBuddy.UnityGame
{
    // The original drawing can be letterboxed inside its fixed wooden frame.
    // Keep the hit area in the scenery's baked mesh coordinates, even for thin drawings.
    [RequireComponent(typeof(MeshFilter))]
    public sealed class MemoryFrameInteractable : MonoBehaviour
    {
        private Bounds frame;
        public Vector3 WorldCenter => transform.parent.TransformPoint(frame.center);

        private void Awake()
        {
            frame = GetComponent<MeshFilter>().sharedMesh.bounds;
            frame.Expand(.14f);
        }

        public bool Contains(Ray worldRay)
        {
            if (!isActiveAndEnabled) return false;
            var space = transform.parent;
            var ray = new Ray(space.InverseTransformPoint(worldRay.origin), space.InverseTransformVector(worldRay.direction));
            return frame.IntersectRay(ray);
        }
    }
}
