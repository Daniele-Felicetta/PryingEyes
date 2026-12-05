using PryingEyes.Proc;
using UnityEngine;

namespace PryingEyes.Deserto
{
    static class DesertTowerTraversal
    {
        /// <summary>The balcony: five boxes that hold up and stop whoever climbs onto it. With the tower's style they are only colliders and FloorBuilder.Tower.cs draws the stone inside them;
        /// without it (the wall census, which builds the outside as it was before) they are the plain cubes.</summary>
        public static void Balcony(Transform floor, Room room, FacadeStyle stone = null)
        {
            if (stone == null) ShrineKit.Mats();
            var at = new GameObject("Tower balcony").transform;
            at.SetParent(floor, false);
            at.localPosition = new Vector3(room.x1 * 0.1f + FloorBuilder.TH - 0.04f, 0f, PlanGen.TowerBalconyCenter(room) * 0.1f);
            Box("Stone landing", new Vector3(0.85f, -0.13f, 0f), new Vector3(1.78f, 0.26f, 2.42f), false);
            Box("Outer parapet", new Vector3(1.65f, 0.45f, 0f), new Vector3(0.20f, 0.90f, 2.38f), true);
            Box("Coping", new Vector3(1.65f, 0.94f, 0f), new Vector3(0.27f, 0.10f, 2.48f), false);
            for (int i = -1; i <= 1; i += 2)
                Box("Stone corbel", new Vector3(0.35f, -0.43f, i * 0.78f), new Vector3(0.80f, 0.38f, 0.27f), true);
            if (stone != null) FloorBuilder.TowerBalconyDress(at, stone);

            void Box(string name, Vector3 center, Vector3 size, bool dark)
            {
                var part = stone == null ? GameObject.CreatePrimitive(PrimitiveType.Cube) : new GameObject();
                part.name = name;
                part.transform.SetParent(at, false);
                part.transform.localPosition = center;
                part.transform.localScale = size;
                if (stone == null) part.GetComponent<MeshRenderer>().sharedMaterial = dark ? ShrineKit.StoneDark : ShrineKit.Stone;
                else part.AddComponent<BoxCollider>();
            }
        }
    }
}
