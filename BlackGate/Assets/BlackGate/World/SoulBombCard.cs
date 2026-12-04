using UnityEngine;
using UnityEngine.Rendering;

namespace BlackGate
{
    // A raised enamel specimen on the MR draft card uses the actual throwable
    // shape. The live title and price stay in sync with the gameplay catalogue.
    sealed class SoulBombCard
    {
        readonly Transform root;
        readonly Mesh model;

        public SoulBombCard(Kit kit, Transform slot)
        {
            root = Kit.Node(slot, "Soul bomb card relief", Vector3.zero, Realm.RoomLayer);
            model = SoulBombs.MakeRelic();
            var enamel = kit.Own(new Material(kit.Shader("BlackGate/SpectralBone")));
            enamel.SetFloat("_Enamel", 1);
            for (int i = -1; i <= 1; i++)
            {
                var orb = RogueStage.MeshPart(root, "Enamel charge", Realm.RoomLayer, model, enamel).transform;
                float r = i == 0 ? .169f : .10f;
                // The relief projects only from the face. Perspective and the
                // selectable back plate retain the card's original silhouette.
                orb.localPosition = new Vector3(i * .255f, i == 0 ? .286f : .207f, -.012f);
                orb.localRotation = Quaternion.Euler(-9, i * 32f, -i * 16f);
                orb.localScale = new Vector3(r, r, r * .31f);
            }

            var stock = kit.Own(new Material(kit.Shader("BlackGate/Screen")));
            stock.mainTexture = Texture2D.whiteTexture;
            stock.SetColor("_Color", new Color(.85f, .77f, .63f));
            kit.Panel(root, "Ivory inscription", new Vector3(0, -.246f, -.0035f),
                Quaternion.identity, new Vector2(.916f, .64f), stock, Realm.RoomLayer, Realm.RoomLight);

            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var ink = new Color32(53, 35, 58, 255);
            Label("CONJURATION", .585f, .72f, .079f, new Color32(236, 211, 162, 255), font, false);
            Label(RogueRun.CardName((int)RogueAugment.Echo), -.046f, .827f, .128f, ink, font, true);
            Label("Pinch a bomb.\nAim, then release.", -.261f, .815f, .217f, ink, font, false);
            Label(RogueRun.Cost(SpellKind.Echo) + " MP / THROW", -.485f, .67f, .068f, ink, font, true);
        }

        void Label(string value, float y, float width, float height, Color tint, Font font, bool bold)
        {
            var t = Kit.Node(root, "Inscription", new Vector3(0, y, -.0065f), Realm.RoomLayer);
            var label = t.gameObject.AddComponent<TextMesh>();
            label.font = font;
            label.fontSize = 72;
            label.characterSize = .014f;
            label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            label.anchor = TextAnchor.MiddleCenter;
            label.alignment = TextAlignment.Center;
            label.lineSpacing = .95f;
            label.color = tint;
            label.text = value;
            var renderer = t.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = font.material;
            renderer.renderingLayerMask = Realm.RoomLight;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            Vector3 extent = renderer.localBounds.size;
            if (extent.x > .0001f && extent.y > .0001f)
                t.localScale = Vector3.one * Mathf.Min(width / extent.x, height / extent.y);
        }

        public void Show(Transform slot)
        {
            if (slot && root.parent != slot) root.SetParent(slot, false);
            bool visible = slot != null;
            if (root.gameObject.activeSelf != visible) root.gameObject.SetActive(visible);
        }

        public void Dispose() => Object.Destroy(model);
    }
}
