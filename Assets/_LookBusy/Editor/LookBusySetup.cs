using System.Collections.Generic;
using System.IO;
using FishNet.Component.Spawning;
using FishNet.Managing;
using FishNet.Managing.Object;
using FishNet.Managing.Transporting;
using FishNet.Object;
using FishNet.Transporting;
using FishNet.Transporting.Multipass;
using FishNet.Transporting.Tugboat;
using LookBusy.Core;
using LookBusy.Net;
using LookBusy.Steam;
using LookBusy.UI;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using static LookBusy.EditorTools.GreyboxKit;

namespace LookBusy.EditorTools
{
    /// <summary>
    /// The "Look Busy" menu in the Unity editor. Run "Set Up Everything" once after opening the
    /// project; re-run "Rebuild Office Scene" any time the greybox or player prefab code changes.
    /// </summary>
    public static class LookBusySetup
    {
        public const string ScenePath = ScenesDir + "/Office.unity";

        [MenuItem("Look Busy/Set Up Everything", priority = 0)]
        public static void SetUpEverything()
        {
            ConfigureProject();
            ConfigureUrp();
            RebuildOfficeScene();
            EditorUtility.DisplayDialog("Look Busy",
                "Done!\n\nThe Office scene is open and added to Build Settings.\n" +
                "Press Play, then click 'Host LAN test' to walk around.\n\n" +
                "Commit the new files in Assets/_LookBusy, Packages and ProjectSettings.", "Nice");
        }

        [MenuItem("Look Busy/Rebuild Office Scene", priority = 20)]
        public static void RebuildOfficeScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EnsureFolders();

            PlayerPrefabBuilder.EnsureGameConfig();
            NetworkObject playerPrefab = PlayerPrefabBuilder.Build();
            NetworkObject gameManagerPrefab = PlayerPrefabBuilder.BuildGameManager();
            RefreshFishNetPrefabs();

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Light + ambient
            GameObject sun = new GameObject("Sun");
            Light light = sun.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.1f;
            light.shadows = LightShadows.Soft;
            light.color = new Color(1f, 0.97f, 0.9f);
            sun.transform.rotation = Quaternion.Euler(55f, -35f, 0f);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.75f, 0.8f, 0.88f);
            RenderSettings.ambientEquatorColor = new Color(0.6f, 0.6f, 0.62f);
            RenderSettings.ambientGroundColor = new Color(0.35f, 0.33f, 0.32f);

            // Office greybox
            Transform office = OfficeGreybox.Build();
            Transform[] spawns = OfficeGreybox.BuildSpawnPoints(office);

            // Menu camera: overview of the floor until your player spawns.
            GameObject menuCam = new GameObject("MenuCamera");
            menuCam.tag = "MainCamera";
            menuCam.transform.position = new Vector3(0f, 30f, -30f);
            menuCam.transform.rotation = Quaternion.Euler(50f, 0f, 0f);
            Camera mc = menuCam.AddComponent<Camera>();
            mc.fieldOfView = 60f;
            menuCam.AddComponent<AudioListener>();
            menuCam.AddComponent<MenuCamera>();

            // Networking
            GameObject netGo = new GameObject("NetworkManager");
            NetworkManager nm = netGo.AddComponent<NetworkManager>();
            TransportManager tm = netGo.GetComponent<TransportManager>();
            if (tm == null) tm = netGo.AddComponent<TransportManager>();
            Tugboat tugboat = netGo.AddComponent<Tugboat>();
            FishySteamworks.FishySteamworks steam = netGo.AddComponent<FishySteamworks.FishySteamworks>();
            Multipass multipass = netGo.AddComponent<Multipass>();
            SetTransports(multipass, tugboat, steam);
            tm.Transport = multipass;
            SetSerialized(steam, "_peerToPeer", p => p.boolValue = true);
            SetSerialized(steam, "_maximumClients", p => p.intValue = SteamLobby.MaxPlayers);
            SetSerialized(tugboat, "_maximumClients", p => p.intValue = SteamLobby.MaxPlayers);

            PrefabObjects prefabs = FindDefaultPrefabObjects();
            if (prefabs != null) nm.SpawnablePrefabs = prefabs;
            else Debug.LogWarning("[LookBusy] DefaultPrefabObjects not found yet; FishNet will assign it when you press Play. Run Rebuild again before making a build.");

            PlayerSpawner spawner = netGo.AddComponent<PlayerSpawner>();
            spawner.SetPlayerPrefab(playerPrefab);
            spawner.Spawns = spawns;

            NetworkLauncher launcher = netGo.AddComponent<NetworkLauncher>();
            PlayerPrefabBuilder.SetRef(launcher, "_networkManager", nm);
            PlayerPrefabBuilder.SetRef(launcher, "_multipass", multipass);
            PlayerPrefabBuilder.SetRef(launcher, "_tugboat", tugboat);
            PlayerPrefabBuilder.SetRef(launcher, "_steam", steam);
            PlayerPrefabBuilder.SetRef(launcher, "_gameManagerPrefab", gameManagerPrefab);

            // Steam
            GameObject steamGo = new GameObject("Steam");
            steamGo.AddComponent<SteamBootstrap>();
            steamGo.AddComponent<SteamLobby>();

            // UI
            GameObject ui = new GameObject("Menu");
            LobbyMenu menu = ui.AddComponent<LobbyMenu>();
            PlayerPrefabBuilder.SetRef(menu, "_launcher", launcher);
            ui.AddComponent<GameHud>();

            EditorSceneManager.SaveScene(scene, ScenePath);
            AddSceneToBuild(ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("[LookBusy] Office scene rebuilt at " + ScenePath);
        }

        [MenuItem("Look Busy/Configure Project Settings", priority = 40)]
        public static void ConfigureProject()
        {
            PlayerSettings.companyName = "Shed Studios LLC";
            PlayerSettings.productName = "Look Busy";
            // Keep simulating when the window loses focus, or the other copy of the game freezes
            // while you click between windows during a LAN test.
            PlayerSettings.runInBackground = true;
            PlayerSettings.visibleInBackground = true;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 720;
            PlayerSettings.resizableWindow = true;
            // Two copies on one PC need this off.
            PlayerSettings.forceSingleInstance = false;
            Debug.Log("[LookBusy] Player settings configured.");
        }

        [MenuItem("Look Busy/Configure URP", priority = 41)]
        public static void ConfigureUrp()
        {
            EnsureFolders();
            RenderPipelineAsset asset = UrpSetup.GetOrCreateUrpAsset(SettingsDir);
            if (asset == null)
            {
                Debug.LogWarning("[LookBusy] URP package not found; staying on the Built-in pipeline.");
                return;
            }
            GraphicsSettings.defaultRenderPipeline = asset;
            int current = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = asset;
            }
            QualitySettings.SetQualityLevel(current, false);
            // Re-point existing greybox materials at the URP shader.
            foreach (string name in Palette.Keys) Mat(name);
            AssetDatabase.SaveAssets();
            Debug.Log("[LookBusy] URP asset assigned in Graphics and Quality settings.");
        }

        private static void SetTransports(Multipass multipass, params Transport[] transports)
        {
            SerializedObject so = new SerializedObject(multipass);
            SerializedProperty list = so.FindProperty("_transports");
            list.arraySize = transports.Length;
            for (int i = 0; i < transports.Length; i++)
                list.GetArrayElementAtIndex(i).objectReferenceValue = transports[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetSerialized(Object target, string field, System.Action<SerializedProperty> set)
        {
            SerializedObject so = new SerializedObject(target);
            SerializedProperty p = so.FindProperty(field);
            if (p == null) { Debug.LogWarning($"[LookBusy] {target.GetType().Name} has no field {field}"); return; }
            set(p);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void RefreshFishNetPrefabs()
        {
            // FishNet keeps a list of every networked prefab (DefaultPrefabObjects). It usually updates
            // itself on import; this forces it so the new Player prefab is registered right away.
            if (!EditorApplication.ExecuteMenuItem("Tools/Fish-Networking/Utility/Refresh Default Prefabs"))
                Debug.LogWarning("[LookBusy] Couldn't run FishNet's 'Refresh Default Prefabs'. Run it from Tools > Fish-Networking > Utility.");
            AssetDatabase.Refresh();
        }

        private static PrefabObjects FindDefaultPrefabObjects()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:" + nameof(DefaultPrefabObjects)))
            {
                DefaultPrefabObjects dpo = AssetDatabase.LoadAssetAtPath<DefaultPrefabObjects>(AssetDatabase.GUIDToAssetPath(guid));
                if (dpo != null) return dpo;
            }
            return null;
        }

        private static void AddSceneToBuild(string path)
        {
            List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            scenes.RemoveAll(s => s.path == path);
            scenes.Insert(0, new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }

    /// <summary>
    /// Copies steam_appid.txt next to the built .exe so friends can run a dev build with App ID 480.
    /// (A real Steam release doesn't need it; Steam launches the game with the right ID.)
    /// </summary>
    public sealed class SteamAppIdPostBuild : IPostprocessBuildWithReport
    {
        public int callbackOrder => 0;

        public void OnPostprocessBuild(BuildReport report)
        {
            if (report.summary.platformGroup != BuildTargetGroup.Standalone) return;
            string src = Path.Combine(Directory.GetCurrentDirectory(), "steam_appid.txt");
            string outDir = Path.GetDirectoryName(report.summary.outputPath);
            if (File.Exists(src) && !string.IsNullOrEmpty(outDir))
            {
                File.Copy(src, Path.Combine(outDir, "steam_appid.txt"), true);
                Debug.Log("[LookBusy] Copied steam_appid.txt into the build folder.");
            }
        }
    }
}
