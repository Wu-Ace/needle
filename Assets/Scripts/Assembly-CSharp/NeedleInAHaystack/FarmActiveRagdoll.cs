using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack
{
    // A secondary physics skeleton drives the visible pose during broadcast rendering.
    internal sealed class FarmActiveRagdoll
    {
        private sealed class Bone
        {
            internal Rigidbody Body;
            internal Transform Visual;
            internal Quaternion TargetRotation;
            internal Quaternion SavedRotation;
        }

        private readonly List<Bone> bones = new List<Bone>();
        private readonly GameObject rig;
        private readonly Bone hips;
        private readonly ProceduralCrewLocomotion locomotion;
        private Vector3 targetPosition, targetVelocity, movementVelocity, lastVelocity, supportShift;
        private Vector3 savedPosition;
        private bool running, poseApplied;

        internal FarmActiveRagdoll(CrewRagdoll source)
        {
            if (!source || !source.HipsBody) return;
            locomotion = source.GetComponentInChildren<ProceduralCrewLocomotion>(true);
            if (locomotion) locomotion.FootPlanted += OnFootPlanted;
            rig = new GameObject("Farm active ragdoll");
            // The network player can outlive the farm scene. Its view disposes this rig on disable.
            Object.DontDestroyOnLoad(rig);
            var lookup = new Dictionary<Rigidbody, Bone>();
            AddBone(source.HipsBody, lookup);
            hips = lookup[source.HipsBody];
            foreach (var body in source.GetComponentsInChildren<Rigidbody>(true))
            {
                var link = body.GetComponent<CharacterJoint>();
                if (link && link.connectedBody) AddBone(body, lookup);
            }
            foreach (var pair in lookup)
            {
                var original = pair.Key.GetComponent<CharacterJoint>();
                if (!original || !original.connectedBody || !lookup.TryGetValue(original.connectedBody, out var parent))
                    continue;
                var joint = pair.Value.Body.gameObject.AddComponent<CharacterJoint>();
                joint.connectedBody = parent.Body;
                joint.autoConfigureConnectedAnchor = false;
                joint.anchor = original.anchor;
                joint.connectedAnchor = original.connectedAnchor;
                joint.axis = original.axis;
                joint.swingAxis = original.swingAxis;
                joint.lowTwistLimit = original.lowTwistLimit;
                joint.highTwistLimit = original.highTwistLimit;
                joint.swing1Limit = original.swing1Limit;
                joint.swing2Limit = original.swing2Limit;
                joint.enableProjection = true;
            }
            bones.Sort((left, right) => Depth(left.Visual).CompareTo(Depth(right.Visual)));
        }

        private void AddBone(Rigidbody source, Dictionary<Rigidbody, Bone> lookup)
        {
            var node = new GameObject(source.name);
            node.transform.SetParent(rig.transform, false);
            node.transform.SetPositionAndRotation(source.position, source.rotation);
            node.transform.localScale = source.transform.lossyScale;
            var body = node.AddComponent<Rigidbody>();
            body.mass = source.mass;
            body.isKinematic = true;
            body.useGravity = true;
            body.inertiaTensor = source.inertiaTensor;
            body.inertiaTensorRotation = source.inertiaTensorRotation;
            body.maxAngularVelocity = 18f;
            var bone = new Bone { Body = body, Visual = source.transform };
            lookup.Add(source, bone);
            bones.Add(bone);
        }

        private static int Depth(Transform bone)
        {
            int depth = 0;
            for (Transform parent = bone.parent; parent; parent = parent.parent) depth++;
            return depth;
        }

        internal void Sample(bool enabled)
        {
            if (hips == null) return;
            if (!enabled)
            {
                if (running)
                    foreach (var bone in bones) bone.Body.isKinematic = true;
                running = false;
                return;
            }
            Vector3 position = hips.Visual.position;
            bool reset = !running || (position - hips.Body.position).sqrMagnitude > 1.8f;
            targetVelocity = reset ? Vector3.zero :
                Vector3.ClampMagnitude((position - targetPosition) / Mathf.Max(Time.deltaTime, .001f), 12f);
            targetPosition = position;
            if (reset) { supportShift = Vector3.zero; lastVelocity = Vector3.zero; }
            movementVelocity = reset ? Vector3.zero : Vector3.Lerp(movementVelocity,
                Vector3.ProjectOnPlane(targetVelocity, Vector3.up), 1f - Mathf.Exp(-10f * Time.deltaTime));
            foreach (var bone in bones)
            {
                bone.TargetRotation = bone.Visual.rotation;
                if (!reset) continue;
                bone.Body.position = bone.Visual.position;
                bone.Body.rotation = bone.Visual.rotation;
                bone.Body.isKinematic = false;
                bone.Body.linearVelocity = Vector3.zero;
                bone.Body.angularVelocity = Vector3.zero;
            }
            running = true;
        }

        private void OnFootPlanted(HandSide side, Vector3 foot)
        {
            if (!running) return;
            Vector3 lever = Vector3.ProjectOnPlane(foot - targetPosition, Vector3.up);
            supportShift = Vector3.ClampMagnitude(lever, .26f);
            float push = Mathf.Clamp(movementVelocity.magnitude * .25f, .3f, 1.25f);
            hips.Body.AddForce(Vector3.up * push, ForceMode.VelocityChange);
            hips.Body.AddTorque(Vector3.Cross(supportShift, Vector3.up) * (push * 10f), ForceMode.VelocityChange);
        }

        internal void Simulate()
        {
            if (!running) return;
            float movement = Mathf.InverseLerp(.18f, 2.8f, movementVelocity.magnitude);
            Vector3 acceleration = Vector3.ClampMagnitude((movementVelocity - lastVelocity) / Time.fixedDeltaTime, 22f);
            lastVelocity = movementVelocity;
            supportShift *= Mathf.Exp(-3.8f * Time.fixedDeltaTime);
            Vector3 support = (targetPosition + supportShift - hips.Body.position) * 110f +
                (targetVelocity - hips.Body.linearVelocity) * 17f - Physics.gravity * 3f;
            hips.Body.AddForce(Vector3.ClampMagnitude(support, 75f), ForceMode.Acceleration);
            hips.Body.AddTorque(Vector3.Cross(Vector3.down, acceleration) * 2.4f, ForceMode.Acceleration);
            float stiffness = Mathf.Lerp(86f, 51f, movement);
            float damping = Mathf.Lerp(10f, 6f, movement);
            foreach (var bone in bones)
            {
                Quaternion difference = bone.TargetRotation * Quaternion.Inverse(bone.Body.rotation);
                difference.ToAngleAxis(out float angle, out Vector3 axis);
                if (angle > 180f) angle -= 360f;
                Vector3 correction = axis * (angle * Mathf.Deg2Rad * stiffness) - bone.Body.angularVelocity * damping;
                bone.Body.AddTorque(Vector3.ClampMagnitude(correction, 78f), ForceMode.Acceleration);
            }
        }

        internal void Impulse(Vector3 velocity, Vector3 point)
        {
            if (running) hips.Body.AddForceAtPosition(velocity, point, ForceMode.VelocityChange);
        }

        internal void ApplyVisual()
        {
            if (!running || poseApplied) return;
            savedPosition = hips.Visual.position;
            foreach (var bone in bones) bone.SavedRotation = bone.Visual.localRotation;
            hips.Visual.position = savedPosition + Vector3.ClampMagnitude(hips.Body.position - targetPosition, .32f);
            foreach (var bone in bones) bone.Visual.rotation = bone.Body.rotation;
            poseApplied = true;
        }

        internal void RestoreVisual()
        {
            if (!poseApplied) return;
            hips.Visual.position = savedPosition;
            foreach (var bone in bones) bone.Visual.localRotation = bone.SavedRotation;
            poseApplied = false;
        }

        internal void Dispose()
        {
            RestoreVisual();
            if (locomotion) locomotion.FootPlanted -= OnFootPlanted;
            if (rig) Object.Destroy(rig);
        }
    }
}
