namespace Spotlight.Indexer;

/// <summary>Deletes the index snapshots and their folder, as the uninstaller asks.</summary>
public static class DataRemoval
{
    /// <returns>Zero even when something stays, so that it never stops an uninstall.</returns>
    public static int Run(string folder)
    {
        try
        {
            // A folder someone else made, or a link, could lead this elevated process anywhere.
            if (Directory.Exists(folder) && SecureFolder.Ensure(folder))
            {
                foreach (var file in new DirectoryInfo(folder).GetFiles())
                {
                    file.Delete();
                }

                Directory.Delete(folder);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException
            or InvalidOperationException)
        {
            // The program still has to go.
        }

        return 0;
    }
}
