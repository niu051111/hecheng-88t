using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using HeChengDaFeiYu;

// 一键打包：Unity 菜单 HeCheng/Build WebGL (Douyin) 或命令行
// Unity -batchmode -quit -projectPath . -executeMethod BuildScript.BuildWebGL
public static class BuildScript
{
    [MenuItem("HeCheng/Build WebGL (Douyin)")]
    public static void BuildWebGL()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var go = new GameObject("Bootstrap");
        go.AddComponent<Bootstrap>();
        System.IO.Directory.CreateDirectory("Assets/Scenes");
        EditorSceneManager.SaveScene(scene, "Assets/Scenes/Main.unity");
        PlayerSettings.companyName = "DaFeiYu";
        PlayerSettings.productName = "合成大肥鱼";
        PlayerSettings.defaultWebScreenWidth = 500;
        PlayerSettings.defaultWebScreenHeight = 720;
        var opts = new BuildPlayerOptions {
            scenes = new[] { "Assets/Scenes/Main.unity" },
            locationPathName = "Build/WebGL",
            target = BuildTarget.WebGL,
            options = BuildOptions.None
        };
        var report = BuildPipeline.BuildPlayer(opts);
        Debug.Log("Build result: " + report.summary.result + " size=" + report.summary.totalSize);
        if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
            EditorApplication.Exit(1);
    }
}
