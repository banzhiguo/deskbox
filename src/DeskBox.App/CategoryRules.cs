namespace DeskBox;

internal static class CategoryRules
{
    public static readonly (string Id, string Title)[] Defaults =
    [
        ("apps", "程序"),
        ("docs", "文档"),
        ("images", "图片"),
        ("archives", "压缩包"),
        ("folders", "文件夹"),
        ("other", "其他"),
    ];

    public static string Classify(string path, bool isDirectory)
    {
        if (isDirectory)
            return "folders";

        return Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".lnk" or ".exe" or ".url" or ".appref-ms" or ".bat" or ".cmd" or ".msi" => "apps",
            ".doc" or ".docx" or ".pdf" or ".txt" or ".rtf" or ".xls" or ".xlsx" or ".ppt" or ".pptx"
                or ".md" or ".csv" or ".wps" or ".et" or ".dps" => "docs",
            ".png" or ".jpg" or ".jpeg" or ".gif" or ".bmp" or ".webp" or ".ico" or ".svg" or ".tif" or ".tiff" => "images",
            ".zip" or ".rar" or ".7z" or ".tar" or ".gz" or ".tgz" => "archives",
            _ => "other",
        };
    }

    public static string DisplayName(string path, bool isDirectory)
    {
        var name = Path.GetFileName(path);
        if (isDirectory)
            return name;
        var ext = Path.GetExtension(name);
        if (ext.Equals(".lnk", StringComparison.OrdinalIgnoreCase) ||
            ext.Equals(".url", StringComparison.OrdinalIgnoreCase))
            return Path.GetFileNameWithoutExtension(name);
        return name;
    }
}
