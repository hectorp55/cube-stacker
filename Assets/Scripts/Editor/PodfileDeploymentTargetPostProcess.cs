#if UNITY_IOS
using System.IO;
using UnityEditor;
using UnityEditor.Callbacks;

// Some pods (GoogleUtilities and friends) declare their own iOS 12.0 deployment target,
// which current Xcode no longer supports. The External Dependency Manager regenerates the
// Podfile on every build (order 40) and runs `pod install` right after (order 50), so this
// runs in between and adds a post_install hook that raises every pod to the app's minimum iOS version.
public static class PodfileDeploymentTargetPostProcess
{
    [PostProcessBuild(45)]
    public static void OnPostProcessBuild(BuildTarget target, string buildPath)
    {
        if (target != BuildTarget.iOS) return;

        string podfilePath = Path.Combine(buildPath, "Podfile");
        if (!File.Exists(podfilePath)) return;

        string podfile = File.ReadAllText(podfilePath);
        if (podfile.Contains("post_install")) return; // already patched

        string minVersion = PlayerSettings.iOS.targetOSVersionString;
        podfile += "\npost_install do |installer|\n" +
                   "  installer.pods_project.targets.each do |target|\n" +
                   "    target.build_configurations.each do |config|\n" +
                   "      config.build_settings['IPHONEOS_DEPLOYMENT_TARGET'] = '" + minVersion + "'\n" +
                   "    end\n" +
                   "  end\n" +
                   "end\n";
        File.WriteAllText(podfilePath, podfile);
    }
}
#endif
