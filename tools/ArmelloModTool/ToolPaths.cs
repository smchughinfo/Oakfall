static class ToolPaths
{
    // AssetsTools.NET's generic Unity class-package. Set ARMELLO_MODTOOL_TPK
    // to its path, or put classdata.tpk next to the built tool.
    public static string ClassPackage =>
        Environment.GetEnvironmentVariable("ARMELLO_MODTOOL_TPK")
        ?? Path.Combine(AppContext.BaseDirectory, "classdata.tpk");

    // The game folder always comes from the caller (ARMELLO_PATH = the folder
    // containing armello.exe), never from a built-in guess.
    public static string GameDir =>
        Environment.GetEnvironmentVariable("ARMELLO_PATH")
        ?? (Environment.GetEnvironmentVariable("ARMELLO_DATA_DIR") is string d ? Path.GetDirectoryName(d.TrimEnd('\\', '/'))! : null)
        ?? throw new InvalidOperationException("Set ARMELLO_PATH to your Armello folder (the one containing armello.exe).");

    public static string DataDir =>
        Environment.GetEnvironmentVariable("ARMELLO_DATA_DIR") ?? Path.Combine(GameDir, "armello_Data");
}
