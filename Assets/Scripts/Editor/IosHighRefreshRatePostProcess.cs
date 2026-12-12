#if UNITY_IOS
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.iOS.Xcode;

/// <summary>
/// Tự động bật khóa <c>CADisableMinimumFrameDurationOnPhone</c> trong Info.plist khi build iOS
/// để mở khóa 120Hz ProMotion trên iPhone thay vì bị iOS giới hạn ở 60 FPS.
/// </summary>
public class IosHighRefreshRatePostProcess : IPostprocessBuildWithReport
{
    public int callbackOrder => 100;

    public void OnPostprocessBuild(BuildReport report)
    {
        if (report == null || report.summary.platform != BuildTarget.iOS)
        {
            return;
        }

        string plistPath = Path.Combine(report.summary.outputPath, "Info.plist");
        if (!File.Exists(plistPath))
        {
            return;
        }

        PlistDocument plist = new PlistDocument();
        plist.ReadFromFile(plistPath);
        plist.root.SetBoolean("CADisableMinimumFrameDurationOnPhone", true);
        plist.WriteToFile(plistPath);
    }
}
#endif
