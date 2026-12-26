using System.IO;
using UnityEditor;
using UnityEngine;

public static class BuildBundles
{
    private const string OutputPath = "AssetBundles/StandaloneWindows";

    [MenuItem("QuestTracker/Build Bundle")]
    public static void Build()
    {
        Directory.CreateDirectory(OutputPath);
        var manifest = BuildPipeline.BuildAssetBundles(
            OutputPath,
            BuildAssetBundleOptions.ChunkBasedCompression | BuildAssetBundleOptions.ForceRebuildAssetBundle | BuildAssetBundleOptions.StrictMode,
            BuildTarget.StandaloneWindows64);

        if (manifest == null)
        {
            Debug.LogError("Bundle build failed, see the errors above");
            return;
        }

        Debug.Log($"Built {string.Join(", ", manifest.GetAllAssetBundles())} to {Path.GetFullPath(OutputPath)}");
    }
}
