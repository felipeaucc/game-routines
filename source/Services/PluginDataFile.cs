using Playnite.SDK;
using Playnite.SDK.Data;
using System;
using System.IO;

namespace GameRoutines
{
    internal static class PluginDataFile
    {
        // A failed background write must leave the previous file readable for the next attempt.
        public static void Write(string path, object data)
        {
            var json = Serialization.ToJson(data, true);
            var temporaryPath = Path.Combine(Path.GetDirectoryName(path), Path.GetRandomFileName());
            var created = false;
            try
            {
                using (var stream = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    created = true;
                    using (var writer = new StreamWriter(stream))
                    {
                        writer.Write(json);
                        writer.Flush();
                        stream.Flush(true);
                    }
                }

                if (File.Exists(path))
                {
                    File.Replace(temporaryPath, path, null);
                }
                else
                {
                    File.Move(temporaryPath, path);
                }
                created = false;
            }
            finally
            {
                if (created)
                {
                    try
                    {
                        File.Delete(temporaryPath);
                    }
                    catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
                    {
                        LogManager.GetLogger().Warn("Could not clean up a temporary Game Routines data file.");
                    }
                }
            }
        }
    }
}
