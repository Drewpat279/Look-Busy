using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace LookBusy.EditorTools
{
    /// <summary>
    /// Helpers for building greybox geometry and materials from code.
    /// Building levels in code while we prototype means the layout lives in git as readable C#,
    /// it's easy to tweak sizes, and nobody has to hand-merge scene files.
    /// </summary>
    public static class GreyboxKit
    {
        public const string Root = "Assets/_LookBusy";
        public const string MaterialsDir = Root + "/Materials";
        public const string PrefabsDir = Root + "/Prefabs";
        public const string ScenesDir = Root + "/Scenes";
        public const string SettingsDir = Root + "/Settings";
        public const string ResourcesDir = Root + "/Resources";
        public const float DoorHeight = 2.2f;

        // A small, friendly low-poly palette.
        public static readonly Dictionary<string, Color> Palette = new Dictionary<string, Color>
        {
            { "Floor",     new Color(0.55f, 0.58f, 0.62f) }, // office carpet grey-blue
            { "Wall",      new Color(0.93f, 0.91f, 0.86f) }, // eggshell
            { "Partition", new Color(0.42f, 0.52f, 0.62f) }, // cubicle fabric
            { "Desk",      new Color(0.78f, 0.62f, 0.42f) }, // light wood
            { "Dark",      new Color(0.15f, 0.16f, 0.18f) }, // monitors, chairs, visor
            { "Screen",    new Color(0.35f, 0.75f, 0.95f) }, // monitor glow
            { "Boss",      new Color(0.55f, 0.27f, 0.22f) }, // boss office wood
            { "Break",     new Color(0.95f, 0.80f, 0.45f) }, // break room accent
            { "Water",     new Color(0.55f, 0.80f, 1.00f) },
            { "Player",    new Color(1f, 1f, 1f) },          // tinted per player at runtime
            { "Spawn",     new Color(0.3f, 0.9f, 0.4f) },
            { "Hall",      new Color(0.70f, 0.66f, 0.60f) }, // hallway floor, warmer than carpet
            { "Cabinet",   new Color(0.62f, 0.64f, 0.66f) }, // filing cabinets, shelving
            { "Plant",     new Color(0.30f, 0.62f, 0.32f) },
        };

        public static void EnsureFolders()
        {
            foreach (string dir in new[] { Root, MaterialsDir, PrefabsDir, ScenesDir, SettingsDir, ResourcesDir })
                EnsureFolder(dir);
        }

        public static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        /// <summary>Finds the lit shader for whichever render pipeline is active.</summary>
        public static Shader LitShader()
        {
            Shader s = Shader.Find("Universal Render Pipeline/Lit");
            if (s == null) s = Shader.Find("Standard");
            return s;
        }

        /// <summary>Gets or creates a flat-colored material asset (e.g. "Floor").</summary>
        public static Material Mat(string name)
        {
            string path = $"{MaterialsDir}/M_{name}.mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            Color c = Palette.TryGetValue(name, out Color pc) ? pc : Color.magenta;
            if (m == null)
            {
                m = new Material(LitShader());
                AssetDatabase.CreateAsset(m, path);
            }
            else if (m.shader != LitShader())
            {
                m.shader = LitShader();
            }
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.15f);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.15f);
            if (name == "Screen" && m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", c * 0.8f);
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>
        /// Makes a box. position is the CENTER of the bottom face (so y = 0 sits on the floor),
        /// which is much easier to reason about for walls and furniture.
        /// </summary>
        public static GameObject Box(string name, Transform parent, Vector3 bottomCenter, Vector3 size, string material,
            bool collider = true, bool isStatic = true)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = bottomCenter + Vector3.up * (size.y * 0.5f);
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = Mat(material);
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            go.isStatic = isStatic;
            return go;
        }

        public static GameObject Cylinder(string name, Transform parent, Vector3 bottomCenter, float diameter, float height,
            string material, bool collider = true)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = bottomCenter + Vector3.up * (height * 0.5f);
            go.transform.localScale = new Vector3(diameter, height * 0.5f, diameter); // Unity cylinders are 2 units tall
            go.GetComponent<Renderer>().sharedMaterial = Mat(material);
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            else
            {
                // Swap the capsule collider for a box so it behaves like furniture.
                Object.DestroyImmediate(go.GetComponent<Collider>());
                BoxCollider bc = go.AddComponent<BoxCollider>();
                bc.size = new Vector3(1f, 2f, 1f);
            }
            go.isStatic = true;
            return go;
        }

        public static Transform Group(string name, Transform parent = null)
        {
            GameObject go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            return go.transform;
        }

        /// <summary>
        /// A straight wall from a to b (on the floor plane) with optional door gaps.
        /// Gaps are given as distances along the wall: (start, width).
        /// </summary>
        public static void Wall(string name, Transform parent, Vector2 a, Vector2 b, float height, float thickness,
            string material, params Vector2[] gaps)
        {
            Vector2 dir = (b - a);
            float length = dir.magnitude;
            dir /= length;
            float yaw = Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg;

            List<Vector2> pieces = new List<Vector2>(); // (start, end) along the wall
            float cursor = 0f;
            System.Array.Sort(gaps, (g1, g2) => g1.x.CompareTo(g2.x));
            foreach (Vector2 g in gaps)
            {
                if (g.x > cursor) pieces.Add(new Vector2(cursor, g.x));
                cursor = Mathf.Max(cursor, g.x + g.y);
            }
            if (cursor < length) pieces.Add(new Vector2(cursor, length));

            // Lintels over doorways, so a gap reads as a door instead of a missing chunk of wall.
            if (height > DoorHeight + 0.1f)
            {
                foreach (Vector2 g in gaps)
                {
                    Vector2 gc = a + dir * (g.x + g.y * 0.5f);
                    GameObject lintel = Box($"{name}_Lintel", parent, new Vector3(gc.x, DoorHeight, gc.y),
                        new Vector3(thickness, height - DoorHeight, g.y), material);
                    lintel.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
                }
            }

            int i = 0;
            foreach (Vector2 p in pieces)
            {
                float mid = (p.x + p.y) * 0.5f;
                Vector2 c = a + dir * mid;
                GameObject seg = Box($"{name}_{i++}", parent, new Vector3(c.x, 0f, c.y),
                    new Vector3(thickness, height, p.y - p.x), material);
                seg.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            }
        }
    }
}
