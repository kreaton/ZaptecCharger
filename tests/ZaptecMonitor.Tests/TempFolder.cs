namespace ZaptecMonitor.Tests;

/// <summary>A folder of its own for one test, so the user's real files are never touched.</summary>
internal sealed class TempFolder : IDisposable
{
    public string Path { get; } = Directory.CreateTempSubdirectory("ZaptecMonitor.Tests-").FullName;

    public string File(string name) => System.IO.Path.Combine(Path, name);

    public void Dispose()
    {
        try { Directory.Delete(Path, recursive: true); }
        catch (IOException) { /* still in use: Windows cleans the temp folder up */ }
    }
}
