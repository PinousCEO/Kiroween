G = 'BlackGate/Assets/BlackGate/'


def patch(p, pairs):
    s = open(p, encoding='utf-8').read()
    for a, b in pairs:
        assert a in s, (p, a)
        s = s.replace(a, b)
    open(p, 'w', encoding='utf-8').write(s)


# ---- Puppet: one material per imported material name
patch(G + 'World/Puppet.cs', [
    ('        public Material material;\n',
     '        public Material material;\n        readonly List<Material> materials = new List<Material>();\n'),
    ('        public Puppet(GameObject prefab, Transform parent, string name, float targetHeight, Material shared, int layer, uint renderingLayers)',
     '        public Puppet(GameObject prefab, Transform parent, string name, float targetHeight, Material shared, int layer, uint renderingLayers, Dictionary<string, Material> byName = null)'),
    ('            material = new Material(shared) { name = shared.name + " (" + name + ")" };\n',
     '            material = new Material(shared) { name = shared.name + " (" + name + ")" };\n'
     '            materials.Add(material);\n'
     '            var instances = new Dictionary<string, Material>();\n'),
    ('                for (int i = 0; i < mats.Length; i++) mats[i] = material;\n',
     '                for (int i = 0; i < mats.Length; i++)\n'
     '                {\n'
     '                    string imported = mats[i] ? mats[i].name : "";\n'
     '                    if (byName != null && byName.TryGetValue(imported, out var special))\n'
     '                    {\n'
     '                        if (!instances.TryGetValue(imported, out var instance)) { instance = new Material(special) { name = special.name + " (" + name + ")" }; instances[imported] = instance; materials.Add(instance); }\n'
     '                        mats[i] = instance;\n'
     '                    }\n'
     '                    else mats[i] = material;\n'
     '                }\n'),
    ('        public void SetProperty(string name, float value) => material.SetFloat(name, value);\n        public void Dispose() { if (material) UnityEngine.Object.Destroy(material); if (root) UnityEngine.Object.Destroy(root.gameObject); }',
     '        public void SetProperty(string name, float value) { foreach (var m in materials) m.SetFloat(name, value); }\n        public void Dispose() { foreach (var m in materials) if (m) UnityEngine.Object.Destroy(m); if (root) UnityEngine.Object.Destroy(root.gameObject); }'),
])

# ---- materials
patch(G + 'Editor/GateAssets.cs', [
    ('            Add(shared, "submat/Watcher", Subject("Watcher", m => { m.EnableKeyword("_SKIN"); m.SetFloat("_Pallor", 0.72f); m.SetFloat("_Metallic", 0); m.SetFloat("_RoughnessScale", 1.05f); m.SetColor("_BaseColor", new Color(0.86f, 0.86f, 0.86f)); }));',
     '            Add(shared, "submat/Watcher", Subject("Watcher", m => { m.EnableKeyword("_SKIN"); m.SetFloat("_Pallor", 0.62f); m.SetFloat("_Metallic", 0); m.SetFloat("_RoughnessScale", 1.05f); m.SetColor("_BaseColor", new Color(0.66f, 0.66f, 0.66f)); }));\n'
     '            Add(shared, "submat/WatcherHead", Subject("WatcherHead", m => { m.EnableKeyword("_SKIN"); m.SetFloat("_Pallor", 0.5f); m.SetFloat("_Metallic", 0); m.SetFloat("_RoughnessScale", 0.95f); m.SetFloat("_NormalScale", 1.15f); m.SetColor("_BaseColor", new Color(0.74f, 0.74f, 0.74f)); }));\n'
     '            Add(shared, "mat/iron", Mat("flat_iron", m => { m.SetColor("_BaseColor", new Color(0.085f, 0.08f, 0.075f)); m.SetFloat("_Smoothness", 0.5f); m.SetFloat("_Metallic", 0.85f); m.SetFloat("_GateClip", 1); }));'),
    ('m.SetColor("_EmissionColor", new Color(5.5f, 3.2f, 1.1f)); m.SetFloat("_GateClip", 1); }));',
     'm.SetColor("_EmissionColor", new Color(2.0f, 1.15f, 0.4f)); m.SetFloat("_GateClip", 1); }));'),
])

# ---- the actor: head material, restraint collar carrying the two marks
patch(G + 'World/Actors.cs', [
    ('        readonly Transform[] collar = new Transform[2];\n        Vector3 gaze; bool hasGaze;',
     '        readonly Transform[] collar = new Transform[2];\n        readonly Transform ring;\n        readonly Material iron;\n        Vector3 gaze; bool hasGaze;\n        const float RingRadius = 0.078f;'),
    ('            man = new Puppet(kit.catalog.Get<GameObject>("subject/Watcher"), parent, "The Watcher", 1.8f, kit.catalog.Get<Material>("submat/Watcher"), layer, light);',
     '            man = new Puppet(kit.catalog.Get<GameObject>("subject/Watcher"), parent, "The Watcher", 1.8f, kit.catalog.Get<Material>("submat/Watcher"), layer, light,\n'
     '                new Dictionary<string, Material> { { "WatcherHead", kit.catalog.Get<Material>("submat/WatcherHead") } });\n'
     '            // the restraint collar: it carries the two marks, and it is where the scanned head meets the body\n'
     '            iron = kit.Own(new Material(kit.Mat("iron")));\n'
     '            ring = Kit.Node(man.root, "Restraint collar", Vector3.zero, layer);\n'
     '            const int segments = 26;\n'
     '            for (int k = 0; k < segments; k++)\n'
     '            {\n'
     '                float a = k * Mathf.PI * 2 / segments;\n'
     '                var seg = kit.Box(ring, "Band", new Vector3(Mathf.Sin(a) * RingRadius, 0, Mathf.Cos(a) * RingRadius), new Vector3(RingRadius * 2 * Mathf.PI / segments * 1.12f, 0.05f, 0.011f), iron, layer, light);\n'
     '                seg.localRotation = Quaternion.Euler(0, a * Mathf.Rad2Deg, 0);\n'
     '            }\n'
     '            for (int s = -1; s <= 1; s += 2)\n'
     '            {\n'
     '                kit.Box(ring, "Hinge", new Vector3(0, 0, -RingRadius - 0.006f) + Vector3.right * s * 0.012f, new Vector3(0.012f, 0.062f, 0.014f), iron, layer, light);\n'
     '                kit.Box(ring, "Lock", new Vector3(s * 0.02f, -0.004f, RingRadius + 0.008f), new Vector3(0.022f, 0.04f, 0.016f), iron, layer, light);\n'
     '            }'),
    ('                collar[i] = Kit.Node(man.root, i == 0 ? "HOOK" : "EYE", Vector3.zero, layer);',
     '                collar[i] = Kit.Node(ring, i == 0 ? "HOOK" : "EYE", new Vector3((i == 0 ? -1 : 1) * (RingRadius + 0.0075f), 0, 0), layer);'),
    ('''            for (int i = 0; i < 2; i++)
            {
                collar[i].gameObject.SetActive(place == Place.Prison && !crossing);
                // on the neck below each ear, facing sideways
                collar[i].position = man.Head.position + frame * new Vector3((i == 0 ? -1 : 1) * 0.066f, -0.035f, -0.012f);
                collar[i].rotation = frame * Quaternion.Euler(0, 0, 0);
            }''',
     '''            // the collar sits where neck meets skull and follows the neck, not the turning head
            Quaternion neckFrame = Quaternion.Slerp(frame, man.HeadFrame, 0.35f);
            ring.position = man.Head.position + neckFrame * new Vector3(0, 0.004f, 0.006f);
            ring.rotation = neckFrame * Quaternion.Euler(-8, 0, 0);
            iron.SetFloat("_GateClip", crossing ? 1 : 0);
            for (int i = 0; i < 2; i++) collar[i].gameObject.SetActive(place == Place.Prison && !crossing);'''),
])
patch(G + 'World/Puppet.cs', [
    ('        public Quaternion ChestFrame =>', '        public Quaternion HeadFrame => head.rotation * Quaternion.Inverse(restInRoot[head]);\n        public Quaternion ChestFrame =>'),
])

# ---- the ward: light him from the front of the tube, not straight down
patch(G + 'World/Cells.cs', [
    ('new Color(0.72f, 0.95f, 0.88f), 26f, 108f', 'new Color(0.72f, 0.95f, 0.88f), 15f, 112f'),
    ('var fixture = kit.Prop(room, "caged_hanging_light", null, new Vector3(0, C - 0.02f, 1.75f)', 'var fixture = kit.Prop(room, "caged_hanging_light", null, new Vector3(0, C - 0.02f, 1.35f)'),
    ('Vector3 tube = new Vector3(0, C - 0.72f, 1.75f);', 'Vector3 tube = new Vector3(0, C - 0.72f, 1.35f);'),
    ('new Color(0.56f, 0.72f, 0.78f), 2.4f, 3.2f, R, false, 125, 50);', 'new Color(0.56f, 0.72f, 0.78f), 3.4f, 3.4f, R, false, 125, 50);'),
])
print('ok')
