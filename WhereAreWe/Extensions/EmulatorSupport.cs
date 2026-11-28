using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;

namespace WhereAreWe.Extended
{
    public static class EmulatorSupport
    {
        public static bool SameMapNote(string oldText,string newText,string oldSymbol,string newSymbol,
            System.Drawing.Color oldColor,System.Drawing.Color newColor)
        {
            return String.Equals(oldText,newText,StringComparison.Ordinal)&&
                String.Equals(oldSymbol,newSymbol,StringComparison.Ordinal)&&oldColor.ToArgb()==newColor.ToArgb();
        }
        // Deliberately excludes ScummVM: its engine objects are not DOS memory.
        public static Process[] Discover(string requested, string configured, string secondary)
        {
            var names = Names(requested, configured, secondary);
            var result = new List<Process>();
            var seen = new HashSet<int>();
            foreach (string name in names)
            {
                foreach (Process p in Process.GetProcessesByName(name))
                {
                    if (seen.Add(p.Id)) result.Add(p);
                    else p.Dispose();
                }
            }
            return result.Count == 0 ? null : result.ToArray();
        }

        public static string[] Names(string requested, string configured, string secondary)
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string value in new[] { requested, configured, secondary, "dosbox", "dosbox-x", "dosbox-staging", "dosbox-ece" })
            {
                if (String.IsNullOrWhiteSpace(value)) continue;
                string name = Path.GetFileNameWithoutExtension(value.Trim());
                if (name.Equals("scummvm", StringComparison.OrdinalIgnoreCase)) continue;
                names.Add(name); names.Add(name + "_debug"); names.Add(name + "_x64"); names.Add(name + "_with_debugger");
            }
            var result = new string[names.Count]; names.CopyTo(result); return result;
        }

        public static int FindBytes(byte[] source, int length, byte[] search, int start)
        {
            if (source == null || search == null || search.Length == 0 || start < 0) return -1;
            int end = Math.Min(length, source.Length) - search.Length;
            for (int i = start; i <= end; ++i)
            {
                int j = 0;
                while (j < search.Length && source[i+j] == search[j]) ++j;
                if (j == search.Length) return i;
            }
            return -1;
        }

        public static string WindowClass(string configured)
        {
            return configured == "^SDL_App$" ? "^(SDL_App|SDL2|SDL3).*$" : configured;
        }
        public static string WindowCaption(string configured)
        {
            return configured == "^DOSBox [S0]" || configured == "^DOSBox [SE0]" ? "(?i)^DOSBox(?:[ -]|$)" : configured;
        }
        public static bool MatchTitle(string title, string pattern)
        {
            if (Regex.IsMatch(title,pattern)) return true;
            var stock = Regex.Match(pattern,@"^ +([A-Z0-9]+)\$\| +\1 $");
            return stock.Success && Regex.IsMatch(title,@"(?i)\b"+Regex.Escape(stock.Groups[1].Value)+@"\b");
        }
    }
}
