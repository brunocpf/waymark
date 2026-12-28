using System;

namespace BrunoCPF.Waymark
{
    internal static class SavedState
    {
        public static void CheckVersion(int saved, int current)
        {
            if (saved > current)
            {
                throw new ArgumentException($"The save is version {saved}, newer than this package reads ({current}).", nameof(saved));
            }
        }
    }
}
