#if UNITY_IOS
using System.IO;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.iOS.Xcode;

// Stops Firebase from naming screens after iOS view controllers (UnityDefaultViewController,
// ISNProductViewController). AnalyticsManager logs the game's own screen names instead.
public static class FirebaseScreenReportingPostProcess
{
    [PostProcessBuild(1000)]
    public static void OnPostProcessBuild(BuildTarget target, string buildPath)
    {
        if (target != BuildTarget.iOS) return;

        string plistPath = Path.Combine(buildPath, "Info.plist");
        var plist = new PlistDocument();
        plist.ReadFromFile(plistPath);
        plist.root.SetBoolean("FirebaseAutomaticScreenReportingEnabled", false);
        plist.WriteToFile(plistPath);
    }
}
#endif
