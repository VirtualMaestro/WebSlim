using System;
using System.Reflection;

namespace WebSlim.BuildLevers.BuildReportTool
{
    /// <summary>
    /// The Build Report Tool API, reached by reflection rather than by an assembly reference.
    /// <para>
    /// A hard reference here deadlocks the project. The gate on this assembly is a scripting
    /// define written by <c>BrtDetector</c> at <c>InitializeOnLoad</c>, and defines are one
    /// compile behind the assets: remove <c>Assets/BuildReport/</c> and the next compile still has
    /// <c>WEBSLIM_BRT</c> set, so this assembly is compiled, its reference does not resolve, and
    /// compilation fails — measured, 30 errors. <c>InitializeOnLoad</c> does not run when
    /// compilation fails, so the detector never gets to remove the define and the project cannot
    /// recover on its own.
    /// </para>
    /// <para>
    /// With no reference, a stale define costs one log line instead. This is the fallback the
    /// plan named for exactly this case.
    /// </para>
    /// </summary>
    internal static class BrtApi
    {
        private const string Assembly = "BuildReportTool";

        private static readonly Type Options = Type.GetType($"BuildReportTool.Options, {Assembly}");
        private static readonly Type Generator = Type.GetType($"BuildReportTool.ReportGenerator, {Assembly}");
        private static readonly Type Util = Type.GetType($"BuildReportTool.Util, {Assembly}");

        /// <summary>False when the asset is gone but the scripting define has not caught up yet.</summary>
        public static bool IsAvailable => Options != null && Generator != null && Util != null;

        public static string EditorLogOverridePath
        {
            set => _Property(Options, "EditorLogOverridePath").SetValue(null, value);
        }

        public static string BuildReportCustomOutputPath
        {
            set => _Property(Options, "BuildReportCustomOutputPath").SetValue(null, value);
        }

        public static int SaveType
        {
            set => _Property(Options, "SaveType").SetValue(null, value);
        }

        public static int SaveTypeCustom =>
            (int)_Field(Options, "SAVE_TYPE_CUSTOM").GetValue(null);

        public static bool DoesEditorLogHaveBuildInfo(string editorLogPath) =>
            (bool)_Method(Generator, "DoesEditorLogHaveBuildInfo", typeof(string))
                .Invoke(null, new object[] { editorLogPath });

        public static string CreateReport(string editorLogPath, string savePath) =>
            (string)_Method(Generator, "CreateReport", typeof(string), typeof(string))
                .Invoke(null, new object[] { editorLogPath, savePath });

        public static void SaveGetBuildReportNow() => _Invoke(Util, "SaveGetBuildReportNow");

        public static void SaveBuildTime() => _Invoke(Util, "SaveBuildTime");

        public static void SaveBuildTimeDuration() => _Invoke(Util, "SaveBuildTimeDuration");

        private static void _Invoke(Type type, string name) =>
            _Method(type, name).Invoke(null, Array.Empty<object>());

        private static PropertyInfo _Property(Type type, string name)
        {
            var property = type?.GetProperty(name, BindingFlags.Public | BindingFlags.Static);

            if (property == null)
                throw new MissingMemberException(
                    $"Build Report Tool has no static property '{name}'. The installed version is " +
                    "not the one this adapter was written against.");

            return property;
        }

        private static FieldInfo _Field(Type type, string name)
        {
            var field = type?.GetField(name, BindingFlags.Public | BindingFlags.Static);

            if (field == null)
                throw new MissingMemberException(
                    $"Build Report Tool has no static field '{name}'. The installed version is not " +
                    "the one this adapter was written against.");

            return field;
        }

        private static MethodInfo _Method(Type type, string name, params Type[] parameters)
        {
            var method = type?.GetMethod(name, BindingFlags.Public | BindingFlags.Static, null,
                parameters, null);

            if (method == null)
                throw new MissingMemberException(
                    $"Build Report Tool has no static method '{name}({string.Join(", ", Array.ConvertAll(parameters, p => p.Name))})'. " +
                    "The installed version is not the one this adapter was written against.");

            return method;
        }
    }
}
