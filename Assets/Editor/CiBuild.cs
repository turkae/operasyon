using System;
using Joak.EditorTools;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>Editör arayüzü olmadan APK üretmek için giriş noktaları.</summary>
public static class CiBuild
{
    /// <summary>Unity Build Automation "Pre-Export Method" alanı: CiBuild.PreExport</summary>
    public static void PreExport()
    {
        AutoProjectSetup.Run();
        EditorUserBuildSettings.buildAppBundle = false; // telefona doğrudan kurulabilen APK
    }

    /// <summary>Komut satırı: -executeMethod CiBuild.BuildAndroid [-customBuildPath dosya.apk]</summary>
    public static void BuildAndroid()
    {
        PreExport();

        string output = "Build/SisliViraj.apk";
        string[] arguments = Environment.GetCommandLineArgs();
        for (int i = 0; i < arguments.Length - 1; i++)
            if (arguments[i] == "-customBuildPath") output = arguments[i + 1];

        var scenes = Array.ConvertAll(EditorBuildSettings.scenes, scene => scene.path);
        BuildReport report = BuildPipeline.BuildPlayer(scenes, output, BuildTarget.Android, BuildOptions.None);
        Debug.Log($"[JOAK] Derleme: {report.summary.result}, {report.summary.totalErrors} hata, {output}");
        if (report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
    }
}
