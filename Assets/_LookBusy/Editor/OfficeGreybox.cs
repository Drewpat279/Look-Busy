using UnityEngine;
using static LookBusy.EditorTools.GreyboxKit;

namespace LookBusy.EditorTools
{
    /// <summary>
    /// The greybox office floor from the design doc (Milestone 1): an open cubicle area,
    /// a break room and the boss's office. All sizes are meters. +Z is "north".
    ///
    ///   north wall (z = +12)
    ///   +-----------------+----------------------+-----------------+
    ///   |  BREAK ROOM     |                      |  BOSS OFFICE    |
    ///   |  (water cooler) |      main aisle      |  (phone, desk)  |
    ///   +------ door -----+                      +-- low window ---+   z = +4
    ///   |                                                          |
    ///   |   [pod]      [pod]       [pod]      [pod]   cubicles     |
    ///   |                                                          |
    ///   +----------------------------------------------------------+   z = -12
    ///  x = -18                                                  x = +18
    ///
    /// Cubicle partitions are 1.35 m tall: a standing player (eyes ~1.6 m) can peek over,
    /// a seated one is hidden. That's the core close-call geometry, so tune it here.
    /// </summary>
    public static class OfficeGreybox
    {
        public const float HalfWidth = 18f;
        public const float HalfDepth = 12f;
        public const float WallHeight = 3.2f;
        public const float WallThickness = 0.2f;
        public const float PartitionHeight = 1.35f;
        public const float CubicleSize = 2.6f;

        public static Transform Build()
        {
            Transform office = Group("Office");
            BuildShell(office);
            BuildBossOffice(Group("BossOffice", office));
            BuildBreakRoom(Group("BreakRoom", office));
            BuildCubicles(Group("Cubicles", office));
            return office;
        }

        private static void BuildShell(Transform parent)
        {
            Transform shell = Group("Shell", parent);
            Box("Floor", shell, new Vector3(0f, -0.2f, 0f), new Vector3(HalfWidth * 2f, 0.2f, HalfDepth * 2f), "Floor");
            float w = HalfWidth, d = HalfDepth, t = WallThickness, h = WallHeight;
            Wall("WallNorth", shell, new Vector2(-w, d), new Vector2(w, d), h, t, "Wall");
            Wall("WallSouth", shell, new Vector2(-w, -d), new Vector2(w, -d), h, t, "Wall");
            Wall("WallWest", shell, new Vector2(-w, -d), new Vector2(-w, d), h, t, "Wall");
            Wall("WallEast", shell, new Vector2(w, -d), new Vector2(w, d), h, t, "Wall");
        }

        private static void BuildBossOffice(Transform parent)
        {
            // Room spans x 10..18, z 4..12.
            float h = WallHeight, t = WallThickness;
            // West wall with a door near the south end.
            Wall("BossWallWest", parent, new Vector2(10f, 4f), new Vector2(10f, 12f), h, t, "Boss", new Vector2(0.6f, 1.4f));
            // South wall is a low "window" ledge: the boss can watch the floor from the desk,
            // and employees can see whether the boss is in. Big sightline lever for later.
            Wall("BossWindowLedge", parent, new Vector2(10f, 4f), new Vector2(18f, 4f), 1.0f, t, "Boss");
            Box("BossWindowHeader", parent, new Vector3(14f, 2.6f, 4f), new Vector3(8f, 0.6f, t), "Boss");

            Box("BossDesk", parent, new Vector3(14f, 0f, 9.5f), new Vector3(2.4f, 0.78f, 1.1f), "Boss");
            Box("BossChair", parent, new Vector3(14f, 0f, 10.8f), new Vector3(0.6f, 0.5f, 0.6f), "Dark");
            GameObject phone = Box("BossPhone", parent, new Vector3(14.9f, 0.78f, 9.4f), new Vector3(0.25f, 0.1f, 0.2f), "Dark", collider: false);
            phone.isStatic = false;
            Box("BossMonitor", parent, new Vector3(13.6f, 0.78f, 9.8f), new Vector3(0.6f, 0.4f, 0.05f), "Screen", collider: false);
        }

        private static void BuildBreakRoom(Transform parent)
        {
            // Room spans x -18..-8, z 4..12.
            float h = WallHeight, t = WallThickness;
            Wall("BreakWallEast", parent, new Vector2(-8f, 4f), new Vector2(-8f, 12f), h, t, "Wall", new Vector2(4f, 1.6f));
            Wall("BreakWallSouth", parent, new Vector2(-18f, 4f), new Vector2(-8f, 4f), h, t, "Wall", new Vector2(6.5f, 1.8f));

            Box("Counter", parent, new Vector3(-13f, 0f, 11.4f), new Vector3(6f, 0.95f, 0.8f), "Break");
            Cylinder("WaterCooler", parent, new Vector3(-9.2f, 0f, 10.8f), 0.45f, 1.35f, "Water");
            Box("Table", parent, new Vector3(-13.5f, 0f, 7.5f), new Vector3(2.2f, 0.75f, 1.2f), "Desk");
            Box("Couch", parent, new Vector3(-17.2f, 0f, 8f), new Vector3(1.0f, 0.8f, 3.0f), "Partition");
        }

        private static void BuildCubicles(Transform parent)
        {
            float[] podX = { -12f, -4f, 4f, 12f };
            const float podZ = -5f;
            for (int i = 0; i < podX.Length; i++)
                BuildPod(Group($"Pod{i + 1}", parent), new Vector3(podX[i], 0f, podZ), i + 1);
        }

        /// <summary>
        /// A pod of 4 cubicles (2x2), back to back. The north pair opens to the north (main aisle),
        /// the south pair opens to the south (back aisle).
        /// </summary>
        private static void BuildPod(Transform pod, Vector3 center, int podIndex)
        {
            pod.localPosition = center;
            float s = CubicleSize, ph = PartitionHeight, t = 0.08f;

            // Spine along x through the middle of the pod.
            Wall("Spine", pod, new Vector2(-s, 0f), new Vector2(s, 0f), ph, t, "Partition");
            // Side partitions at x = -s, 0, +s, both halves.
            foreach (float x in new[] { -s, 0f, s })
                Wall($"Side_{x:0}", pod, new Vector2(x, -s), new Vector2(x, s), ph, t, "Partition");

            int n = 0;
            foreach (int side in new[] { 1, -1 }) // +1 = north half, -1 = south half
            {
                foreach (float cx in new[] { -s * 0.5f, s * 0.5f })
                {
                    n++;
                    Transform cube = Group($"Cubicle_{podIndex}_{n}", pod);
                    cube.localPosition = new Vector3(cx, 0f, 0f);
                    // Desk against the spine, facing into the cubicle.
                    float deskZ = side * 0.45f;
                    Box("Desk", cube, new Vector3(0f, 0f, deskZ), new Vector3(1.9f, 0.75f, 0.7f), "Desk");
                    Box("Monitor", cube, new Vector3(0f, 0.75f, side * 0.25f), new Vector3(0.6f, 0.38f, 0.05f), "Screen", collider: false);
                    Box("Keyboard", cube, new Vector3(0f, 0.75f, side * 0.6f), new Vector3(0.45f, 0.03f, 0.15f), "Dark", collider: false);
                    GameObject chair = Box("Chair", cube, new Vector3(0f, 0f, side * 1.45f), new Vector3(0.55f, 0.48f, 0.55f), "Dark");
                    chair.isStatic = false; // becomes a rideable rolling chair in Milestone 1
                    // A marker for where the work task / slacktivity UI will hook in later.
                    GameObject seat = new GameObject("SeatPoint");
                    seat.transform.SetParent(cube, false);
                    seat.transform.localPosition = new Vector3(0f, 0f, side * 1.45f);
                    seat.transform.localRotation = Quaternion.Euler(0f, side > 0 ? 180f : 0f, 0f);
                }
            }
        }

        /// <summary>Six spawn points along the main aisle, facing the cubicles.</summary>
        public static Transform[] BuildSpawnPoints(Transform parent)
        {
            Transform group = Group("SpawnPoints", parent);
            Transform[] points = new Transform[6];
            for (int i = 0; i < points.Length; i++)
            {
                GameObject p = new GameObject($"Spawn_{i + 1}");
                p.transform.SetParent(group, false);
                p.transform.localPosition = new Vector3(-7.5f + i * 3f, 0.1f, 0.5f);
                p.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                points[i] = p.transform;
            }
            return points;
        }
    }
}
