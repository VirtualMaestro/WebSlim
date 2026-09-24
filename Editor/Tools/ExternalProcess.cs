using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEngine;
using WebSlim.BuildLevers.Core;

namespace WebSlim.BuildLevers.Tools
{
    /// <summary>
    /// Runs one of the command-line tools that ship with the editor's Web module, and says so when it
    /// fails. A tool that exits non-zero is logged as an error with its stderr and reported as
    /// <c>false</c>; the caller decides whether that fails the step or only skips it.
    /// </summary>
    public static class ExternalProcess
    {
        public static bool Run(string exe, string arguments, WebSlimLog log, string tag)
        {
            var info = new ProcessStartInfo(exe, arguments)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardError = true,
                RedirectStandardOutput = true
            };

            using (var process = Process.Start(info))
            {
                // Both streams are drained, one of them asynchronously: a tool that fills the other
                // pipe's buffer would otherwise block forever on a synchronous read.
                var output = process.StandardOutput.ReadToEndAsync();
                var error = process.StandardError.ReadToEnd();
                process.WaitForExit();
                output.Wait();

                if (process.ExitCode == 0)
                    return true;

                log.Error($"{tag}: '{Path.GetFileName(exe)} {arguments}' exited {process.ExitCode}: " +
                    $"{error.Trim()} {output.Result.Trim()}");
                return false;
            }
        }

        /// <summary>A tool under the Web module's <c>BuildTools</c> folder, with the host's executable suffix.</summary>
        public static string WebBuildTool(params string[] relative)
        {
            var path = Path.Combine(BuildPipeline.GetPlaybackEngineDirectory(BuildTarget.WebGL, BuildOptions.None),
                "BuildTools");

            foreach (var part in relative)
                path = Path.Combine(path, part);

            return Application.platform == RuntimePlatform.WindowsEditor ? path + ".exe" : path;
        }

        /// <summary>The folder name the Web module uses for the editor's host platform.</summary>
        public static string HostFolder =>
            Application.platform switch
            {
                RuntimePlatform.WindowsEditor => "win_x86_64",
                RuntimePlatform.OSXEditor => "macos",
                _ => "linux_x86_64"
            };
    }
}
