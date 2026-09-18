using System;
using System.Collections.Generic;
using System.Linq;

namespace WebSlim.BuildLevers.Levers
{
    /// <summary>
    /// A submodule profiling report: which engine submodules the instrumented build actually
    /// reached. The overlay writes <c>{ "submodules": { "&lt;name&gt;": &lt;used&gt; }, ... }</c>.
    /// <para>
    /// Parsed by hand rather than with a JSON library because the core assembly references nothing —
    /// that is what lets the package install into a bare project. The shape is two levels deep and
    /// fully known, so a scanner is enough.
    /// </para>
    /// </summary>
    public sealed class SubmoduleProfile
    {
        private readonly Dictionary<string, bool> _submodules;

        private SubmoduleProfile(Dictionary<string, bool> submodules) => _submodules = submodules;

        public IReadOnlyDictionary<string, bool> Submodules => _submodules;

        public IReadOnlyList<string> Unused => _submodules
            .Where(entry => entry.Value == false)
            .Select(entry => entry.Key)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();

        public int UsedCount => _submodules.Count(entry => entry.Value);

        /// <summary>Null when the text is not a submodule profiling report.</summary>
        public static SubmoduleProfile Parse(string json)
        {
            if (string.IsNullOrEmpty(json))
                return null;

            var at = json.IndexOf("\"submodules\"", StringComparison.Ordinal);

            if (at < 0)
                return null;

            var open = json.IndexOf('{', at);

            if (open < 0)
                return null;

            var close = _MatchingBrace(json, open);

            if (close < 0)
                return null;

            var submodules = new Dictionary<string, bool>(StringComparer.Ordinal);
            var body = json.Substring(open + 1, close - open - 1);

            foreach (var entry in body.Split(','))
            {
                var colon = entry.IndexOf(':');

                if (colon < 0)
                    continue;

                var name = entry.Substring(0, colon).Trim().Trim('"');
                var value = entry.Substring(colon + 1).Trim();

                if (name.Length == 0)
                    continue;

                if (value.StartsWith("true", StringComparison.OrdinalIgnoreCase))
                    submodules[name] = true;
                else if (value.StartsWith("false", StringComparison.OrdinalIgnoreCase))
                    submodules[name] = false;
            }

            return submodules.Count == 0 ? null : new SubmoduleProfile(submodules);
        }

        /// <summary>
        /// No overlap at all between a profile and the tool's current submodule list is the
        /// signature of a cross-version replay, which strips the wrong things and says nothing.
        /// </summary>
        public bool OverlapsWith(IEnumerable<string> knownSubmodules) =>
            knownSubmodules != null &&
            knownSubmodules.Any(name => _submodules.ContainsKey(name));

        private static int _MatchingBrace(string text, int open)
        {
            var depth = 0;

            for (var i = open; i < text.Length; i++)
            {
                if (text[i] == '{')
                    depth++;
                else if (text[i] == '}' && --depth == 0)
                    return i;
            }

            return -1;
        }
    }
}
