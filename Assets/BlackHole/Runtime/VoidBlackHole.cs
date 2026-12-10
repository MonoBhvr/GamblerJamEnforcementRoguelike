using System.Collections.Generic;
using UnityEngine;

namespace Enforcement.BlackHole
{
    [ExecuteAlways, DisallowMultipleComponent]
    [AddComponentMenu("Black Hole/Void Black Hole")]
    public sealed class VoidBlackHole : MonoBehaviour
    {
        private static readonly int Center = Shader.PropertyToID("_BHCenter");
        private static readonly int Axis = Shader.PropertyToID("_BHAxis");
        private static readonly int Disc = Shader.PropertyToID("_BHDisc");
        private static readonly int Motion = Shader.PropertyToID("_BHMotion");
        private static readonly int Tint = Shader.PropertyToID("_BHColor");
        private static readonly int Phase = Shader.PropertyToID("_BHPhase");
        private static readonly int Burst = Shader.PropertyToID("_BHBurst");
        private static readonly int Tint2 = Shader.PropertyToID("_BHColor2");

        internal static readonly List<VoidBlackHole> Active = new();

        private MaterialPropertyBlock block;

        [Min(0.01f)] public float influenceRadius = 1.5f;
        [Range(0.02f, 0.9f)] public float horizonRatio = 0.12f;
        [Range(0f, 1f)] public float gravity = 0.064f;
        [Range(0f, 1f)] public float discInnerRatio = 0.28f;
        [Range(0f, 1f)] public float discOuterRatio = 0.707f;
        [ColorUsage(true, true)] public Color discColor = new(2.6f, 0.9f, 0.25f, 1f);
        [ColorUsage(true, true)] public Color outerColor = new(1.1f, 0.25f, 2.2f, 1f);
        public float discSpeed = 3f;
        [Range(0f, 4f)] public float inflowSpeed = 1.56f;
        public float dopplerFactor = 30f;
        public float hueShift = -0.03f;
        [Range(0f, 1f)] public float hueRadius = 1f;
        [Range(0f, 80f)] public float axisTilt = 20f;
        public float precessionSpeed = 25f;
        public bool randomizeMotion = true;
        [Range(0f, 0.8f)] public float speedVariance = 0.4f;

        public float WorldRadius => influenceRadius * Mathf.Max(
            Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.y), Mathf.Abs(transform.lossyScale.z));

        private float seed;
        private int burstMode;
        private float burstStart;
        private float burstDuration;
        private float burstScale = 1f;
        private bool destroyAfterBurst;

        public float SphereRadius => WorldRadius * (burstMode != 0 ? burstScale : 1f);

        public void PlayRing(bool outward, float duration, float scale, bool destroyWhenDone)
        {
            burstMode = outward ? 1 : -1;
            burstStart = Time.time;
            burstDuration = Mathf.Max(0.05f, duration);
            burstScale = Mathf.Max(1f, scale);
            destroyAfterBurst = destroyWhenDone;
        }

        private float BurstProgress => burstMode == 0 ? 0f : Mathf.Clamp01((Time.time - burstStart) / burstDuration);

        private void Update()
        {
            if (burstMode == 0 || Time.time - burstStart < burstDuration) return;
            burstMode = 0;
            if (destroyAfterBurst && Application.isPlaying) Destroy(gameObject);
        }

        private void OnEnable()
        {
            seed = Mathf.Abs(Mathf.Sin(GetInstanceID() * 12.9898f) * 43758.5453f) % 1f;
            Active.Add(this);
        }

        private void OnDisable() => Active.Remove(this);

        internal MaterialPropertyBlock Bind(float screenRadius, out Matrix4x4 matrix)
        {
            block ??= new MaterialPropertyBlock();
            float baseRadius = WorldRadius;
            float radius = SphereRadius;
            var position = transform.position;
            float phase = randomizeMotion ? seed : 0f;
            float speedScale = randomizeMotion ? 1f + (seed - 0.5f) * 2f * speedVariance : 1f;
            float clock = Time.realtimeSinceStartup;
            var axis = Quaternion.AngleAxis(precessionSpeed * speedScale * clock + phase * 360f, Vector3.up) *
                (Quaternion.AngleAxis(axisTilt, transform.right) * transform.up);
            block.SetVector(Center, new Vector4(position.x, position.y, position.z, radius));
            block.SetVector(Axis, new Vector4(axis.x, axis.y, axis.z, horizonRatio));
            block.SetVector(Disc, new Vector4(Mathf.Min(discInnerRatio, discOuterRatio), discOuterRatio, gravity, inflowSpeed));
            block.SetVector(Motion, new Vector4(discSpeed, dopplerFactor, hueShift, hueRadius));
            block.SetColor(Tint, discColor);
            block.SetColor(Tint2, outerColor);
            block.SetVector(Phase, new Vector4(phase * 97f, speedScale, 0, 0));
            block.SetVector(Burst, burstMode == 0 ? Vector4.zero : new Vector4(BurstProgress, baseRadius, burstMode, 0));
            matrix = Matrix4x4.TRS(position, Quaternion.identity, Vector3.one * radius * 1.02f);
            return block;
        }

        internal Bounds WorldBounds => new(transform.position, Vector3.one * (SphereRadius * 2.1f));

        private void OnDrawGizmosSelected()
        {
            var position = transform.position;
            float radius = WorldRadius;
            Gizmos.color = new Color(0.3f, 0.7f, 1f);
            Gizmos.DrawWireSphere(position, radius);
            Gizmos.color = Color.black;
            Gizmos.DrawWireSphere(position, radius * horizonRatio);
        }
    }
}
