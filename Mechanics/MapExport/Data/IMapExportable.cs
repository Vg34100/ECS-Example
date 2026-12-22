namespace ECS_Base.Mechanics.MapExport.Data
{
    /// <summary>
    /// A prototype that can draw its whole playable map to image files without a window
    /// (<c>ECS-Base.exe &lt;config&gt; --export-map &lt;dir&gt;</c>). Returns the files written.
    /// </summary>
    public interface IMapExportable
    {
        string[] ExportMap(string directory);
    }
}
