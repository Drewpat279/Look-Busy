using FishNet.Component.Transforming;
using FishNet.Object;
using LookBusy.Game;
using LookBusy.Player;
using LookBusy.Voice;
using UnityEditor;
using UnityEngine;
using static LookBusy.EditorTools.GreyboxKit;

namespace LookBusy.EditorTools
{
    /// <summary>
    /// Builds Assets/_LookBusy/Prefabs/Player.prefab from code.
    ///
    /// Player (CharacterController, NetworkObject, NetworkTransform[pos + yaw], PlayerMotor, PlayerIdentity, PlayerVoice)
    ///  ├─ Body      capsule, tinted with the player's color
    ///  ├─ Head      NetworkTransform[rotation + height] so others see where you look and when you crouch
    ///  │   ├─ Visor   dark bar so you can tell which way someone faces
    ///  │   ├─ Camera  first-person camera + AudioListener (only enabled for the owner)
    ///  │   └─ Voice   3D AudioSource + VoicePlayback (your voice comes out of your head)
    ///  └─ Nameplate floating TextMesh
    /// </summary>
    public static class PlayerPrefabBuilder
    {
        public const string PrefabPath = PrefabsDir + "/Player.prefab";

        public static NetworkObject Build()
        {
            EnsureFolders();
            GameObject root = new GameObject("Player");
            try
            {
                CharacterController cc = root.AddComponent<CharacterController>();
                cc.height = 1.8f;
                cc.radius = 0.35f;
                cc.center = new Vector3(0f, 0.9f, 0f);
                cc.stepOffset = 0.35f;
                cc.skinWidth = 0.04f;
                cc.slopeLimit = 50f;

                NetworkObject nob = root.AddComponent<NetworkObject>();
                NetworkTransform rootNt = root.AddComponent<NetworkTransform>();
                ConfigureNetworkTransform(rootNt, position: true, rotation: true);

                // Body
                GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                body.name = "Body";
                body.transform.SetParent(root.transform, false);
                body.transform.localPosition = new Vector3(0f, 0.9f, 0f);
                body.transform.localScale = new Vector3(0.7f, 0.9f, 0.7f);
                Object.DestroyImmediate(body.GetComponent<Collider>());
                body.GetComponent<Renderer>().sharedMaterial = Mat("Player");

                // Head
                GameObject head = new GameObject("Head");
                head.transform.SetParent(root.transform, false);
                head.transform.localPosition = new Vector3(0f, 1.6f, 0f);
                NetworkTransform headNt = head.AddComponent<NetworkTransform>();
                ConfigureNetworkTransform(headNt, position: true, rotation: true); // position = crouch height

                GameObject visor = GameObject.CreatePrimitive(PrimitiveType.Cube);
                visor.name = "Visor";
                visor.transform.SetParent(head.transform, false);
                visor.transform.localPosition = new Vector3(0f, 0.02f, 0.3f);
                visor.transform.localScale = new Vector3(0.5f, 0.14f, 0.12f);
                Object.DestroyImmediate(visor.GetComponent<Collider>());
                visor.GetComponent<Renderer>().sharedMaterial = Mat("Dark");

                GameObject camGo = new GameObject("Camera");
                camGo.tag = "MainCamera";
                camGo.transform.SetParent(head.transform, false);
                camGo.transform.localPosition = new Vector3(0f, 0f, 0.1f);
                Camera cam = camGo.AddComponent<Camera>();
                cam.nearClipPlane = 0.05f;
                cam.fieldOfView = 75f;
                camGo.AddComponent<AudioListener>();

                GameObject voiceGo = new GameObject("Voice");
                voiceGo.transform.SetParent(head.transform, false);
                voiceGo.AddComponent<AudioSource>();
                VoicePlayback playback = voiceGo.AddComponent<VoicePlayback>();

                // Nameplate
                GameObject plate = new GameObject("Nameplate");
                plate.transform.SetParent(root.transform, false);
                plate.transform.localPosition = new Vector3(0f, 2.2f, 0f);
                TextMesh text = plate.AddComponent<TextMesh>();
                text.text = "Employee";
                text.anchor = TextAnchor.MiddleCenter;
                text.alignment = TextAlignment.Center;
                text.characterSize = 0.04f;
                text.fontSize = 64;
                Font font = BuiltinFont();
                if (font != null)
                {
                    text.font = font;
                    plate.GetComponent<MeshRenderer>().sharedMaterial = font.material;
                }

                // Gameplay components
                PlayerMotor motor = root.AddComponent<PlayerMotor>();
                root.AddComponent<Footsteps>();
                PlayerIdentity identity = root.AddComponent<PlayerIdentity>();
                PlayerVoice voice = root.AddComponent<PlayerVoice>();
                root.AddComponent<PlayerState>();      // role, strikes, score (host-run)
                root.AddComponent<PlayerInteractor>(); // desks, stamping, boss catching + firing

                SetRef(motor, "_head", head.transform);
                SetRef(motor, "_camera", cam);
                SetRef(motor, "_body", body.transform);
                SetRef(voice, "_playback", playback);
                SetRef(identity, "_nameplate", text);
                SerializedObject so = new SerializedObject(identity);
                SerializedProperty tinted = so.FindProperty("_tintedRenderers");
                tinted.arraySize = 1;
                tinted.GetArrayElementAtIndex(0).objectReferenceValue = body.GetComponent<Renderer>();
                so.ApplyModifiedPropertiesWithoutUndo();

                GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                return saved.GetComponent<NetworkObject>();
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        /// <summary>
        /// Owner-authoritative NetworkTransform. FishNet keeps these settings in private serialized
        /// fields, so we set them through SerializedObject (same as ticking boxes in the Inspector).
        /// </summary>
        private static void ConfigureNetworkTransform(NetworkTransform nt, bool position, bool rotation)
        {
            SerializedObject so = new SerializedObject(nt);
            SetBool(so, "_clientAuthoritative", true);
            SetBool(so, "_sendToOwner", false);
            SetBool(so, "_synchronizePosition", position);
            SetBool(so, "_synchronizeRotation", rotation);
            SetBool(so, "_synchronizeScale", false);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetBool(SerializedObject so, string field, bool value)
        {
            SerializedProperty p = so.FindProperty(field);
            if (p == null) { Debug.LogWarning($"[LookBusy] {so.targetObject.GetType().Name} has no field {field} (FishNet version changed?)"); return; }
            p.boolValue = value;
        }

        public const string GameManagerPath = PrefabsDir + "/GameManager.prefab";

        /// <summary>GameManager.prefab: a NetworkObject with the RoundManager. The host spawns it on start.</summary>
        public static NetworkObject BuildGameManager()
        {
            EnsureFolders();
            GameObject root = new GameObject("GameManager");
            try
            {
                root.AddComponent<NetworkObject>();
                root.AddComponent<RoundManager>();
                GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, GameManagerPath);
                return saved.GetComponent<NetworkObject>();
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        public const string GameConfigPath = ResourcesDir + "/GameConfig.asset";

        /// <summary>Creates the tunable GameConfig asset once. Never overwrites, so your tweaks survive rebuilds.</summary>
        public static GameConfig EnsureGameConfig()
        {
            EnsureFolders();
            GameConfig cfg = AssetDatabase.LoadAssetAtPath<GameConfig>(GameConfigPath);
            if (cfg != null) return cfg;
            cfg = ScriptableObject.CreateInstance<GameConfig>();
            AssetDatabase.CreateAsset(cfg, GameConfigPath);
            AssetDatabase.SaveAssets();
            return cfg;
        }

        public static void SetRef(Object target, string field, Object value)
        {
            SerializedObject so = new SerializedObject(target);
            SerializedProperty p = so.FindProperty(field);
            if (p == null) { Debug.LogError($"[LookBusy] {target.GetType().Name} has no field {field}"); return; }
            p.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Font BuiltinFont()
        {
            Font f = null;
            try { f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } catch { /* older Unity */ }
            if (f == null)
            {
                try { f = Resources.GetBuiltinResource<Font>("Arial.ttf"); } catch { /* ignore */ }
            }
            return f;
        }
    }
}
