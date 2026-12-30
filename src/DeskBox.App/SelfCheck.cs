namespace DeskBox;

internal static class SelfCheck
{
    public static int Run()
    {
        var failed = 0;
        failed += Check("folder", CategoryRules.Classify(@"C:\Desktop\Docs", true) == "folders");
        failed += Check("shortcut", CategoryRules.Classify(@"C:\Desktop\Chrome.lnk", false) == "apps");
        failed += Check("pdf", CategoryRules.Classify(@"C:\Desktop\a.PDF", false) == "docs");
        failed += Check("image", CategoryRules.Classify(@"C:\Desktop\a.png", false) == "images");
        failed += Check("zip", CategoryRules.Classify(@"C:\Desktop\a.zip", false) == "archives");
        failed += Check("unknown", CategoryRules.Classify(@"C:\Desktop\a.xyz", false) == "other");
        failed += Check("lnk name", CategoryRules.DisplayName(@"C:\Desktop\微信.lnk", false) == "微信");
        failed += Check("folder name", CategoryRules.DisplayName(@"C:\Desktop\资料", true) == "资料");

        var summary = failed == 0 ? "SELF-CHECK PASS" : $"SELF-CHECK FAIL ({failed})";
        Console.WriteLine(summary);
        File.WriteAllText(Path.Combine(Path.GetTempPath(), "deskbox-self-check.txt"), summary);
        return failed == 0 ? 0 : 1;
    }

    private static int Check(string name, bool ok)
    {
        Console.WriteLine((ok ? "PASS " : "FAIL ") + name);
        return ok ? 0 : 1;
    }
}
