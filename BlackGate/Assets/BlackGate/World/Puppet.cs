using System;
using System.Collections.Generic;
using UnityEngine;

namespace BlackGate
{
    public enum Limb { LeftArm, RightArm, LeftLeg, RightLeg }

    /// <summary>
    /// A skinned subject posed entirely in code: the body frame, a spine bend, analytic two-bone IK for the four
    /// limbs and a clamped head turn. The PC and the headset pose their copies from the same numbers, which is
    /// what keeps the half of a body inside the screen and the half in the room one continuous figure.
    /// </summary>
    public sealed class Puppet
    {
        public readonly Transform root;            // feet on the ground at the origin, +Z is where the subject faces
        public readonly Transform model;
        public readonly float height;
        public readonly Renderer[] renderers;
        public Material material;
        readonly List<Material> materials = new List<Material>();

        readonly Dictionary<string, Transform> bones = new Dictionary<string, Transform>(StringComparer.OrdinalIgnoreCase);
        readonly List<Transform> all = new List<Transform>();
        readonly List<Quaternion> restLocal = new List<Quaternion>();
        readonly List<Vector3> restPosition = new List<Vector3>();
        readonly Dictionary<Transform, Quaternion> restInRoot = new Dictionary<Transform, Quaternion>();
        readonly Dictionary<Transform, Vector3> restPoint = new Dictionary<Transform, Vector3>();   // joints at rest, in the root
        readonly Transform hips, chest, neck, head;
        readonly Transform[] spine;
        readonly Transform[][] limbs = new Transform[4][];
        readonly Vector3[] endForwardRest = new Vector3[4], endPalmRest = new Vector3[4];
        struct FingerJoint { public Transform joint; public Vector3 axis; public float bend; }
        readonly List<FingerJoint>[] fingers = { new List<FingerJoint>(), new List<FingerJoint>() };
        Quaternion[] releaseRotations;
        Vector3 releasePelvis;
        public readonly float hipHeight, armLength, legLength, shoulderWidth, headHeight;
        public bool HasRig => hips != null;

        public Puppet(GameObject prefab, Transform parent, string name, float targetHeight, Material shared, int layer, uint renderingLayers, Dictionary<string, Material> byName = null)
        {
            root = new GameObject(name).transform;
            root.SetParent(parent, false);
            model = UnityEngine.Object.Instantiate(prefab, root, false).transform;
            model.name = "Model";
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
            {
                t.gameObject.layer = layer;
                if (!bones.ContainsKey(t.name)) bones[t.name] = t;
            }
            root.gameObject.layer = layer;
            foreach (var animator in model.GetComponentsInChildren<Animator>(true)) animator.enabled = false;
            renderers = model.GetComponentsInChildren<Renderer>(true);
            material = new Material(shared) { name = shared.name + " (" + name + ")" };
            materials.Add(material);
            var instances = new Dictionary<string, Material>();
            var bounds = new Bounds();
            bool any = false;
            foreach (var r in renderers)
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    string imported = mats[i] ? mats[i].name : "";
                    if (byName != null && byName.TryGetValue(imported, out var special))
                    {
                        if (!instances.TryGetValue(imported, out var instance)) { instance = new Material(special) { name = special.name + " (" + name + ")" }; instances[imported] = instance; materials.Add(instance); }
                        mats[i] = instance;
                    }
                    else mats[i] = material;
                }
                r.sharedMaterials = mats;
                r.renderingLayerMask = renderingLayers;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                if (r is SkinnedMeshRenderer skin) { skin.updateWhenOffscreen = true; skin.quality = SkinQuality.Bone4; }
                if (!any) { bounds = r.bounds; any = true; } else bounds.Encapsulate(r.bounds);
            }

            hips = Bone("Hips"); head = Bone("Head"); neck = Bone("neck"); chest = Bone("Spine");
            if (hips && head)
            {
                // a rig is measured by its joints: skinned bounds are unreliable before the first frame is drawn
                Vector3 left = (Bone("LeftArm").position - Bone("RightArm").position).normalized;
                Vector3 bodyUp = (head.position - hips.position).normalized;
                Vector3 forward = Vector3.Cross(bodyUp, left).normalized;
                Quaternion upright = Quaternion.FromToRotation(bodyUp, root.up);
                model.rotation = upright * model.rotation;
                Vector3 flat = Vector3.ProjectOnPlane(upright * forward, root.up).normalized;
                model.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(flat, root.forward, root.up), root.up) * model.rotation;   // yaw only: opposite vectors must not flip it over
                float Top() { var end = Bone("head_end"); return end ? end.position.y : head.position.y + (head.position.y - neck.position.y) * 1.7f; }
                float Bottom() { return Mathf.Min(Bone("LeftToeBase").position.y, Bone("RightToeBase").position.y) - 0.012f * (Top() - hips.position.y); }
                model.localScale *= targetHeight / Mathf.Max(1e-5f, Top() - Bottom());
                model.position += new Vector3(root.position.x - hips.position.x, root.position.y - Bottom(), root.position.z - hips.position.z);
            }
            else
            {
                model.localScale *= targetHeight / Mathf.Max(0.01f, bounds.size.y);
                bounds = Recalculate();
                model.position += root.position - new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            }
            height = targetHeight;

            if (!hips) return;
            spine = new[] { Bone("Spine02"), Bone("Spine01"), Bone("Spine") };
            limbs[0] = new[] { Bone("LeftArm"), Bone("LeftForeArm"), Bone("LeftHand") };
            limbs[1] = new[] { Bone("RightArm"), Bone("RightForeArm"), Bone("RightHand") };
            limbs[2] = new[] { Bone("LeftUpLeg"), Bone("LeftLeg"), Bone("LeftFoot") };
            limbs[3] = new[] { Bone("RightUpLeg"), Bone("RightLeg"), Bone("RightFoot") };
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
            {
                all.Add(t); restLocal.Add(t.localRotation); restPosition.Add(t.localPosition);
                restInRoot[t] = Quaternion.Inverse(root.rotation) * t.rotation;
                restPoint[t] = root.InverseTransformPoint(t.position);
            }
            hipHeight = hips.position.y - root.position.y;
            headHeight = head.position.y - root.position.y;
            armLength = Vector3.Distance(limbs[0][0].position, limbs[0][1].position) + Vector3.Distance(limbs[0][1].position, limbs[0][2].position);
            legLength = Vector3.Distance(limbs[2][0].position, limbs[2][1].position) + Vector3.Distance(limbs[2][1].position, limbs[2][2].position);
            shoulderWidth = Vector3.Distance(limbs[0][0].position, limbs[1][0].position);
            Vector3 leftSide = -root.right;
            for (int i = 0; i < 4; i++)
            {
                Vector3 along = (limbs[i][2].position - limbs[i][1].position).normalized;
                Vector3 side = (i % 2 == 0 ? 1 : -1) * leftSide;
                Vector3 palm = i < 2 ? Vector3.ProjectOnPlane(-side, along).normalized : -root.up;
                Vector3 tips = i < 2 ? along : Vector3.ProjectOnPlane(root.forward, Vector3.up).normalized;
                if (i < 2) MapHand(i, ref tips, ref palm);
                endForwardRest[i] = root.InverseTransformDirection(tips);
                endPalmRest[i] = root.InverseTransformDirection(palm);
            }
        }

        void MapHand(int index, ref Vector3 tips, ref Vector3 palm)
        {
            string side = index == 0 ? "Left" : "Right";
            Transform middle = Bone(side + "Middle1");
            if (!middle) return;
            tips = (middle.position - limbs[index][2].position).normalized;
            var across = Bone(side + "Index1").position - Bone(side + "Little1").position;
            var normal = Vector3.Cross(tips, across).normalized;
            if (Vector3.Dot(normal, palm) < 0) normal = -normal;
            palm = normal;
            foreach (string digit in new[] { "Thumb", "Index", "Middle", "Ring", "Little" })
            {
                bool thumb = digit == "Thumb";
                for (int n = 1; n <= 3; n++)
                {
                    var bone = Bone(side + digit + n);
                    var next = Bone(side + digit + (n + 1));
                    Vector3 segment = next ? next.position - bone.position : bone.position - bone.parent.position;
                    Vector3 toward = thumb ? (middle.position - bone.position).normalized + palm * 0.35f : palm;
                    fingers[index].Add(new FingerJoint { joint = bone, axis = bone.InverseTransformDirection(Vector3.Cross(segment, toward).normalized),
                        bend = thumb ? (n == 1 ? 22 : 28) : (n == 1 ? 45 : n == 2 ? 59 : 35) });
                }
            }
        }

        public void Grip(Limb arm, float pressure)
        {
            foreach (var finger in fingers[(int)arm])
                finger.joint.localRotation *= Quaternion.AngleAxis(finger.bend * pressure, finger.axis);
        }

        // Both poses are sampled from the cue clock in the same frame, including after a late join.
        public void CaptureRelease()
        {
            if (releaseRotations == null) releaseRotations = new Quaternion[all.Count];
            for (int i = 0; i < all.Count; i++) releaseRotations[i] = all[i].localRotation;
            releasePelvis = root.InverseTransformPoint(hips.position);
        }

        public void FallFromRelease(float progress)
        {
            var landingPelvis = root.InverseTransformPoint(hips.position);
            float tuck = Mathf.SmoothStep(0, 1, progress);
            for (int i = 0; i < all.Count; i++) all[i].localRotation = Quaternion.Slerp(releaseRotations[i], all[i].localRotation, tuck);
            var p = Vector3.Lerp(releasePelvis, landingPelvis, tuck);
            p.y = Mathf.Lerp(releasePelvis.y, landingPelvis.y, progress * progress);
            hips.position = root.TransformPoint(p);
        }

        Bounds Recalculate()
        {
            var b = new Bounds(); bool any = false;
            foreach (var r in renderers)
            {
                Bounds rb;
                if (r is SkinnedMeshRenderer skin)
                {
                    // local bounds of a skinned mesh are in the root bone's space
                    var t = skin.rootBone ? skin.rootBone : skin.transform;
                    rb = Transformed(skin.localBounds, t.localToWorldMatrix);
                }
                else rb = r.bounds;
                if (!any) { b = rb; any = true; } else b.Encapsulate(rb);
            }
            return b;
        }

        static Bounds Transformed(Bounds local, Matrix4x4 m)
        {
            var b = new Bounds(m.MultiplyPoint3x4(local.center), Vector3.zero);
            for (int i = 0; i < 8; i++)
                b.Encapsulate(m.MultiplyPoint3x4(local.center + Vector3.Scale(local.extents, new Vector3((i & 1) * 2 - 1, (i >> 1 & 1) * 2 - 1, (i >> 2 & 1) * 2 - 1))));
            return b;
        }

        public string Describe()
        {
            var sb = new System.Text.StringBuilder();
            sb.Append(root.name).Append(" modelScale=").Append(model.lossyScale.ToString("F4")).Append(" modelPos=").Append(model.position.ToString("F3"));
            if (hips) sb.Append(" hips=").Append(hips.position.ToString("F3")).Append(" head=").Append(head.position.ToString("F3")).Append(" hipsScale=").Append(hips.lossyScale.ToString("F4"));
            foreach (var r in renderers)
            {
                sb.Append(" | ").Append(r.name).Append(" bounds=").Append(r.bounds.center.ToString("F2")).Append("/").Append(r.bounds.size.ToString("F2")).Append(" scale=").Append(r.transform.lossyScale.ToString("F4"));
                if (r is SkinnedMeshRenderer k) sb.Append(" rootBone=").Append(k.rootBone ? k.rootBone.name : "none").Append(" local=").Append(k.localBounds.center.ToString("F2")).Append("/").Append(k.localBounds.size.ToString("F2")).Append(" bones=").Append(k.bones.Length).Append(" verts=").Append(k.sharedMesh.vertexCount).Append(" bind0=").Append(k.sharedMesh.bindposes.Length > 0 ? k.sharedMesh.bindposes[0].lossyScale.ToString("F3") : "-");
            }
            return sb.ToString();
        }

        public Transform Bone(string name) => bones.TryGetValue(name, out var t) ? t : null;
        public Transform Head => head;
        public Transform Hips => hips;
        public Transform Chest => chest;
        public Transform End(Limb limb) => limbs[(int)limb][2];
        public Transform Mid(Limb limb) => limbs[(int)limb][1];
        public Transform Start(Limb limb) => limbs[(int)limb][0];

        public void Show(bool visible)
        {
            if (root.gameObject.activeSelf != visible) root.gameObject.SetActive(visible);
        }

        /// <summary>Back to the bind pose; every frame starts here so poses never accumulate error.</summary>
        public void Begin()
        {
            for (int i = 0; i < all.Count; i++) { all[i].localRotation = restLocal[i]; all[i].localPosition = restPosition[i]; }
        }

        /// <summary>Places the pelvis: position of the hip joint and the frame the torso grows from (+Z front, +Y head).</summary>
        public void Body(Vector3 worldHips, Quaternion worldFrame)
        {
            hips.rotation = worldFrame * restInRoot[hips];
            hips.position = worldHips;
        }

        public Quaternion HeadFrame => head.rotation * Quaternion.Inverse(restInRoot[head]);
        public Quaternion ChestFrame => chest.rotation * Quaternion.Inverse(restInRoot[chest]);
        public Quaternion BodyFrame => hips.rotation * Quaternion.Inverse(restInRoot[hips]);

        /// <summary>Curls the spine: pitch forward (+), yaw to the right (+), roll. Degrees, shared by three vertebrae.</summary>
        public void Bend(float pitch, float yaw, float roll)
        {
            Quaternion frame = BodyFrame;
            foreach (var b in spine)
            {
                Quaternion q = Quaternion.AngleAxis(pitch / 3f, frame * Vector3.right) * Quaternion.AngleAxis(yaw / 3f, frame * Vector3.up) * Quaternion.AngleAxis(roll / 3f, frame * Vector3.forward);
                Vector3 pivot = b.position;
                b.rotation = q * b.rotation;
                b.position = pivot;
                frame = q * frame;
            }
        }

        /// <summary>Turns neck and head toward a point, within what a neck can do.</summary>
        public void Look(Vector3 worldTarget, float weight = 1, float maxYaw = 70, float maxPitch = 40, float roll = 0)
        {
            Quaternion frame = ChestFrame;
            Vector3 local = Quaternion.Inverse(frame) * (worldTarget - head.position);
            if (local.sqrMagnitude < 1e-6f) return;
            float yaw = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, -maxYaw, maxYaw) * weight;
            float pitch = Mathf.Clamp(-Mathf.Atan2(local.y, new Vector2(local.x, local.z).magnitude) * Mathf.Rad2Deg, -maxPitch, maxPitch) * weight;
            Turn(neck, frame, yaw * 0.4f, pitch * 0.4f, roll * 0.3f);
            Turn(head, frame, yaw * 0.6f, pitch * 0.6f, roll * 0.7f);
        }

        static void Turn(Transform bone, Quaternion frame, float yaw, float pitch, float roll)
        {
            Vector3 pivot = bone.position;
            bone.rotation = Quaternion.AngleAxis(yaw, frame * Vector3.up) * Quaternion.AngleAxis(pitch, frame * Vector3.right) * Quaternion.AngleAxis(roll, frame * Vector3.forward) * bone.rotation;
            bone.position = pivot;
        }

        /// <summary>Two-bone IK. The elbow or knee bends toward <paramref name="worldHint"/>.</summary>
        public void Reach(Limb limb, Vector3 worldTarget, Vector3 worldHint, Plane? support = null)
        {
            var chain = limbs[(int)limb];
            Transform a = chain[0], b = chain[1], c = chain[2];
            float lab = Vector3.Distance(a.position, b.position), lbc = Vector3.Distance(b.position, c.position);
            Vector3 toTarget = worldTarget - a.position;
            float reach = Mathf.Clamp(toTarget.magnitude, Mathf.Abs(lab - lbc) + 0.002f, lab + lbc - 0.002f);
            Vector3 dir = toTarget.sqrMagnitude > 1e-8f ? toTarget.normalized : a.up;
            // where the middle joint must be: on the circle around the a->target axis, on the hint's side
            float along = (lab * lab - lbc * lbc + reach * reach) / (2f * reach);
            float radius = Mathf.Sqrt(Mathf.Max(0f, lab * lab - along * along));
            Vector3 bend = Vector3.ProjectOnPlane(worldHint - a.position, dir);
            if (bend.sqrMagnitude < 1e-6f) bend = Vector3.ProjectOnPlane(b.position - a.position, dir);
            if (bend.sqrMagnitude < 1e-6f) bend = Vector3.ProjectOnPlane(Vector3.up, dir);
            Vector3 center = a.position + dir * along;
            Vector3 middle = center + bend.normalized * radius;
            // Keep the knee on the reachable arc when it meets the surveyed desktop.
            if (support.HasValue && support.Value.GetDistanceToPoint(middle) < 0)
            {
                Plane plane = support.Value;
                Vector3 rise = Vector3.ProjectOnPlane(plane.normal, dir);
                if (rise.sqrMagnitude > 1e-6f && radius > .0001f)
                {
                    float lift = Mathf.Clamp(-plane.GetDistanceToPoint(center) / (radius * rise.magnitude), -1f, 1f);
                    Vector3 tangent = Vector3.Cross(dir, rise).normalized;
                    if (Vector3.Dot(tangent, bend) < 0) tangent = -tangent;
                    middle = center + radius * (rise.normalized * lift + tangent * Mathf.Sqrt(1 - lift * lift));
                }
            }
            Vector3 end = a.position + dir * reach;
            Aim(a, b.position - a.position, middle - a.position);
            Aim(b, c.position - b.position, end - b.position);
        }

        static void Aim(Transform joint, Vector3 current, Vector3 wanted)
        {
            Vector3 pivot = joint.position;
            joint.rotation = Quaternion.FromToRotation(current, wanted) * joint.rotation;
            joint.position = pivot;
        }

        /// <summary>Orients a hand or foot: where the fingers or toes point and what the palm or sole presses against.</summary>
        public void Plant(Limb limb, Vector3 worldFingers, Vector3 worldPalm)
        {
            int i = (int)limb;
            Transform end = limbs[i][2];
            Vector3 restFingers = root.rotation * endForwardRest[i], restPalm = root.rotation * endPalmRest[i];
            Quaternion from = Quaternion.LookRotation(restFingers, -restPalm), to = Quaternion.LookRotation(worldFingers, -worldPalm);
            Vector3 pivot = end.position;
            end.rotation = to * Quaternion.Inverse(from) * (root.rotation * restInRoot[end]);
            end.position = pivot;
        }

        public void SetProperty(string name, float value) { foreach (var m in materials) m.SetFloat(name, value); }
        public void SetProperty(string name, Vector4 value) { foreach (var m in materials) m.SetVector(name, value); }
        public void SetProperty(string name, Matrix4x4 value) { foreach (var m in materials) m.SetMatrix(name, value); }
        public Vector3 RestPoint(Transform bone) => restPoint.TryGetValue(bone, out var p) ? p : Vector3.zero;
        public void Dispose() { foreach (var m in materials) if (m) UnityEngine.Object.Destroy(m); if (root) UnityEngine.Object.Destroy(root.gameObject); }
    }
}
