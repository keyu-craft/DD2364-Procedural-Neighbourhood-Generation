using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;

namespace NeighbourhoodStudio
{
    internal static class StudioSceneSetup
    {
        private const string ScenePath = "Assets/Scenes/Studio.unity";

        [MenuItem("Neighbourhood Studio/Open Prototype")]
        private static void OpenFromMenu()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                OpenPrototype();
        }

        // Can also be invoked with Unity's -executeMethod while creating a build.
        public static void OpenPrototype()
        {
            bool exists = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null;
            var scene = exists
                ? EditorSceneManager.OpenScene(ScenePath)
                : EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var host = exists
                ? Array.Find(scene.GetRootGameObjects(), item => item.GetComponent<NeighbourhoodStudio>() != null)
                : CreateSceneObjects();
            if (host == null)
            {
                throw new InvalidOperationException("The Studio scene has no NeighbourhoodStudio component.");
            }

            var uxml = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/StudioUI/Studio.uxml");
            var theme = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>("Assets/StudioUI/StudioTheme.tss");
            var shader = Shader.Find("Standard");
            var boxMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            if (uxml == null || theme == null || shader == null || boxMesh == null)
                throw new InvalidOperationException("Unity could not load the Studio UI or 3D assets. Check the Console for import errors.");

            const string panelPath = "Assets/StudioUI/StudioPanel.asset";
            var panel = AssetDatabase.LoadAssetAtPath<PanelSettings>(panelPath);
            if (panel == null)
            {
                panel = ScriptableObject.CreateInstance<PanelSettings>();
                panel.themeStyleSheet = theme;
                panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
                panel.referenceResolution = new Vector2Int(1120, 660);
                panel.screenMatchMode = PanelScreenMatchMode.Shrink;
                AssetDatabase.CreateAsset(panel, panelPath);
            }

            const string materialPath = "Assets/StudioUI/Site.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (material == null)
            {
                material = new Material(shader);
                material.SetFloat("_Glossiness", 0.1f);
                AssetDatabase.CreateAsset(material, materialPath);
            }

            var document = host.GetComponent<UIDocument>();
            bool changed = document.panelSettings != panel || document.visualTreeAsset != uxml;
            if (changed)
            {
                document.panelSettings = panel;
                document.visualTreeAsset = uxml;
                EditorUtility.SetDirty(document);
            }
            var studio = new SerializedObject(host.GetComponent<NeighbourhoodStudio>());
            var materialProperty = studio.FindProperty("siteMaterial");
            if (materialProperty.objectReferenceValue != material)
                materialProperty.objectReferenceValue = material;
            var meshProperty = studio.FindProperty("siteBoxMesh");
            if (meshProperty.objectReferenceValue != boxMesh)
                meshProperty.objectReferenceValue = boxMesh;
            changed |= studio.ApplyModifiedPropertiesWithoutUndo();

            if (!exists || changed)
            {
                if (!AssetDatabase.IsValidFolder("Assets/Scenes"))
                    AssetDatabase.CreateFolder("Assets", "Scenes");
                if (!EditorSceneManager.SaveScene(scene, ScenePath))
                    throw new InvalidOperationException("Unity could not save the Studio scene.");
            }
            if (!exists)
            {
                EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
                PlayerSettings.productName = "Neighbourhood Studio";
            }
            AssetDatabase.SaveAssets();
        }

        private static GameObject CreateSceneObjects()
        {
            var mainCamera = new GameObject("Screen camera").AddComponent<Camera>();
            mainCamera.clearFlags = CameraClearFlags.SolidColor;
            mainCamera.backgroundColor = new Color32(249, 249, 251, 255);
            mainCamera.cullingMask = 0;

            var host = new GameObject("Neighbourhood Studio");
            host.AddComponent<NeighbourhoodStudio>();
            return host;
        }
    }
}
