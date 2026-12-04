using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Vetanova.Game;

namespace Vetanova.EditorTools
{
    /// <summary>
    /// Creates Assets/Scenes/NovaCity.unity the first time the project is opened,
    /// adds it to the build settings and opens it. Scene files are binary-like YAML
    /// that is fragile to write by hand, so the editor makes it instead.
    /// Menu: Vetanova > Create Nova City scene.
    /// </summary>
    [InitializeOnLoad]
    public static class NovaCitySceneSetup
    {
        private const string ScenePath = "Assets/Scenes/NovaCity.unity";
        private const string DoneKey = "vetanova.sceneSetupDone";

        static NovaCitySceneSetup()
        {
            EditorApplication.delayCall += () =>
            {
                if (Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode) return;
                if (File.Exists(ScenePath)) { EnsureInBuildSettings(); return; }
                if (SessionState.GetBool(DoneKey, false)) return;
                SessionState.SetBool(DoneKey, true);
                CreateScene();
            };
        }

        [MenuItem("Vetanova/Create Nova City scene")]
        public static void CreateScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Directory.CreateDirectory("Assets/Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new GameObject("Bootstrap").AddComponent<NovaCityBootstrap>();
            EditorSceneManager.SaveScene(scene, ScenePath);
            EnsureInBuildSettings();
            Debug.Log("Vetanova: created " + ScenePath + ". Press Play to run the juice stand prototype.");
        }

        [MenuItem("Vetanova/Delete saved game")]
        public static void DeleteSave()
        {
            SaveSystem.Delete();
            Debug.Log("Vetanova: saved game deleted.");
        }

        private static void EnsureInBuildSettings()
        {
            var scenes = EditorBuildSettings.scenes;
            foreach (var s in scenes) if (s.path == ScenePath) return;
            var list = new System.Collections.Generic.List<EditorBuildSettingsScene>(scenes);
            list.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = list.ToArray();
        }
    }
}
