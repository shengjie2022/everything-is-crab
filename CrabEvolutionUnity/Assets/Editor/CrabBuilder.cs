using System;
using System.IO;
using System.Linq;
using CrabEvolution;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class CrabBuilder
{
    private const string ScenePath = "Assets/Scenes/CrabEvolution.unity";

    [MenuItem("Tools/Crab Evolution/Refresh Scene")]
    public static void CreateScene()
    {
        ValidateData();
        Directory.CreateDirectory("Assets/Scenes");
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var cameraObject = new GameObject("World Camera", typeof(Camera));
        cameraObject.tag = "MainCamera";
        cameraObject.transform.position = new Vector3(0, 0, -10);
        var camera = cameraObject.GetComponent<Camera>();
        camera.orthographic = true;
        camera.orthographicSize = 8.5f;
        camera.backgroundColor = new Color(.035f, .06f, .075f);
        new GameObject("Crab Evolution Game").AddComponent<CrabGame>();
        var canvasObject = new GameObject("Game UI · 2D Canvas", typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = camera;
        canvas.planeDistance = 1f;
        canvas.sortingOrder = 100;
        canvasObject.GetComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
        new GameObject("UI EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene, ScenePath))
            throw new InvalidOperationException("Could not save Crab Evolution scene.");
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        PlayerSettings.companyName = "Sheng Jie Portfolio";
        PlayerSettings.productName = "Crab Evolution 2";
        PlayerSettings.bundleVersion = "1.0.5";
        PlayerSettings.defaultScreenWidth = 1280;
        PlayerSettings.defaultScreenHeight = 720;
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Standalone, "com.shengjie.crabevolution2");
        EditorSettings.serializationMode = SerializationMode.ForceText;
        AssetDatabase.SaveAssets();
        Debug.Log("[Crab Evolution] Scene and 46-node data ready.");
    }

    [MenuItem("Tools/Crab Evolution/Build Windows Demo")]
    public static void BuildWindows()
    {
        ValidateData();
        if (!File.Exists(ScenePath)) CreateScene();
        PlayerSettings.bundleVersion = "1.0.5";
        Directory.CreateDirectory("Builds/Windows-1.0.5");
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
            scenes = new[] { ScenePath },
            locationPathName = Path.GetFullPath("Builds/Windows-1.0.5/CrabEvolution2.exe"),
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        });
        if (report.summary.result != BuildResult.Succeeded)
            throw new InvalidOperationException("Windows build failed: " + report.summary.result);
        Debug.Log("[Crab Evolution] Windows build completed: " + report.summary.totalSize + " bytes.");
    }

    private static void ValidateData()
    {
        if (CrabData.Nodes.Length != 46) throw new InvalidOperationException("Expected 46 evolution nodes.");
        if (CrabData.Nodes.Select(node => node.Id).Distinct().Count() != 46)
            throw new InvalidOperationException("Duplicate evolution node IDs.");
        foreach (var node in CrabData.Nodes)
            foreach (var prerequisite in node.Requires)
                if (!CrabData.ById.ContainsKey(prerequisite))
                    throw new InvalidOperationException(node.Id + " has unknown prerequisite " + prerequisite);
    }
}
