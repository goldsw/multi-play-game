#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.IO;
using UnityEngine;
#endif

namespace MushroomSurvival
{
    // Development convenience: several copies of the game running on one PC must not share the anonymous sign-in
    // (a room refuses the same player twice) or write the same profile file. Release builds always use the plain
    // names.
    public static class LocalInstance
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private const int MaximumInstances = 16;
        private static FileStream held;
        private static string suffix;

        // "" for the first running copy, so it keeps its saved sign-in and profile; "-2", "-3"... for the others.
        // A number is free again once its copy has quit.
        public static string Suffix => suffix ??= Claim();

        private static string Claim()
        {
            Directory.CreateDirectory(Application.persistentDataPath);
            for (int number = 1; number <= MaximumInstances; number++)
            {
                try
                {
                    held = new FileStream(Path.Combine(Application.persistentDataPath, $"instance-{number}.lock"),
                        FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose);
                    return number == 1 ? "" : "-" + number;
                }
                catch (IOException)
                {
                    // Held by another running copy.
                }
                catch (System.UnauthorizedAccessException)
                {
                    // Being deleted by a copy that is just quitting.
                }
            }
            return "-" + System.Diagnostics.Process.GetCurrentProcess().Id;
        }
#else
        public static string Suffix => "";
#endif
    }
}
