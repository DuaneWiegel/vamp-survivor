// Crimson Vigil 3D: procedural animation for the Blender models. Parts were exported as separate
// objects pivoting on their joints (LegL, ArmR, WingL, Head, Body, Flame...), so walking, flapping
// and flickering are just rotations computed here every frame. No animation clips needed.
using UnityEngine;

namespace CrimsonVigil.View
{
    public sealed class Rig : MonoBehaviour
    {
        sealed class Joint
        {
            public Transform t;
            public Quaternion rot;
            public Vector3 pos, scale, right, fwd, up;
            public float side;

            public void Reset()
            {
                t.localRotation = rot;
                t.localPosition = pos;
                t.localScale = scale;
            }

            public void Swing(float deg) => t.localRotation = Quaternion.AngleAxis(deg, right) * rot;
            public void Roll(float deg) => t.localRotation = Quaternion.AngleAxis(deg, fwd) * rot;
            public void Lift(float h) => t.localPosition = pos + up * h;
        }

        public string modelName;
        Transform fix;
        Quaternion fixRot;
        Vector3 fixPos;
        Joint body, head, legL, legR, armL, armR, wingL, wingR, flame;
        Renderer[] renderers;
        MaterialPropertyBlock mpb;
        bool tinted;

        public void Bind(string name)
        {
            modelName = name;
            fix = transform.Find("fix");
            if (fix) { fixRot = fix.localRotation; fixPos = fix.localPosition; }
            body = J("Body"); head = J("Head");
            legL = J("LegL"); legR = J("LegR");
            armL = J("ArmL"); armR = J("ArmR");
            wingL = J("WingL"); wingR = J("WingR");
            flame = J("Flame");
            renderers = GetComponentsInChildren<Renderer>(true);
            mpb = new MaterialPropertyBlock();
        }

        Joint J(string name)
        {
            var t = ModelLibrary.Part(gameObject, name);
            if (!t) return null;
            var p = t.parent;
            return new Joint
            {
                t = t, rot = t.localRotation, pos = t.localPosition, scale = t.localScale,
                right = p.InverseTransformDirection(transform.right).normalized,
                fwd = p.InverseTransformDirection(transform.forward).normalized,
                up = p.InverseTransformDirection(transform.up),
                side = Mathf.Sign(transform.InverseTransformPoint(t.position).x + 1e-4f),
            };
        }

        public void ResetPose()
        {
            foreach (var j in new[] { body, head, legL, legR, armL, armR, wingL, wingR, flame }) j?.Reset();
            if (fix) { fix.localRotation = fixRot; fix.localPosition = fixPos; }
            Tint(Color.black);
        }

        // Walk cycle. amount 0..1 blends from idle to a full stride.
        public void Walk(float phase, float amount, float stride = 34f)
        {
            float s = Mathf.Sin(phase);
            if (legL != null) legL.Swing(stride * amount * s * legL.side);
            if (legR != null) legR.Swing(stride * amount * s * legR.side);
            if (armL != null) armL.Swing(-stride * 0.8f * amount * s * armL.side);
            if (armR != null) armR.Swing(-stride * 0.8f * amount * s * armR.side);
            if (body != null) body.Lift(Mathf.Abs(Mathf.Cos(phase)) * 0.05f * amount);
            if (head != null) head.Swing(Mathf.Sin(phase * 2) * 3f * amount);
        }

        public void Idle(float t)
        {
            if (body != null) body.Lift(Mathf.Sin(t * 2.2f) * 0.015f);
            if (head != null) head.Swing(Mathf.Sin(t * 1.3f) * 3f);
            if (armL != null) armL.Swing(Mathf.Sin(t * 2.2f) * 3f);
            if (armR != null) armR.Swing(-Mathf.Sin(t * 2.2f) * 3f);
            if (legL != null) legL.Swing(0);
            if (legR != null) legR.Swing(0);
        }

        // Arms raised forward (casting / clawing).
        public void Reach(float amount)
        {
            if (armL != null) armL.Swing(-70 * amount);
            if (armR != null) armR.Swing(-70 * amount);
        }

        public void Flap(float deg)
        {
            if (wingL != null) wingL.Roll(deg * -wingL.side);
            if (wingR != null) wingR.Roll(deg * -wingR.side);
        }

        public void Flicker(float t, float seed)
        {
            if (flame == null) return;
            float k = 1 + Mathf.Sin(t * 13 + seed) * 0.12f + Mathf.Sin(t * 23 + seed * 2) * 0.08f;
            flame.t.localScale = new Vector3(flame.scale.x * (2 - k), flame.scale.y * (2 - k), flame.scale.z * k);
        }

        public void Hover(float h)
        {
            if (fix) fix.localPosition = fixPos + Vector3.up * h;
        }

        public void Lean(float forwardDeg, float sideDeg = 0)
        {
            if (fix) fix.localRotation = Quaternion.Euler(forwardDeg, 0, sideDeg) * fixRot;
        }

        public void Tint(Color emission)
        {
            if (renderers == null) return;
            bool on = emission.maxColorComponent > 0.003f;
            if (!on && !tinted) return;
            tinted = on;
            if (on)
            {
                mpb.Clear();
                mpb.SetColor("_EmissionColor", emission);
                foreach (var r in renderers) r.SetPropertyBlock(mpb);
            }
            else
            {
                foreach (var r in renderers) r.SetPropertyBlock(null);
            }
        }

        public void SetShadows(bool on)
        {
            if (renderers == null) return;
            foreach (var r in renderers)
                r.shadowCastingMode = on ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
}
