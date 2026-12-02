// Crimson Vigil 3D: one-time project setup that runs when Unity opens the project.
// Creates Assets/Scenes/Main.unity, adds it to the build, makes sure the shaders the game creates
// materials from at runtime are included in builds, and sets the FBX import options for the models.
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CrimsonVigil.EditorTools
{
    [InitializeOnLoad]
    static class CrimsonVigilSetup
    {
        const string ScenePath = "Assets/Scenes/Main.unity";
        static readonly string[] RuntimeShaders =
        {
            "Standard", "Sprites/Default", "Legacy Shaders/Particles/Additive", "Particles/Standard Surface", "Particles/Standard Unlit",
        };

        static CrimsonVigilSetup()
        {
            EditorApplication.delayCall += () => Run(false);
        }

        [MenuItem("Crimson Vigil/Set up project")]
        static void RunFromMenu() => Run(true);

        [MenuItem("Crimson Vigil/Reimport models")]
        static void ReimportModels()
        {
            AssetDatabase.ImportAsset("Assets/Resources/Models", ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate);
        }

        static void Run(bool force)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!force && SessionState.GetBool("crimson-vigil-setup", false)) return;
            SessionState.SetBool("crimson-vigil-setup", true);

            if (!File.Exists(ScenePath))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
                var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Additive);
                EditorSceneManager.SaveScene(scene, ScenePath);
                EditorSceneManager.CloseScene(scene, true);
                AssetDatabase.Refresh();
            }

            if (EditorBuildSettings.scenes.Length == 0)
                EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

            var active = SceneManager.GetActiveScene();
            if (string.IsNullOrEmpty(active.path) && !active.isDirty && SceneManager.sceneCount == 1)
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            IncludeShaders();

            if (PlayerSettings.productName == "unity" || string.IsNullOrEmpty(PlayerSettings.productName) || force)
                PlayerSettings.productName = "Crimson Vigil 3D";
            if (force) Debug.Log("Crimson Vigil: project set up. Open Assets/Scenes/Main.unity and press Play.");
        }

        static void IncludeShaders()
        {
            var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
            if (assets == null || assets.Length == 0) return;
            var so = new SerializedObject(assets[0]);
            var list = so.FindProperty("m_AlwaysIncludedShaders");
            if (list == null) return;
            bool changed = false;
            foreach (var name in RuntimeShaders)
            {
                var sh = Shader.Find(name);
                if (!sh) continue;
                bool present = false;
                for (int i = 0; i < list.arraySize; i++)
                    if (list.GetArrayElementAtIndex(i).objectReferenceValue == sh) { present = true; break; }
                if (present) continue;
                list.InsertArrayElementAtIndex(list.arraySize);
                list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = sh;
                changed = true;
            }
            if (changed) so.ApplyModifiedProperties();
        }
    }

    // Import options for the Blender models: no cameras, lights or animation, keep the material names
    // (the game rebuilds materials from them: C_rrggbb solid, G_rrggbb glowing, T_rrggbb translucent).
    sealed class CrimsonVigilModelImport : AssetPostprocessor
    {
        void OnPreprocessModel()
        {
            if (!assetPath.Replace('\\', '/').Contains("/Resources/Models/")) return;
            var mi = (ModelImporter)assetImporter;
            mi.importCameras = false;
            mi.importLights = false;
            mi.importAnimation = false;
            mi.animationType = ModelImporterAnimationType.None;
            mi.importBlendShapes = false;
            mi.isReadable = false;
            mi.meshCompression = ModelImporterMeshCompression.Off;
            mi.importNormals = ModelImporterNormals.Import;
        }
    }
}
