using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace WebSlim.BuildLevers.Levers
{
    /// <summary>
    /// The three text rewrites L11 applies for the length of a build. Text in, text out, no Unity
    /// API, so each one is tested on its own.
    /// <para>
    /// The mechanism is the one of <c>media.lightside.lean</c> 2.2.1 (MIT, LightSide): its
    /// <c>UIToolkitDefines</c> and <c>LinkerRootTrimmer</c>. The Input System rewrite is not in
    /// that package; it was found on the reference project, where the build does not compile
    /// without it.
    /// </para>
    /// </summary>
    internal static class UiToolkitRewrites
    {
        internal const string ModulePackage = "com.unity.modules.uielements";

        private const string Entry = @"\{[^{}]*""name""\s*:\s*""com\.unity\.modules\.uielements""[^{}]*\}";

        private static readonly Regex Entries = new Regex(@",\s*" + Entry + "|" + Entry + @"\s*,?");

        private static readonly Regex EditorOnly = new Regex(@"""includePlatforms""\s*:\s*\[\s*""Editor""\s*\]");

        // The values of UnityEngine.UIElements.PointerId, which are part of its public contract.
        private static readonly (string Name, string Value)[] PointerIds =
        {
            ("mousePointerId", "0"),
            ("touchPointerIdBase", "1"),
            ("touchPointerCount", "20"),
            ("penPointerIdBase", "21"),
            ("penPointerCount", "2")
        };

        private static readonly Regex PointerId = new Regex(
            @"(?:UnityEngine\.)?UIElements\.PointerId\.(" +
            string.Join("|", PointerIds.Select(id => id.Name)) + @")\b");

        /// <summary>
        /// Removes every <c>versionDefines</c> entry that names the UI Toolkit module, so the define
        /// it would set is not set and the code behind it is not compiled. An editor-only asmdef is
        /// returned unchanged: it never reaches the player.
        /// </summary>
        internal static string RemoveModuleVersionDefines(string asmdefJson, out int removed)
        {
            removed = 0;

            if (string.IsNullOrEmpty(asmdefJson) || EditorOnly.IsMatch(asmdefJson))
                return asmdefJson;

            var count = 0;
            var result = Entries.Replace(asmdefJson, _ =>
            {
                count++;
                return string.Empty;
            });

            removed = count;
            return result;
        }

        /// <summary>
        /// Replaces the <c>UIElements.PointerId</c> constants with their integer values. These are
        /// the only uses of UI Toolkit in the Input System's player code (1.20.1: seven of them).
        /// </summary>
        internal static string ReplacePointerIdConstants(string source, out int replaced)
        {
            replaced = 0;

            if (string.IsNullOrEmpty(source))
                return source;

            var count = 0;
            var result = PointerId.Replace(source, match =>
            {
                count++;
                return PointerIds.First(id => id.Name == match.Groups[1].Value).Value;
            });

            replaced = count;
            return result;
        }

        /// <summary>
        /// Removes every <c>&lt;assembly fullname="..."&gt;</c> element for one assembly from a
        /// linker XML. Text that is not XML is returned unchanged.
        /// </summary>
        internal static string RemoveAssemblyFromLinkXml(string xml, string assemblyName, out int removed)
        {
            removed = 0;

            if (string.IsNullOrWhiteSpace(xml))
                return xml;

            XDocument document;

            try
            {
                document = XDocument.Parse(xml);
            }
            catch (System.Xml.XmlException)
            {
                return xml;
            }

            var roots = document.Root == null
                ? new XElement[0]
                : document.Root.Elements("assembly")
                    .Where(element => (string)element.Attribute("fullname") == assemblyName)
                    .ToArray();

            if (roots.Length == 0)
                return xml;

            foreach (var root in roots)
                root.Remove();

            removed = roots.Length;
            return document.ToString();
        }
    }
}
