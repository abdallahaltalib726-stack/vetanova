using UnityEngine;
using UnityEngine.SceneManagement;

namespace Vetanova.Game
{
    /// <summary>
    /// Starts the prototype. Everything (city, stand, UI) is built from code, so the
    /// scene only needs this one object. If you press Play in the NovaCity scene or in
    /// a brand-new empty scene, the game is created automatically.
    /// </summary>
    public sealed class NovaCityBootstrap : MonoBehaviour
    {
        public const string SceneName = "NovaCity";

        private void Awake()
        {
            if (FindFirstObjectByType<GameController>() != null) return;
            var go = new GameObject("Vetanova Game");
            go.AddComponent<GameController>();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoStart()
        {
            var scene = SceneManager.GetActiveScene();
            bool ourScene = scene.name == SceneName || string.IsNullOrEmpty(scene.name) || scene.name == "Untitled";
            if (!ourScene) return;
            if (FindFirstObjectByType<GameController>() != null || FindFirstObjectByType<NovaCityBootstrap>() != null) return;
            new GameObject("Bootstrap").AddComponent<NovaCityBootstrap>();
        }
    }
}
