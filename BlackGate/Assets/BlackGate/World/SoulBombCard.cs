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
