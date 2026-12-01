
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
    public sealed partial class HaystackDirector
    {
        private GameObject returnArrow;
        private bool guidePlayerHome;

        // Calibrated from the reference gameplay view at the default camera FOV.
        private const float ReturnGuideRadiusMultiplier = 3f;

        internal float DistanceBeyondReturnGuide(Vector3 position)
        {
            Vector3 delta = position - DomeCenterWorld;
            delta.y = 0f;
            return delta.magnitude - DomeRadius * ReturnGuideRadiusMultiplier;
        }
        private void TickReturnToHayArrow()
        {
            var player = IsSpawned && IsClient && ActiveLocalDirector == this ? NetworkManager.LocalClient?.PlayerObject : null;
            if (!player || IsFarmOpeningPlaying)
            {
                guidePlayerHome = false;
                if (returnArrow) returnArrow.SetActive(false);
                return;
            }
            Vector3 origin = player.transform.position;
            Vector3 direction = DomeCenterWorld - origin;
            direction.y = 0f;
            float distance = DistanceBeyondReturnGuide(origin);
            guidePlayerHome = distance > 0f;
            if (!guidePlayerHome)
            {
                if (returnArrow) returnArrow.SetActive(false);
                return;
            }

            var camera = Camera.main;
            Vector3 forward = camera ? Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized : direction.normalized;
            Vector3 anchor = origin + forward * 4f + Vector3.Cross(Vector3.up, forward) * 1.55f;
            float ground = PhysicsHay != null ? PhysicsHay.GroundHeight(anchor) : origin.y;
            if (Physics.Raycast(new Vector3(anchor.x, Mathf.Max(origin.y, ground) + 1f, anchor.z), Vector3.down,
                out var hit, Mathf.Infinity, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                ground = hit.point.y;
            if (!returnArrow)
            {
                returnArrow = new GameObject("Return to hay ground arrow");
                returnArrow.transform.SetParent(transform, true);
                var stroke = returnArrow.AddComponent<LineRenderer>();
                stroke.useWorldSpace = false;
                stroke.alignment = LineAlignment.TransformZ;
                stroke.sharedMaterial = new Material(Shader.Find("Sprites/Default"));
                stroke.startColor = stroke.endColor = new Color(1f, .64f, .04f);
                stroke.startWidth = stroke.endWidth = .22f;
                stroke.numCornerVertices = 4;
                stroke.numCapVertices = 4;
                Vector3[] points = { new(0,-1.1f,0), new(0,.95f,0), new(-.68f,.18f,0), new(0,.95f,0), new(.68f,.18f,0) };
                stroke.positionCount = points.Length;
                stroke.SetPositions(points);
            }
            returnArrow.SetActive(true);
            returnArrow.transform.SetPositionAndRotation(new Vector3(anchor.x,ground+.16f,anchor.z),
                Quaternion.LookRotation(Vector3.up, direction.normalized));
        }
    }
}
