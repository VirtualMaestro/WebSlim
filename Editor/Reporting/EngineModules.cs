using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor.Build.Reporting;

namespace WebSlim.BuildLevers.Reporting
{
    /// <summary>
    /// The engine modules a build links, and why, from the build's own stripping info.
    /// <para>
    /// "Why is this module in my build" was one of the two questions that found most of the lever
    /// catalogue, and it used to be answered by hand. On the reference 2D project it showed UI
    /// Toolkit (1.32 MB of managed code before the strip) held by four native classes, and pulling
    /// IMGUI, InputForUI, TextCoreTextEngine and part of Physics in after it.
    /// </para>
    /// </summary>
    public static class EngineModules
    {
        public sealed class Module
        {
            public Module(string name, IReadOnlyList<string> reasons)
            {
                Name = name;
                Reasons = reasons;
            }

            public string Name { get; }

            public IReadOnlyList<string> Reasons { get; }
        }

        /// <summary>Empty when the build has no stripping info: engine code stripping off, or a platform without it.</summary>
        public static IReadOnlyList<Module> From(BuildReport report)
        {
            var info = report?.strippingInfo;

            if (info == null)
                return new Module[0];

            return info.includedModules
                .OrderBy(name => name)
                .Select(name => new Module(name, info.GetReasonsForIncluding(name).ToList()))
                .ToList();
        }

        /// <summary>The included modules missing from <paramref name="allowed"/>. An empty allowlist allows everything.</summary>
        public static IReadOnlyList<string> NotAllowed(IEnumerable<string> included, IReadOnlyList<string> allowed)
        {
            if (allowed == null || allowed.Count == 0)
                return new string[0];

            return included.Where(name => allowed.Contains(name) == false).ToList();
        }

        internal static void Append(StringBuilder text, IReadOnlyList<Module> modules)
        {
            text.AppendLine($"## Engine modules — {modules.Count} included");
            text.AppendLine();

            if (modules.Count == 0)
            {
                text.AppendLine("This build has no stripping info (engine code stripping off, or a platform without it).");
                text.AppendLine();
                return;
            }

            text.AppendLine("Each module with the reasons the build gives for keeping it. A reason naming " +
                "another module (\"Required by … Module\") means removing that one removes this one too.");
            text.AppendLine();
            text.AppendLine("| Module | Why it is included |");
            text.AppendLine("|---|---|");

            foreach (var module in modules)
            {
                var reasons = module.Reasons.Count == 0
                    ? "—"
                    : string.Join("; ", module.Reasons.Take(6)) +
                        (module.Reasons.Count > 6 ? $"; … {module.Reasons.Count - 6} more" : "");

                text.AppendLine($"| `{module.Name}` | {reasons.Replace("|", "\\|")} |");
            }

            text.AppendLine();
        }
    }
}
