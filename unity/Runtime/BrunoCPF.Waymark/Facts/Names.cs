using System;

namespace BrunoCPF.Waymark
{
    internal static class Names
    {
        // Also catches a default id struct, whose value is null.
        public static string Require(string? value, string parameter) =>
            string.IsNullOrWhiteSpace(value)
                ? throw new ArgumentException("A name can't be empty.", parameter)
                : value!;
    }
}
