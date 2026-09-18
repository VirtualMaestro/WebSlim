using System.Collections.Generic;

namespace WebSlim.BuildLevers.Levers
{
    /// <summary>
    /// The scenes L5 would act on. A seam, so the tests state the scene situation directly instead
    /// of creating and opening real scenes.
    /// </summary>
    internal interface ISceneInspection
    {
        IReadOnlyList<SceneFacts> EnabledScenes();
    }
}
