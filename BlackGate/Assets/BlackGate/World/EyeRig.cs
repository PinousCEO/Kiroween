using System;
using UnityEngine;

namespace BlackGate
{
    /// <summary>Rotates the separate eyes behind the cut lids. The closed shape is the original face scan.</summary>
    public sealed class EyeRig
    {
        readonly Puppet man;
        readonly Transform left, right, leftIris, rightIris;
        readonly SkinnedMeshRenderer face;
        readonly int blinkIndex, questionIndex;
        public static bool Debug;

        public EyeRig(Puppet man)
        {
            this.man = man;
            left = man.Bone("EyeLeft");
            right = man.Bone("EyeRight");
            leftIris = man.Bone("IrisLeft");
            rightIris = man.Bone("IrisRight");
            foreach (var renderer in man.renderers)
            {
                if (!(renderer is SkinnedMeshRenderer skin)) continue;
                int blink = FindShape(skin.sharedMesh, "Blink");
                if (blink < 0) continue;
                face = skin;
                blinkIndex = blink;
                questionIndex = FindShape(skin.sharedMesh, "Question");
                break;
            }
            if (!left || !right || !leftIris || !rightIris || !face || questionIndex < 0)
                throw new InvalidOperationException("The interview rig requires two eye bones and the Blink and Question face shapes.");
        }

        static int FindShape(Mesh mesh, string name)
        {
            for (int i = 0; i < mesh.blendShapeCount; i++)
            {
                string key = mesh.GetBlendShapeName(i);
                if (key == name || key.EndsWith("." + name, StringComparison.Ordinal)) return i;
            }
            return -1;
        }

        static float Hash(float n) => Mathf.Repeat(Mathf.Sin(n * 127.1f) * 43758.5453f, 1f);

        public static Vector3 Fixation(float time)
        {
            float pick = Hash(Mathf.Floor(time / 0.85f) * 3.3f);
            return pick < 0.34f ? new Vector3(-0.032f, 0, 0) : pick < 0.68f ? new Vector3(0.032f, 0, 0) : pick < 0.86f ? new Vector3(0, -0.07f, 0) : Vector3.zero;
        }

        public static float Blink(float time, bool stare)
        {
            if (stare) return 0;
            const float period = 5.7f, length = 0.2f;
            float i = Mathf.Floor(time / period);
            float phase = (time - (i * period + Hash(i * 1.7f) * (period - 0.6f))) / length;
            if (phase < 0 || phase > 1) return 0;
            return phase < 0.32f ? phase / 0.32f : 1 - (phase - 0.32f) / 0.68f;
        }

        public void Aim(Vector3 target, float blink, float question)
        {
            Quaternion frame = man.HeadFrame;
            Turn(left, leftIris, frame, target);
            Turn(right, rightIris, frame, target);
            face.SetBlendShapeWeight(blinkIndex, Mathf.Clamp01(blink) * 100);
            face.SetBlendShapeWeight(questionIndex, Mathf.Clamp01(question) * 100);
            if (Debug) UnityEngine.Debug.Log($"Interview eyes {left.position:F4}, {right.position:F4}, target {target:F4}");
        }

        static void Turn(Transform eye, Transform iris, Quaternion frame, Vector3 target)
        {
            Vector3 d = Quaternion.Inverse(frame) * (target - eye.position);
            if (d.sqrMagnitude < 1e-7f) return;
            float yaw = Mathf.Clamp(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, -34f, 34f);
            float pitch = Mathf.Clamp(-Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg, -22f, 24f);
            Vector3 desired = frame * Quaternion.Euler(pitch, yaw, 0) * Vector3.forward;
            eye.rotation = Quaternion.FromToRotation(iris.position - eye.position, desired) * eye.rotation;
        }
    }
}
