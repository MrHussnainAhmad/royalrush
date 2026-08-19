using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

public sealed class AndroidBuildSizeGuard : IPreprocessBuildWithReport
{
    public int callbackOrder => -1000;

    public void OnPreprocessBuild(BuildReport report)
    {
        if (report.summary.platform != BuildTarget.Android)
        {
            return;
        }

        string outputPath = report.summary.outputPath;
        if (string.IsNullOrWhiteSpace(outputPath) || !File.Exists(outputPath))
        {
            return;
        }

        // Always replace an APK/AAB from a clean file. Reusing the previous ZIP
        // can leave orphaned entry data; the last APK contained 57+ MB of it.
        File.Delete(outputPath);
    }
}
