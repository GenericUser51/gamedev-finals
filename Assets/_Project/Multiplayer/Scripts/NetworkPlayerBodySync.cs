using System;
using Showrunner.Player;
using Unity.Netcode;
using UnityEngine;

namespace Showrunner.Multiplayer
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerBodyAnimator))]
    public class NetworkPlayerBodySync : NetworkBehaviour
    {
        [SerializeField] float sendRate = 20f;

        public struct NetBodyState : INetworkSerializable, IEquatable<NetBodyState>
        {
            const float PitchScale = 0.75f;

            public byte State;
            public byte Flags;
            public ushort VelocityX, VelocityY, VelocityZ;
            public sbyte Pitch;
            public byte Progress;
            public Vector3 Anchor;
            public ushort NormalYaw;

            public static NetBodyState Pack(in PlayerPose s) => new NetBodyState
            {
                State = (byte)s.State,
                Flags = (byte)((s.Crouched ? 1 : 0) | (s.WallSide < 0 ? 2 : 0) | (s.WallSide > 0 ? 4 : 0) | (s.Grounded ? 8 : 0)),
                VelocityX = Mathf.FloatToHalf(s.Velocity.x),
                VelocityY = Mathf.FloatToHalf(s.Velocity.y),
                VelocityZ = Mathf.FloatToHalf(s.Velocity.z),
                Pitch = (sbyte)Mathf.Clamp(Mathf.RoundToInt(s.LookPitch / PitchScale), -127, 127),
                Progress = (byte)Mathf.RoundToInt(Mathf.Clamp01(s.Progress) * 255f),
                Anchor = s.Anchor,
                NormalYaw = Mathf.FloatToHalf(Mathf.Atan2(s.AnchorNormal.x, s.AnchorNormal.z) * Mathf.Rad2Deg),
            };

            public PlayerPose Unpack()
            {
                float yaw = Mathf.HalfToFloat(NormalYaw) * Mathf.Deg2Rad;
                return new PlayerPose
                {
                    State = (MovementStateId)State,
                    Crouched = (Flags & 1) != 0,
                    Grounded = (Flags & 8) != 0,
                    WallSide = (sbyte)((Flags & 2) != 0 ? -1 : (Flags & 4) != 0 ? 1 : 0),
                    Velocity = new Vector3(Mathf.HalfToFloat(VelocityX), Mathf.HalfToFloat(VelocityY), Mathf.HalfToFloat(VelocityZ)),
                    LookPitch = Pitch * PitchScale,
                    Progress = Progress / 255f,
                    Anchor = Anchor,
                    AnchorNormal = new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw)),
                };
            }

            public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
            {
                serializer.SerializeValue(ref State);
                serializer.SerializeValue(ref Flags);
                serializer.SerializeValue(ref VelocityX);
                serializer.SerializeValue(ref VelocityY);
                serializer.SerializeValue(ref VelocityZ);
                serializer.SerializeValue(ref Pitch);
                serializer.SerializeValue(ref Progress);
                serializer.SerializeValue(ref Anchor);
                serializer.SerializeValue(ref NormalYaw);
            }

            public bool Equals(NetBodyState o) =>
                State == o.State && Flags == o.Flags && VelocityX == o.VelocityX && VelocityY == o.VelocityY &&
                VelocityZ == o.VelocityZ && Pitch == o.Pitch && Progress == o.Progress && Anchor == o.Anchor &&
                NormalYaw == o.NormalYaw;

            public override bool Equals(object obj) => obj is NetBodyState o && Equals(o);
            public override int GetHashCode() => HashCode.Combine(State, Flags, VelocityX, VelocityZ, Pitch, Progress);
        }

        readonly NetworkVariable<NetBodyState> net = new NetworkVariable<NetBodyState>(
            default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        PlayerBodyAnimator bodyAnimator;
        float nextSendTime;

        void Awake() => bodyAnimator = GetComponent<PlayerBodyAnimator>();

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            if (IsOwner) return;
            net.OnValueChanged += OnReceived;
            bodyAnimator.ApplyRemoteState(net.Value.Unpack());
        }

        public override void OnNetworkDespawn()
        {
            net.OnValueChanged -= OnReceived;
            base.OnNetworkDespawn();
        }

        void OnReceived(NetBodyState previous, NetBodyState current) => bodyAnimator.ApplyRemoteState(current.Unpack());

        void LateUpdate()
        {
            if (!IsSpawned || !IsOwner) return;
            NetBodyState packed = NetBodyState.Pack(bodyAnimator.Current);
            bool moveChanged = packed.State != net.Value.State || packed.Flags != net.Value.Flags;
            if (!moveChanged && Time.unscaledTime < nextSendTime) return;
            if (packed.Equals(net.Value)) return;
            net.Value = packed;
            nextSendTime = Time.unscaledTime + 1f / Mathf.Max(1f, sendRate);
        }
    }
}
