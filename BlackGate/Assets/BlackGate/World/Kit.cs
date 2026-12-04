using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BlackGate
{
    /// <summary>Layers and rendering layers that keep the inside of the screen and the room apart.</summary>
    public static class Realm
    {
        public const int ScreenLayer = 6;      // what the PC draws: the cell beyond the glass
        public const int RoomLayer = 7;        // what the headset (or the room preview) draws
        public const uint ScreenLight = 1u << 1;
        public const uint RoomLight = 1u << 2;
        public const float FloorY = -1.25f;    // cell floor below the centre of the monitor, metres
        public const float CeilingY = 1.65f;
    }

    /// <summary>Small construction helpers shared by the cells, the room preview and the effects.</summary>
    public sealed class Kit
    {
        public readonly GateCatalog catalog;
        static Mesh cube, quad;
        readonly List<Object> owned = new List<Object>();

        public Kit(GateCatalog catalog) { this.catalog = catalog; }

        public Material Mat(string key) => catalog.Get<Material>("mat/" + key);
        public Shader Shader(string name) => catalog.Get<Shader>("shader/" + name);

        public Material Own(Material m) { owned.Add(m); return m; }
        public void Dispose() { foreach (var o in owned) if (o) Object.Destroy(o); owned.Clear(); }

        public static Transform Node(Transform parent, string name, Vector3 localPosition, int layer)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = localPosition;
            t.gameObject.layer = layer;
            return t;
        }

        static Mesh Cube()
        {
            if (cube) return cube;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            Vector3[] dirs = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            foreach (var d in dirs)
            {
                Vector3 a = Mathf.Abs(d.y) > 0.5f ? Vector3.right : Vector3.up, b = Vector3.Cross(d, a);
                int s = v.Count;
                for (int i = 0; i < 4; i++)
                {
                    float x = (i == 1 || i == 2) ? 0.5f : -0.5f, y = i >= 2 ? 0.5f : -0.5f;
                    v.Add(d * 0.5f + a * y + b * x); n.Add(d); uv.Add(new Vector2(x + 0.5f, y + 0.5f));
                }
                tri.AddRange(new[] { s, s + 2, s + 1, s, s + 3, s + 2 });
            }
            cube = new Mesh { name = "Gate cube" };
            cube.SetVertices(v); cube.SetNormals(n); cube.SetUVs(0, uv); cube.SetTriangles(tri, 0);
            cube.RecalculateTangents(); cube.RecalculateBounds();
            // make sure the winding faces outward whatever the basis handedness was
            var check = cube.triangles;
            for (int i = 0; i < check.Length; i += 3)
            {
                Vector3 p0 = v[check[i]], p1 = v[check[i + 1]], p2 = v[check[i + 2]];
                if (Vector3.Dot(Vector3.Cross(p1 - p0, p2 - p0), n[check[i]]) < 0) { int t = check[i + 1]; check[i + 1] = check[i + 2]; check[i + 2] = t; }
            }
            cube.triangles = check;
            return cube;
        }

        public static Mesh Quad()
        {
            if (quad) return quad;
            quad = new Mesh { name = "Gate quad" };
            quad.SetVertices(new List<Vector3> { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(0.5f, 0.5f), new Vector3(-0.5f, 0.5f) });
            quad.SetUVs(0, new List<Vector2> { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) });
            quad.SetNormals(new List<Vector3> { Vector3.back, Vector3.back, Vector3.back, Vector3.back });
            quad.SetTriangles(new[] { 0, 2, 1, 0, 3, 2 }, 0);
            quad.RecalculateTangents(); quad.RecalculateBounds();
            return quad;
        }

        /// <summary>An axis-aligned block given by centre and size, textured in world metres.</summary>
        public Transform Box(Transform parent, string name, Vector3 centre, Vector3 size, Material material, int layer, uint light, bool shadows = true)
        {
            var t = Node(parent, name, centre, layer);
            t.localScale = size;
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = Cube();
            var r = t.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.renderingLayerMask = light;
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return t;
        }

        public Transform Panel(Transform parent, string name, Vector3 centre, Quaternion rotation, Vector2 size, Material material, int layer, uint light)
        {
            var t = Node(parent, name, centre, layer);
            t.localRotation = rotation;
            t.localScale = new Vector3(size.x, size.y, 1);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = Quad();
            var r = t.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.renderingLayerMask = light;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return t;
        }

        /// <summary>
        /// Places a scanned prop (or one named part of a modular pack) so that the bottom centre of its bounds sits
        /// at <paramref name="feet"/>. <paramref name="longest"/> rescales it to a known real size when given.
        /// </summary>
        public Transform Prop(Transform parent, string prop, string part, Vector3 feet, Quaternion rotation, int layer, uint light, float longest = 0, bool hang = false)
        {
            var source = catalog.Get<GameObject>("prop/" + prop);
            var holder = Node(parent, part ?? prop, feet, layer);
            holder.localRotation = rotation;
            var instance = Object.Instantiate(source, holder, false).transform;
            // the importer's own rotation stays: on single-mesh props it is what stands the model upright
            instance.localPosition = Vector3.zero; instance.localRotation = source.transform.localRotation;
            var renderers = new List<Renderer>();
            foreach (var r in instance.GetComponentsInChildren<Renderer>(true))
            {
                bool keep = part == null || r.name.EndsWith(part) || r.name.Contains(part);
                if (!keep) { r.gameObject.SetActive(false); continue; }
                renderers.Add(r);
                r.gameObject.layer = layer;
                r.renderingLayerMask = light;
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    string key = "propmat/" + (mats[i] ? mats[i].name : "");
                    mats[i] = catalog.Has(key) ? catalog.Get<Material>(key) : Mat("rust");
                }
                r.sharedMaterials = mats;
            }
            if (renderers.Count == 0) { Debug.LogWarning("BLACK GATE prop part not found: " + prop + "/" + part); return holder; }
            // measure in the holder's space, which is still unrotated relative to the instance
            Bounds b = LocalBounds(holder, renderers);
            if (longest > 0)
            {
                float s = longest / Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
                instance.localScale *= s;
                b = LocalBounds(holder, renderers);
            }
            instance.localPosition -= new Vector3(b.center.x, hang ? b.max.y : b.min.y, b.center.z);
            return holder;
        }

        static Bounds LocalBounds(Transform space, List<Renderer> renderers)
        {
            var b = new Bounds(); bool any = false;
            foreach (var r in renderers)
            {
                var mf = r.GetComponent<MeshFilter>();
                if (!mf || !mf.sharedMesh) continue;
                var local = mf.sharedMesh.bounds;
                Matrix4x4 m = space.worldToLocalMatrix * r.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 p = m.MultiplyPoint3x4(local.center + Vector3.Scale(local.extents, new Vector3((i & 1) * 2 - 1, (i >> 1 & 1) * 2 - 1, (i >> 2 & 1) * 2 - 1)));
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p);
                }
            }
            return b;
        }

        public Light Lamp(Transform parent, string name, Vector3 position, LightType type, Color colour, float intensity, float range, uint lightLayer, bool shadows, float spot = 60, float inner = 20)
        {
            var t = Node(parent, name, position, 0);
            var l = t.gameObject.AddComponent<Light>();
            l.type = type; l.color = colour; l.intensity = intensity; l.range = range;
            l.spotAngle = spot; l.innerSpotAngle = inner;
            l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            l.shadowStrength = 1; l.shadowBias = 0.02f; l.shadowNormalBias = 0.3f; l.shadowNearPlane = 0.05f;
            l.renderingLayerMask = (int)lightLayer;
            var data = t.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalLightData>();
            data.renderingLayers = lightLayer;
            data.shadowRenderingLayers = lightLayer;
            return l;
        }
    }
}
