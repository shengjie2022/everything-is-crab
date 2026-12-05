using System;
using System.IO;
using System.Linq;
using CrabEvolution;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class CrabBuilder
{
    private const string ScenePath = "Assets/Scenes/CrabEvolution.unity";

    [MenuItem("Tools/Crab Evolution/Refresh Scene")]
    public static void CreateScene()
    {
        ValidateData();
        Directory.CreateDirectory("Assets/Scenes");
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        new GameObject("Crab Evolution Game").AddComponent<CrabGame>();
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene, ScenePath))
            throw new InvalidOperationException("Could not save Crab Evolution scene.");
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        PlayerSettings.companyName = "Sheng Jie Portfolio";
        PlayerSettings.productName = "Crab Evolution 2";
        PlayerSettings.bundleVersion = "1.0.3";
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
        PlayerSettings.bundleVersion = "1.0.3";
        Directory.CreateDirectory("Builds/Windows-1.0.3");
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
            scenes = new[] { ScenePath },
            locationPathName = Path.GetFullPath("Builds/Windows-1.0.3/CrabEvolution2.exe"),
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
