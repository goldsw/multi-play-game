using System;

namespace MushroomSurvival
{
    // PlayerPrefs key names. Development players started with --wallet-profile <name> keep separate saves, so
    // several local test peers neither share one value nor touch the real one.
    public static class LocalSaveKey
    {
        public static string For(string name)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            var arguments = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(arguments, "--wallet-profile");
            if (at >= 0 && at + 1 < arguments.Length)
                return name + "." + arguments[at + 1];
#endif
            return name;
        }
    }
}
