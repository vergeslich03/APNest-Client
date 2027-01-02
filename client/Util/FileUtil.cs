using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using APNestClient.ModLoader;

namespace APNestClient.Util;

// thread-safe access to text files in the mod's data directory
public static class FileUtil
{
    private static readonly ConcurrentDictionary<string, object> Locks = new();

    public static string[] Read(string fileName)
    {
        lock (LockFor(fileName))
        {
            string path = PathOf(fileName);
            return File.Exists(path) ? File.ReadAllLines(path) : System.Array.Empty<string>();
        }
    }

    public static void Write(string fileName, IEnumerable<string> lines)
    {
        lock (LockFor(fileName))
        {
            Directory.CreateDirectory(ModLoaderPaths.DataDirectory);
            File.WriteAllLines(PathOf(fileName), lines);
        }
    }

    public static void Write(string fileName, string line) => Write(fileName, new[] { line });

    public static void Delete(string fileName)
    {
        lock (LockFor(fileName))
        {
            string path = PathOf(fileName);
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    private static object LockFor(string fileName) => Locks.GetOrAdd(fileName, _ => new object());

    private static string PathOf(string fileName) => Path.Combine(ModLoaderPaths.DataDirectory, fileName);
}
