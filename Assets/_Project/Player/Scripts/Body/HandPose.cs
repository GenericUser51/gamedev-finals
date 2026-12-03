using System.Collections.Generic;
using UnityEngine;

namespace Showrunner.Player
{
    sealed class HandPose
    {
        static readonly HumanBodyBones[][] LeftFingers =
        {
            new[] { HumanBodyBones.LeftThumbProximal, HumanBodyBones.LeftThumbIntermediate, HumanBodyBones.LeftThumbDistal },
            new[] { HumanBodyBones.LeftIndexProximal, HumanBodyBones.LeftIndexIntermediate, HumanBodyBones.LeftIndexDistal },
            new[] { HumanBodyBones.LeftMiddleProximal, HumanBodyBones.LeftMiddleIntermediate, HumanBodyBones.LeftMiddleDistal },
            new[] { HumanBodyBones.LeftRingProximal, HumanBodyBones.LeftRingIntermediate, HumanBodyBones.LeftRingDistal },
            new[] { HumanBodyBones.LeftLittleProximal, HumanBodyBones.LeftLittleIntermediate, HumanBodyBones.LeftLittleDistal },
        };
        static readonly HumanBodyBones[][] RightFingers =
        {
            new[] { HumanBodyBones.RightThumbProximal, HumanBodyBones.RightThumbIntermediate, HumanBodyBones.RightThumbDistal },
            new[] { HumanBodyBones.RightIndexProximal, HumanBodyBones.RightIndexIntermediate, HumanBodyBones.RightIndexDistal },
            new[] { HumanBodyBones.RightMiddleProximal, HumanBodyBones.RightMiddleIntermediate, HumanBodyBones.RightMiddleDistal },
            new[] { HumanBodyBones.RightRingProximal, HumanBodyBones.RightRingIntermediate, HumanBodyBones.RightRingDistal },
            new[] { HumanBodyBones.RightLittleProximal, HumanBodyBones.RightLittleIntermediate, HumanBodyBones.RightLittleDistal },
        };

        readonly Transform wrist;
        readonly Quaternion wristOffset;
        readonly List<(Transform bone, Quaternion rest, Vector3 axis, float amount)> knuckles =
            new List<(Transform, Quaternion, Vector3, float)>();

        HandPose(Transform wrist, Quaternion wristOffset)
        {
            this.wrist = wrist;
            this.wristOffset = wristOffset;
        }

        public static HandPose[] Build(Animator a)
        {
            Transform root = a.transform;
            var result = new HandPose[2];
            for (int s = 0; s < 2; s++)
            {
                Transform wrist = a.GetBoneTransform(s == 0 ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
                if (wrist == null) continue;
                Transform middle = a.GetBoneTransform(s == 0 ? HumanBodyBones.LeftMiddleProximal : HumanBodyBones.RightMiddleProximal);
                Vector3 fingers = middle != null ? (middle.position - wrist.position).normalized
                                                 : (wrist.position - wrist.parent.position).normalized;
                Vector3 back = Vector3.ProjectOnPlane(root.up, fingers).normalized;
                var hand = new HandPose(wrist, Quaternion.Inverse(Quaternion.LookRotation(fingers, back)) * wrist.rotation);
                foreach (HumanBodyBones[] chain in s == 0 ? LeftFingers : RightFingers)
                {
                    bool thumb = chain[0] == HumanBodyBones.LeftThumbProximal || chain[0] == HumanBodyBones.RightThumbProximal;
                    for (int i = 0; i < chain.Length; i++)
                    {
                        Transform bone = a.GetBoneTransform(chain[i]);
                        if (bone == null) continue;
                        Transform next = i + 1 < chain.Length ? a.GetBoneTransform(chain[i + 1]) : null;
                        Vector3 dir = next != null ? next.position - bone.position
                                    : bone.parent != null ? bone.position - bone.parent.position : fingers;
                        Vector3 axis = Vector3.Cross(dir.normalized, -back);
                        if (axis.sqrMagnitude < 1e-6f) continue;
                        hand.knuckles.Add((bone, bone.localRotation, Quaternion.Inverse(bone.rotation) * axis.normalized, thumb ? 0.45f : 1f));
                    }
                }
                result[s] = hand;
            }
            return result;
        }

        public void Apply(float curl, float weight, Vector3 into, float gripTilt)
        {
            foreach (var k in knuckles)
                k.bone.localRotation = k.rest * Quaternion.AngleAxis(curl * k.amount, k.axis);
            if (weight <= 0f || into.sqrMagnitude < 0.01f) return;
            float tilt = gripTilt * Mathf.Deg2Rad;
            Vector3 fingers = into * Mathf.Cos(tilt) + Vector3.up * Mathf.Sin(tilt);
            Vector3 back = Vector3.ProjectOnPlane(Vector3.up, fingers).normalized;
            Quaternion target = Quaternion.LookRotation(fingers, back) * wristOffset;
            wrist.rotation = Quaternion.Slerp(wrist.rotation, target, weight);
        }
    }
}
