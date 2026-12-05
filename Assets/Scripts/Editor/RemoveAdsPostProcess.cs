#if UNITY_IOS
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.iOS.Xcode;

// Sets up the generated Xcode project for the Remove Ads purchase (Plugins/iOS/RemoveAdsStore.swift):
// links StoreKit and makes sure the Swift plugin compiles.
public static class RemoveAdsPostProcess
{
    [PostProcessBuild(1001)]
    public static void OnPostProcessBuild(BuildTarget target, string buildPath)
    {
        if (target != BuildTarget.iOS) return;

        string projectPath = PBXProject.GetPBXProjectPath(buildPath);
        var project = new PBXProject();
        project.ReadFromFile(projectPath);

        string frameworkTarget = project.GetUnityFrameworkTargetGuid();
        project.AddFrameworkToProject(frameworkTarget, "StoreKit.framework", false);

        // The Swift plugin is compiled into UnityFramework, which needs a Swift version set
        if (string.IsNullOrEmpty(project.GetBuildPropertyForAnyConfig(frameworkTarget, "SWIFT_VERSION")))
        {
            project.SetBuildProperty(frameworkTarget, "SWIFT_VERSION", "5.0");
        }
        project.WriteToFile(projectPath);

        // No entitlement is needed for in-app purchases: the capability is on for every App ID by default.
        // Left out on purpose so this doesn't replace the Game Center entitlements file.
    }
}
#endif
