using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using VirtualMuseum.EditorTools;

namespace VirtualMuseum.EditorTools
{
    /// <summary>
    /// Робить сцену музею сценою за замовчуванням: під час запуску редактора відкриває її,
    /// якщо відкрита порожня/неіснуюча сцена, і тримає її першою в Build Settings.
    /// </summary>
    [InitializeOnLoad]
    static class MuseumStartupScene
    {
        static MuseumStartupScene()
        {
            if (Application_isBatch() || SessionState.GetBool("VM_StartupSceneChecked", false)) return;
            SessionState.SetBool("VM_StartupSceneChecked", true);
            EditorApplication.delayCall += OpenMuseumIfNeeded;
        }

        static bool Application_isBatch() => UnityEngine.Application.isBatchMode;

        static void OpenMuseumIfNeeded()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(MuseumSceneBuilder.ScenePath) == null) return;

            var scenes = EditorBuildSettings.scenes;
            if (scenes.Length == 0 || scenes[0].path != MuseumSceneBuilder.ScenePath)
            {
                var list = new System.Collections.Generic.List<EditorBuildSettingsScene>(scenes);
                list.RemoveAll(s => s.path == MuseumSceneBuilder.ScenePath);
                list.Insert(0, new EditorBuildSettingsScene(MuseumSceneBuilder.ScenePath, true));
                EditorBuildSettings.scenes = list.ToArray();
            }

            var active = SceneManager.GetActiveScene();
            if (string.IsNullOrEmpty(active.path) && !active.isDirty)
                EditorSceneManager.OpenScene(MuseumSceneBuilder.ScenePath, OpenSceneMode.Single);
        }
    }
}
