using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// itch.io için indirilebilir Windows sürümü: masaüstündeki Builds klasörüne derler ve yüklemeye hazır ZIP yapar.
public static class ItchBuilder
{
    const string Menu = "Hospital Escape/Build/Windows (itch.io)";

    static string OutRoot => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Builds");

    [MenuItem(Menu)]
    public static void BuildMenu()
    {
        bool ok = BuildWindows(out string report);
        EditorUtility.DisplayDialog(ok ? "Build tamam" : "Build başarısız", report, "Tamam");
        if (ok) EditorUtility.RevealInFinder(Path.Combine(OutRoot, ZipName));
    }

    static string ZipName => "HospitalEscape-" + PlayerSettings.bundleVersion + "-Windows.zip";

    public static bool BuildWindows(out string report)
    {
        if (EditorApplication.isPlaying) { report = "Önce Play modundan çık."; return false; }

        string root = OutRoot;
        string dir = Path.Combine(root, "HospitalEscape-Windows");
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        Directory.CreateDirectory(dir);

        var opts = new BuildPlayerOptions
        {
            scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
            locationPathName = Path.Combine(dir, "HospitalEscape.exe"),
            target = BuildTarget.StandaloneWindows64,
            targetGroup = BuildTargetGroup.Standalone,
            options = BuildOptions.None,
        };

        BuildReport r = BuildPipeline.BuildPlayer(opts);
        if (r.summary.result != BuildResult.Succeeded)
        {
            report = "Sonuç: " + r.summary.result + ", hata: " + r.summary.totalErrors;
            Write(root, report);
            return false;
        }

        // Oyuncuya gitmemesi gereken hata ayıklama klasörleri
        foreach (var d in Directory.GetDirectories(dir, "*DoNotShip*")) Directory.Delete(d, true);

        string zip = Path.Combine(root, ZipName);
        if (File.Exists(zip)) File.Delete(zip);
        ZipFile.CreateFromDirectory(dir, zip, System.IO.Compression.CompressionLevel.Optimal, false);

        long mb = new FileInfo(zip).Length / (1024 * 1024);
        report = "Klasör: " + dir + "\nZIP: " + zip + " (" + mb + " MB)\nSüre: " + r.summary.totalTime;
        Write(root, report);
        Debug.Log("[ItchBuilder] " + report);
        return true;
    }

    static void Write(string root, string text)
    {
        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root, "build_result.txt"), DateTime.Now + "\n" + text);
    }
}
