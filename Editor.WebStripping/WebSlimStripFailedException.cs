using System;

namespace WebSlim.BuildLevers.WebStripping
{
    /// <summary>
    /// Thrown when the submodule strip did not do what it reported.
    /// <para>
    /// It exists because the stripping tool's own failure is invisible to anything that reads exit
    /// codes: it logs an error, returns <c>false</c>, and batchmode still exits 0. An exception out
    /// of an <c>-executeMethod</c> entry point is what turns that into a failed run.
    /// </para>
    /// </summary>
    public sealed class WebSlimStripFailedException : Exception
    {
        public WebSlimStripFailedException(string message) : base(message)
        {
        }
    }
}
