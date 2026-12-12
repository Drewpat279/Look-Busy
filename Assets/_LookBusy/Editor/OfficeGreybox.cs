using LookBusy.Game;
using UnityEngine;
using static LookBusy.EditorTools.GreyboxKit;

namespace LookBusy.EditorTools
{
    /// <summary>
    /// Greybox office floor, laid out for sneaking: halls, separate rooms, tall cubicles and
    /// loops, so the boss can circle around and jump out, and slackers have more than one way out.
    /// All sizes are meters. +Z is north. 44 m x 32 m.
    ///
    ///  z=16 +-----------+------+-----------+------+-----------+
    ///       |           | COPY | CONFERENCE| REST |           |
    ///       |  BREAK    |      |   ROOM    | ROOM |   BOSS    |
    ///  z=9  |  ROOM     +--d---+----d--d---+--d---+  OFFICE   |
    ///       |           d      NORTH HALL         d           |
    ///  z=6  +----d------+--d---+       +---d------+-window-d--+
    ///       |                  |       |                      |
    ///       |   WEST BAY       d CENTRAL d     EAST BAY       |
    ///       |   (cubicles,     |  HALL |      (cubicles,      |
    ///       |    supply        d       d       IT closet)     |
    ///       |    closet)       |       |                      |
    ///  z=-12|                  +       +                      |
    ///       |              south cross aisle                  |
    ///  z=-16+-------------------------------------------------+
    ///     x=-22              x=-2     x=2                   x=22
    ///   (d = doorway)
    ///
    /// Loops: north hall -> central hall -> south aisle -> either bay -> back up to the north hall.
    /// The boss has a private side door from the office straight into the east bay.
    /// Cubicle partitions are 1.75 m: taller than eye height (1.6 m), so nobody sees over them.
    /// You have to come around the corner, which is where the close calls happen.
    /// </summary>
    public static class OfficeGreybox
    {
        public const float HalfWidth = 22f;
        public const float HalfDepth = 16f;
        public const float WallHeight = 3.2f;
        public const float WallThickness = 0.2f;
        public const float PartitionHeight = 1.75f;
        public const float CubicleSize = 2.6f;
        private const float Door = 1.6f; // doorway width

        public static Transform Build()
        {
            Transform office = Group("Office");
            BuildShell(Group("Shell", office));
            BuildNorthRooms(Group("NorthRooms", office));
            BuildBossOffice(Group("BossOffice", office));
            BuildCentralHall(Group("CentralHall", office));
            BuildWestBay(Group("WestBay", office));
            BuildEastBay(Group("EastBay", office));
            BuildSouthStrip(Group("SouthStrip", office));
            BuildFrontEntrance(Group("FrontEntrance", office));
            return office;
        }

        // ------------------------------------------------------------------ shell

        private static void BuildShell(Transform p)
        {
            float w = HalfWidth, d = HalfDepth, t = WallThickness, h = WallHeight;
            Box("Floor", p, new Vector3(0f, -0.2f, 0f), new Vector3(w * 2f, 0.2f, d * 2f), "Floor");
            // Hall floors, slightly raised strips in a different color so halls read as halls.
            Box("NorthHallFloor", p, new Vector3(0f, -0.01f, 7.5f), new Vector3(20f, 0.02f, 3f), "Hall", collider: false);
            Box("CentralHallFloor", p, new Vector3(0f, -0.01f, -3f), new Vector3(4f, 0.02f, 18f), "Hall", collider: false);
            Box("LobbyFloor", p, new Vector3(0f, -0.01f, -14f), new Vector3(8f, 0.02f, 4f), "Hall", collider: false);
            Box("BackCorridorFloorW", p, new Vector3(-13f, -0.01f, -15f), new Vector3(18f, 0.02f, 2f), "Hall", collider: false);
            Box("BackCorridorFloorE", p, new Vector3(13f, -0.01f, -15f), new Vector3(18f, 0.02f, 2f), "Hall", collider: false);

            Wall("WallNorth", p, new Vector2(-w, d), new Vector2(w, d), h, t, "Wall");
            // Front door gap in the middle of the south wall (x -1.2..1.2), lined up with the central hall.
            Wall("WallSouth", p, new Vector2(-w, -d), new Vector2(w, -d), h, t, "Wall", new Vector2(w - 1.2f, 2.4f));
            Wall("WallWest", p, new Vector2(-w, -d), new Vector2(-w, d), h, t, "Wall");
            Wall("WallEast", p, new Vector2(w, -d), new Vector2(w, d), h, t, "Wall");

            // The long wall between the north strip and the cubicle bays (z = 6), x -22..10.
            // Doors: break room -> west bay, north hall -> west bay, north hall -> central hall, north hall -> east bay.
            Wall("WallZ6", p, new Vector2(-w, 6f), new Vector2(10f, 6f), h, t, "Wall",
                new Vector2(5f, Door),      // x -17: break room <-> west bay
                new Vector2(13.5f, Door),   // x -8.5: north hall <-> west bay
                new Vector2(20f, 4f),       // x -2..2: north hall <-> central hall (wide)
                new Vector2(27.5f, Door));  // x 5.5: north hall <-> east bay
        }

        // ------------------------------------------------------------------ north strip

        private static void BuildNorthRooms(Transform p)
        {
            float h = WallHeight, t = WallThickness;

            // Break room x -22..-10, z 6..16. Doors to the north hall and to the west bay (in WallZ6).
            Transform br = Group("BreakRoom", p);
            Wall("BreakWallEast", br, new Vector2(-10f, 6f), new Vector2(-10f, 16f), h, t, "Wall", new Vector2(1f, Door));
            Box("Counter", br, new Vector3(-16f, 0f, 15.4f), new Vector3(7f, 0.95f, 0.8f), "Break");
            Box("Fridge", br, new Vector3(-21.4f, 0f, 14.8f), new Vector3(0.9f, 1.9f, 0.9f), "Wall");
            Cylinder("WaterCooler", br, new Vector3(-11f, 0f, 14.8f), 0.45f, 1.35f, "Water");
            Box("Table", br, new Vector3(-16f, 0f, 10.5f), new Vector3(2.4f, 0.75f, 1.2f), "Desk");
            Box("Couch", br, new Vector3(-21.3f, 0f, 9f), new Vector3(1.0f, 0.8f, 3.2f), "Partition");
            Box("VendingMachine", br, new Vector3(-10.7f, 0f, 9.5f), new Vector3(0.9f, 1.9f, 0.9f), "Break");

            // Rooms along the north hall, z 9..16, x -10..10: copy room, conference room, restroom.
            Wall("NorthRoomsFront", p, new Vector2(-10f, 9f), new Vector2(10f, 9f), h, t, "Wall",
                new Vector2(2f, Door),    // copy room door (x -8)
                new Vector2(7f, Door),    // conference door west (x -3)
                new Vector2(11.4f, Door), // conference door east (x 1.4)
                new Vector2(16.5f, Door)); // restroom door (x 6.5)
            Wall("CopyConfWall", p, new Vector2(-5f, 9f), new Vector2(-5f, 16f), h, t, "Wall");
            Wall("ConfRestWall", p, new Vector2(5f, 9f), new Vector2(5f, 16f), h, t, "Wall");

            Transform copy = Group("CopyRoom", p);
            Box("Copier", copy, new Vector3(-7.5f, 0f, 14.9f), new Vector3(1.4f, 1.1f, 0.9f), "Cabinet");
            Box("PaperShelf", copy, new Vector3(-9.6f, 0f, 12.5f), new Vector3(0.5f, 1.8f, 3f), "Cabinet");

            Transform conf = Group("ConferenceRoom", p);
            Box("ConferenceTable", conf, new Vector3(0f, 0f, 12.8f), new Vector3(5f, 0.75f, 1.8f), "Boss");
            for (int i = 0; i < 4; i++)
            {
                float x = -1.8f + i * 1.2f;
                Box($"ConfChairN{i}", conf, new Vector3(x, 0f, 14.3f), new Vector3(0.5f, 0.48f, 0.5f), "Dark").isStatic = false;
                Box($"ConfChairS{i}", conf, new Vector3(x, 0f, 11.3f), new Vector3(0.5f, 0.48f, 0.5f), "Dark").isStatic = false;
            }
            Box("Whiteboard", conf, new Vector3(0f, 0.9f, 15.85f), new Vector3(3f, 1.2f, 0.05f), "Wall", collider: false);

            Transform rest = Group("Restroom", p);
            // Two stalls: places to hide (and, later, where the boss changes pants).
            Wall("StallDivider", rest, new Vector2(7.5f, 13f), new Vector2(7.5f, 16f), 2.0f, 0.08f, "Cabinet");
            Wall("StallFront", rest, new Vector2(5f, 13f), new Vector2(10f, 13f), 2.0f, 0.08f, "Cabinet",
                new Vector2(0.6f, 0.9f), new Vector2(3.1f, 0.9f));
            Box("Sinks", rest, new Vector3(9.6f, 0f, 11f), new Vector3(0.6f, 0.9f, 2.4f), "Wall");
        }

        private static void BuildBossOffice(Transform p)
        {
            // x 10..22, z 6..16. Main door from the north hall, plus a private side door into the east bay.
            float h = WallHeight, t = WallThickness;
            Wall("BossWallWest", p, new Vector2(10f, 6f), new Vector2(10f, 16f), h, t, "Boss", new Vector2(1f, Door));
            // South side (z = 6): solid at the ends, a low window in the middle, side door at the east end.
            Wall("BossSouthWest", p, new Vector2(10f, 6f), new Vector2(13f, 6f), h, t, "Boss");
            // Open window (no glass yet): the boss can watch the east bay, and anyone desperate can vault it.
            Wall("BossWindowLedge", p, new Vector2(13f, 6f), new Vector2(18f, 6f), 1.0f, t, "Boss");
            Box("BossWindowHeader", p, new Vector3(15.5f, 2.4f, 6f), new Vector3(5f, h - 2.4f, t), "Boss");
            Wall("BossSouthEast", p, new Vector2(18f, 6f), new Vector2(22f, 6f), h, t, "Boss", new Vector2(1.2f, Door));

            Box("BossDesk", p, new Vector3(16f, 0f, 11.5f), new Vector3(2.6f, 0.78f, 1.1f), "Boss");
            Box("BossChair", p, new Vector3(16f, 0f, 12.9f), new Vector3(0.6f, 0.5f, 0.6f), "Dark").isStatic = false;
            Box("BossPhone", p, new Vector3(17f, 0.78f, 11.4f), new Vector3(0.25f, 0.1f, 0.2f), "Dark", collider: false).isStatic = false;
            Box("BossMonitor", p, new Vector3(15.5f, 0.78f, 11.8f), new Vector3(0.6f, 0.4f, 0.05f), "Screen", collider: false);
            Box("BossBookshelf", p, new Vector3(21.5f, 0f, 11f), new Vector3(0.6f, 2.2f, 4f), "Boss");
            Cylinder("BossPlant", p, new Vector3(11f, 0f, 15f), 0.6f, 1.4f, "Plant");

            // Where the boss starts each round: in front of the desk, facing the door to the east bay.
            GameObject bossSpawn = new GameObject("BossSpawn");
            bossSpawn.transform.SetParent(p, false);
            bossSpawn.transform.localPosition = new Vector3(16f, 0.1f, 9f);
            bossSpawn.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        }

        private static void BuildCentralHall(Transform p)
        {
            // Walls at x = -2 and x = +2 from z = 6 down to z = -12, with staggered doorways into
            // each bay so the boss can pop out of one side while you watch the other.
            float h = WallHeight, t = WallThickness;
            // Along the wall from z = -12 (0) to z = 6 (18).
            Wall("HallWallWest", p, new Vector2(-2f, -12f), new Vector2(-2f, 6f), h, t, "Wall",
                new Vector2(2.5f, Door),   // z -9.5
                new Vector2(11f, Door));   // z -1
            Wall("HallWallEast", p, new Vector2(2f, -12f), new Vector2(2f, 6f), h, t, "Wall",
                new Vector2(6f, Door),     // z -6
                new Vector2(14f, Door));   // z 2
        }

        // ------------------------------------------------------------------ bays

        private static void BuildWestBay(Transform p)
        {
            // x -22..-2, z -12..6 (plus the south aisle below). Three pods, one turned sideways,
            // plus columns, so there's no single spot that sees the whole bay.
            BuildPod(Group("PodW1", p), new Vector3(-14.5f, 0f, -8.5f), 0f, "W1");
            BuildPod(Group("PodW2", p), new Vector3(-7f, 0f, -8.5f), 0f, "W2");
            BuildPod(Group("PodW3", p), new Vector3(-11f, 0f, 1f), 90f, "W3");
            Column(p, -19.5f, -4f);
            Column(p, -12f, -3.5f);
            Column(p, -5f, -3.5f);

            // Supply closet with two doors: a place to hide or to get trapped in.
            Transform closet = Group("SupplyCloset", p);
            float h = WallHeight, t = WallThickness;
            Wall("ClosetEast", closet, new Vector2(-17.5f, -1f), new Vector2(-17.5f, 6f), h, t, "Wall", new Vector2(2.5f, Door));
            Wall("ClosetSouth", closet, new Vector2(-22f, -1f), new Vector2(-17.5f, -1f), h, t, "Wall", new Vector2(1.5f, Door));
            Box("Shelves", closet, new Vector3(-21.5f, 0f, 3.5f), new Vector3(0.6f, 2f, 3.5f), "Cabinet");
            Box("Boxes", closet, new Vector3(-19f, 0f, 5.3f), new Vector3(1.2f, 0.9f, 0.8f), "Desk", isStatic: false);

            CabinetRow(p, new Vector3(-21.3f, 0f, -10f), 3, alongX: false);
            Cylinder("PlantW1", p, new Vector3(-3f, 0f, -11.3f), 0.6f, 1.4f, "Plant");
            Cylinder("PlantW2", p, new Vector3(-6f, 0f, 5.2f), 0.6f, 1.4f, "Plant");
        }

        private static void BuildEastBay(Transform p)
        {
            // x 2..22, z -12..6. The boss's window looks over the northeast part of this bay,
            // so the far pods (E1) are the "safe-ish" ones and the near ones are risky.
            BuildPod(Group("PodE1", p), new Vector3(7f, 0f, -8.5f), 0f, "E1");
            BuildPod(Group("PodE2", p), new Vector3(15f, 0f, -2.5f), 0f, "E2");
            BuildPod(Group("PodE3", p), new Vector3(7.5f, 0f, 1.8f), 90f, "E3");
            Column(p, 5f, -3f);
            Column(p, 11f, -8f);

            // IT closet in the southeast corner, two doors.
            Transform it = Group("ITCloset", p);
            float h = WallHeight, t = WallThickness;
            Wall("ITNorth", it, new Vector2(16.5f, -7f), new Vector2(22f, -7f), h, t, "Wall", new Vector2(3.5f, Door));
            // Door in the south wall leads into the janitor closet: a secret-ish route to the back corridor.
            Wall("ITSouth", it, new Vector2(16.5f, -12f), new Vector2(22f, -12f), h, t, "Wall", new Vector2(1.5f, Door));
            Wall("ITWest", it, new Vector2(16.5f, -12f), new Vector2(16.5f, -7f), h, t, "Wall", new Vector2(0.6f, Door));
            Box("ServerRackA", it, new Vector3(21.4f, 0f, -9f), new Vector3(0.8f, 2f, 1.2f), "Dark");
            Box("ServerRackB", it, new Vector3(21.4f, 0f, -11f), new Vector3(0.8f, 2f, 1.2f), "Dark");

            CabinetRow(p, new Vector3(19.5f, 0f, 1.5f), 3, alongX: false);
            CabinetRow(p, new Vector3(13f, 0f, -11.3f), 3, alongX: true);
            Cylinder("PlantE1", p, new Vector3(3f, 0f, -11.3f), 0.6f, 1.4f, "Plant");
            Cylinder("PlantE2", p, new Vector3(21.2f, 0f, -5f), 0.6f, 1.4f, "Plant");
        }

        /// <summary>A structural column: full-height cover that breaks long sightlines.</summary>
        private static void Column(Transform parent, float x, float z)
        {
            Box($"Column_{x:0}_{z:0}", parent, new Vector3(x, 0f, z), new Vector3(0.7f, WallHeight, 0.7f), "Wall");
        }

        private static void CabinetRow(Transform parent, Vector3 start, int count, bool alongX)
        {
            Vector3 step = alongX ? new Vector3(0.9f, 0f, 0f) : new Vector3(0f, 0f, 0.9f);
            Vector3 size = alongX ? new Vector3(0.85f, 1.35f, 0.65f) : new Vector3(0.65f, 1.35f, 0.85f);
            for (int i = 0; i < count; i++)
                Box($"Cabinet_{start.x:0}_{start.z:0}_{i}", parent, start + step * i, size, "Cabinet");
        }

        /// <summary>
        /// A pod of 4 cubicles (2x2), back to back, with 1.75 m partitions. With yaw 0 the north pair
        /// opens north and the south pair opens south. yaw 90 turns it so they open east/west.
        /// </summary>
        private static void BuildPod(Transform pod, Vector3 center, float yaw, string id)
        {
            pod.localPosition = center;
            pod.localRotation = Quaternion.Euler(0f, yaw, 0f);
            float s = CubicleSize, ph = PartitionHeight, t = 0.08f;

            Wall("Spine", pod, new Vector2(-s, 0f), new Vector2(s, 0f), ph, t, "Partition");
            foreach (float x in new[] { -s, 0f, s })
                Wall($"Side_{x:0}", pod, new Vector2(x, -s), new Vector2(x, s), ph, t, "Partition");

            int n = 0;
            foreach (int side in new[] { 1, -1 })
            {
                foreach (float cx in new[] { -s * 0.5f, s * 0.5f })
                {
                    n++;
                    Transform cube = Group($"Cubicle_{id}_{n}", pod);
                    cube.localPosition = new Vector3(cx, 0f, 0f);
                    Box("Desk", cube, new Vector3(0f, 0f, side * 0.45f), new Vector3(1.9f, 0.75f, 0.7f), "Desk");
                    GameObject monitor = Box("Monitor", cube, new Vector3(0f, 0.75f, side * 0.25f), new Vector3(0.6f, 0.38f, 0.05f), "Screen", collider: false);
                    Box("Keyboard", cube, new Vector3(0f, 0.75f, side * 0.6f), new Vector3(0.45f, 0.03f, 0.15f), "Dark", collider: false);
                    Box("Chair", cube, new Vector3(0f, 0f, side * 1.45f), new Vector3(0.55f, 0.48f, 0.55f), "Dark").isStatic = false;
                    GameObject seat = new GameObject("SeatPoint");
                    seat.transform.SetParent(cube, false);
                    seat.transform.localPosition = new Vector3(0f, 0f, side * 1.45f);
                    seat.transform.localRotation = Quaternion.Euler(0f, side > 0 ? 180f : 0f, 0f);
                    // Look at the desk or chair and press E to sit. The monitor shows what you're doing.
                    cube.gameObject.AddComponent<DeskStation>().Configure(seat.transform, monitor.GetComponent<Renderer>());
                }
            }
        }

        /// <summary>
        /// The south strip (z -16..-12): a small lobby at the front door, with narrow back corridors
        /// running west and east behind a row of little rooms. The rooms have doors on two sides and
        /// the doors are staggered, so they work as sneaky connectors between the bays and the corridors
        /// without giving anyone a straight line of sight.
        ///
        ///   bay                 bay        |hall|        bay                    IT closet
        ///  ----d---------------------d-----+    +---------------d------------+---d---+
        ///  | STORAGE  d  MAIL  |   NOOK    | LOBBY  |  NOOK  d   ARCHIVE    | JANITOR|
        ///  +----------+--d-----+------d----d        d---d----+------d-------+----d---+
        ///  |         west back corridor    |  door  |      east back corridor         |
        ///  +-------------------------------+--[ ]---+---------------------------------+
        /// </summary>
        private static void BuildSouthStrip(Transform p)
        {
            float h = WallHeight, t = WallThickness;

            // West side
            Wall("BaySouthW", p, new Vector2(-22f, -12f), new Vector2(-2f, -12f), h, t, "Wall",
                new Vector2(2f, Door),      // x -20: bay -> storage
                new Vector2(10.6f, Door));  // x -11.4: bay aisle -> nook
            Wall("CorridorWallW", p, new Vector2(-22f, -14f), new Vector2(-4f, -14f), h, t, "Wall",
                new Vector2(7f, Door),      // x -15: mail room -> corridor
                new Vector2(15f, Door));    // x -7: nook -> corridor
            Wall("StorageMailWall", p, new Vector2(-16f, -14f), new Vector2(-16f, -12f), h, t, "Wall", new Vector2(0.2f, Door));
            Wall("MailNookWall", p, new Vector2(-12f, -14f), new Vector2(-12f, -12f), h, t, "Wall");
            Wall("LobbyWallW", p, new Vector2(-4f, -16f), new Vector2(-4f, -12f), h, t, "Wall", new Vector2(0.2f, Door));
            Box("StorageBoxes", p, new Vector3(-21.3f, 0f, -13f), new Vector3(0.9f, 1.6f, 1.6f), "Desk");
            Box("MailSlots", p, new Vector3(-14f, 0f, -12.4f), new Vector3(2.4f, 1.8f, 0.5f), "Cabinet");

            // East side
            Wall("BaySouthE", p, new Vector2(2f, -12f), new Vector2(16.5f, -12f), h, t, "Wall",
                new Vector2(8f, Door));     // x 10: bay aisle -> archive
            Wall("CorridorWallE", p, new Vector2(4f, -14f), new Vector2(22f, -14f), h, t, "Wall",
                new Vector2(1.5f, Door),    // x 5.5: nook -> corridor
                new Vector2(9f, Door),      // x 13: archive -> corridor
                new Vector2(15f, Door));    // x 19: janitor -> corridor
            Wall("NookArchiveWall", p, new Vector2(9f, -14f), new Vector2(9f, -12f), h, t, "Wall", new Vector2(0.2f, Door));
            Wall("ArchiveJanitorWall", p, new Vector2(16f, -14f), new Vector2(16f, -12f), h, t, "Wall");
            Wall("LobbyWallE", p, new Vector2(4f, -16f), new Vector2(4f, -12f), h, t, "Wall", new Vector2(0.2f, Door));
            Box("ArchiveShelfA", p, new Vector3(14.3f, 0f, -12.4f), new Vector3(3f, 2f, 0.5f), "Cabinet");
            Box("JanitorCart", p, new Vector3(21f, 0f, -13.2f), new Vector3(0.8f, 0.9f, 1.2f), "Water", isStatic: false);
            Box("NookCopier", p, new Vector3(7.5f, 0f, -12.5f), new Vector3(1.2f, 1.1f, 0.7f), "Cabinet");

            // Lobby: reception desk off to the side, so the launch path from the hall to the door stays clear.
            Box("ReceptionDesk", p, new Vector3(-2.8f, 0f, -13.2f), new Vector3(1.4f, 1.05f, 1.6f), "Boss");
            Box("WaitingChairA", p, new Vector3(3.3f, 0f, -13.2f), new Vector3(0.6f, 0.45f, 0.6f), "Partition").isStatic = false;
            Box("WaitingChairB", p, new Vector3(3.3f, 0f, -14.1f), new Vector3(0.6f, 0.45f, 0.6f), "Partition").isStatic = false;
        }

        /// <summary>
        /// The front door. It never opens for normal players. When an employee gets fired
        /// (third strike, Milestone 1) the door bursts open and they're launched through it as a
        /// ragdoll onto the sidewalk, where they spend the rest of the round as a fired player.
        /// The firing code looks these objects up by name: FrontDoor/LeftPanel, FrontDoor/RightPanel,
        /// FiredLaunchPoint, FiredLandingZone.
        /// </summary>
        private static void BuildFrontEntrance(Transform p)
        {
            float d = HalfDepth;

            // Door: two panels hinged at the outer edges so they can swing outward later.
            Transform door = Group("FrontDoor", p);
            door.localPosition = new Vector3(0f, 0f, -d);
            foreach (int side in new[] { -1, 1 })
            {
                Transform hinge = Group(side < 0 ? "LeftPanel" : "RightPanel", door);
                hinge.localPosition = new Vector3(side * 1.2f, 0f, 0f);
                GameObject panel = Box("Panel", hinge, new Vector3(-side * 0.6f, 0f, 0f), new Vector3(1.18f, DoorHeight - 0.02f, 0.1f), "Dark", isStatic: false);
                Box("Handle", hinge, new Vector3(-side * 1.05f, 1.0f, 0.08f), new Vector3(0.05f, 0.3f, 0.05f), "Cabinet", collider: false, isStatic: false);
                panel.name = "Panel";
            }
            Box("ExitSign", p, new Vector3(0f, 2.5f, -d + 0.15f), new Vector3(0.8f, 0.25f, 0.08f), "Plant", collider: false);
            Box("WelcomeMat", p, new Vector3(0f, -0.005f, -d + 1.2f), new Vector3(2.2f, 0.02f, 1.2f), "Boss", collider: false);

            // Where a fired employee starts their launch (just inside, facing out), and where they land.
            GameObject launch = new GameObject("FiredLaunchPoint");
            launch.transform.SetParent(p, false);
            launch.transform.localPosition = new Vector3(0f, 1.0f, -d + 2.5f);
            launch.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            GameObject landing = new GameObject("FiredLandingZone");
            landing.transform.SetParent(p, false);
            landing.transform.localPosition = new Vector3(0f, 0f, -d - 6f);

            // Outside: sidewalk and a strip of lawn, fenced in by invisible walls so ragdolls stay in the map.
            Box("Sidewalk", p, new Vector3(0f, -0.2f, -d - 2.5f), new Vector3(20f, 0.2f, 5f), "Cabinet");
            Box("Lawn", p, new Vector3(0f, -0.25f, -d - 8f), new Vector3(20f, 0.2f, 6f), "Plant");
            Box("Curb", p, new Vector3(0f, -0.05f, -d - 5.1f), new Vector3(20f, 0.15f, 0.2f), "Wall");
            InvisibleWall(p, new Vector3(0f, 0f, -d - 11f), new Vector3(20f, 6f, 0.2f));
            InvisibleWall(p, new Vector3(-10f, 0f, -d - 5.5f), new Vector3(0.2f, 6f, 11f));
            InvisibleWall(p, new Vector3(10f, 0f, -d - 5.5f), new Vector3(0.2f, 6f, 11f));
            Cylinder("Tree", p, new Vector3(-6f, 0f, -d - 8f), 0.4f, 2.5f, "Desk");
            Box("TreeTop", p, new Vector3(-6f, 2.3f, -d - 8f), new Vector3(2f, 1.8f, 2f), "Plant", collider: false);
            Box("Bench", p, new Vector3(5f, 0f, -d - 3.5f), new Vector3(2f, 0.45f, 0.6f), "Desk");
        }

        private static void InvisibleWall(Transform parent, Vector3 bottomCenter, Vector3 size)
        {
            GameObject go = Box("InvisibleWall", parent, bottomCenter, size, "Wall");
            Object.DestroyImmediate(go.GetComponent<MeshRenderer>());
            Object.DestroyImmediate(go.GetComponent<MeshFilter>());
        }

        /// <summary>Six spawn points along the north hall, facing south toward the bays.</summary>
        public static Transform[] BuildSpawnPoints(Transform parent)
        {
            Transform group = Group("SpawnPoints", parent);
            Transform[] points = new Transform[6];
            for (int i = 0; i < points.Length; i++)
            {
                GameObject p = new GameObject($"Spawn_{i + 1}");
                p.transform.SetParent(group, false);
                p.transform.localPosition = new Vector3(-6.25f + i * 2.5f, 0.1f, 7.5f);
                p.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                points[i] = p.transform;
            }
            return points;
        }
    }
}
