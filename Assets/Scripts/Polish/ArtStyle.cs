using System.IO;
using UnityEngine;

public static class ArtStyle
{
    public static string Folder(string name)
    {
        if (string.IsNullOrEmpty(name) || name.EndsWith("_px")) return name;

        string twin = name + "_px";
        return Directory.Exists(Path.Combine(Application.streamingAssetsPath, twin)) ? twin : name;
    }

    public const float PixelsPerUnit = 27f;
}
