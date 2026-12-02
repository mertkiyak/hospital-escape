using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Mağaza build'leri. Android: imzalı .aab (Google Play) Build/Android/ altına.
// Sonuç Build/Android/build_result.txt'ye de yazılır (editör dışından izlenebilsin diye).
public static class MobileBuilder
{
    const string AndroidMenu = "Hospital Escape/Build/Android AAB (Google Play)";

    static string AndroidDir => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Build", "Android"));
    static string ResultFile => Path.Combine(AndroidDir, "build_result.txt");

    [MenuItem(AndroidMenu)]
    public static void BuildAndroidMenu()
    {
        // Menüyü çağıran komut hemen dönsün; build bir sonraki editör karesinde başlar.
        EditorApplication.delayCall += () => BuildAndroid(out _);
    }

    public static bool BuildAndroid(out string report)
    {
        Directory.CreateDirectory(AndroidDir);
        if (File.Exists(ResultFile)) File.Delete(ResultFile);

        if (!CheckKeystore(out report))
        {
            File.WriteAllText(ResultFile, "result=KeystoreMissing\n" + report + "\n");
            Debug.LogError("[MobileBuilder] " + report);
            return false;
        }

        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);

        EditorUserBuildSettings.buildAppBundle = true;
        EditorUserBuildSettings.development = false;
        // Play Console çökme raporları için yerel semboller (.symbols.zip, AAB'nin yanında).
        EditorUserBuildSettings.androidCreateSymbols = AndroidCreateSymbols.Public;

        string file = Path.Combine(AndroidDir, string.Format("HospitalEscape-{0}-{1}.aab",
            PlayerSettings.bundleVersion, PlayerSettings.Android.bundleVersionCode));
        string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();

        string text;
        bool ok = false;
        try
        {
            BuildReport r = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = file,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.None
            });
            var s = r.summary;
            ok = s.result == BuildResult.Succeeded;
            text = string.Format("result={0}\nerrors={1}\nwarnings={2}\nsizeBytes={3}\ntime={4}\noutput={5}\nversion={6}\nversionCode={7}\n",
                s.result, s.totalErrors, s.totalWarnings, s.totalSize, s.totalTime, s.outputPath,
                PlayerSettings.bundleVersion, PlayerSettings.Android.bundleVersionCode);
            foreach (var step in r.steps)
                foreach (var m in step.messages)
                    if (m.type == LogType.Error || m.type == LogType.Exception)
                        text += "ERR: " + m.content + "\n";
        }
        catch (System.Exception e)
        {
            text = "result=Exception\n" + e + "\n";
        }

        File.WriteAllText(ResultFile, text);
        report = text;
        Debug.Log("[MobileBuilder] " + text);
        return ok;
    }

    // ---- iOS: Windows'ta Xcode projesi üretilir; derleme/imza/yükleme Codemagic'in Mac'inde
    // (Unity Personal bulutta etkinleştirilemediği için Unity orada çalışmaz).
    const string IosMenu = "Hospital Escape/Build/iOS Xcode Projesi (Codemagic)";

    static string IosDir => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Build", "iOS"));
    public static string IosXcodeDir => Path.Combine(IosDir, "Xcode");
    static string IosResultFile => Path.Combine(IosDir, "build_result.txt");

    [MenuItem(IosMenu)]
    public static void BuildIosMenu()
    {
        EditorApplication.delayCall += () => BuildIos(true, out _);
    }

    // Komut satırı (editör kapalıyken): Unity.exe -batchmode -quit -projectPath . -buildTarget iOS
    //   -executeMethod MobileBuilder.BuildIosBatch -logFile <log>
    public static void BuildIosBatch()
    {
        bool ok = BuildIos(false, out _);
        EditorApplication.Exit(ok ? 0 : 1);
    }

    // switchBack: bittikten sonra önceki platforma döner (geliştirme Android/Windows'ta sürer).
    public static bool BuildIos(bool switchBack, out string report)
    {
        Directory.CreateDirectory(IosDir);
        if (File.Exists(IosResultFile)) File.Delete(IosResultFile);

        BuildTarget previous = EditorUserBuildSettings.activeBuildTarget;
        BuildTargetGroup previousGroup = BuildPipeline.GetBuildTargetGroup(previous);
        if (previous != BuildTarget.iOS)
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.iOS, BuildTarget.iOS);
        EditorUserBuildSettings.development = false;

        string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        string text;
        bool ok = false;
        try
        {
            BuildReport r = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = IosXcodeDir,
                target = BuildTarget.iOS,
                targetGroup = BuildTargetGroup.iOS,
                options = BuildOptions.None
            });
            var s = r.summary;
            ok = s.result == BuildResult.Succeeded;
            text = string.Format("result={0}\nerrors={1}\nwarnings={2}\nsizeBytes={3}\ntime={4}\noutput={5}\nversion={6}\nbuildNumber={7}\n",
                s.result, s.totalErrors, s.totalWarnings, s.totalSize, s.totalTime, s.outputPath,
                PlayerSettings.bundleVersion, PlayerSettings.iOS.buildNumber);
            foreach (var step in r.steps)
                foreach (var m in step.messages)
                    if (m.type == LogType.Error || m.type == LogType.Exception)
                        text += "ERR: " + m.content + "\n";
        }
        catch (System.Exception e)
        {
            text = "result=Exception\n" + e + "\n";
        }

        if (switchBack && previous != BuildTarget.iOS)
            EditorUserBuildSettings.SwitchActiveBuildTarget(previousGroup, previous);

        File.WriteAllText(IosResultFile, text);
        report = text;
        Debug.Log("[MobileBuilder] " + text);
        return ok;
    }

    static bool CheckKeystore(out string error)
    {
        error = null;
        if (!PlayerSettings.Android.useCustomKeystore)
            error = "Custom Keystore kapalı (Player Settings > Android > Publishing Settings).";
        else if (!File.Exists(PlayerSettings.Android.keystoreName))
            error = "Keystore dosyası bulunamadı: " + PlayerSettings.Android.keystoreName;
        else if (string.IsNullOrEmpty(PlayerSettings.Android.keyaliasName))
            error = "Key alias seçili değil.";
        else if (string.IsNullOrEmpty(PlayerSettings.Android.keystorePass) || string.IsNullOrEmpty(PlayerSettings.Android.keyaliasPass))
            error = "Keystore / alias şifresi bu oturumda girilmemiş (Unity şifreyi saklamaz; Publishing Settings'te yeniden gir).";
        return error == null;
    }
}
