using System.IO;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.iOS.Xcode;

// iOS Xcode projesi üretildikten sonra Info.plist'e eklenenler.
// ITSAppUsesNonExemptEncryption = false: oyun şifreleme kullanmıyor; App Store Connect her
// yüklemede ihracat uyumluluğu sorusunu sormasın (TestFlight'a otomatik geçiş için gerekli).
// UNITY_IOS koşulu kullanılmaz: MobileBuilder platformu aynı çağrıda iOS'a geçirir, o sırada
// derlenmiş kod hâlâ eski platformun tanımlarıyla çalışır. (iOS Build Support modülü gerekli.)
public static class IosBuildPostprocessor
{
    [PostProcessBuild(1)]
    public static void OnPostProcessBuild(BuildTarget target, string path)
    {
        if (target != BuildTarget.iOS) return;
        string plistPath = Path.Combine(path, "Info.plist");
        var plist = new PlistDocument();
        plist.ReadFromFile(plistPath);
        plist.root.SetBoolean("ITSAppUsesNonExemptEncryption", false);
        File.WriteAllText(plistPath, plist.WriteToString());
    }
}
