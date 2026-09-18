using System;
using UnityEngine;

namespace WebSlim.BuildLevers.Core
{
    /// <summary>Per-project configuration for L1, the wasm release profile.</summary>
    [Serializable]
    public sealed class WasmProfileSettings
    {
        [Tooltip("Enable wasm2023. It raises the browser floor to Chrome 91 / Firefox 89 / " +
            "Safari 16.4, so it is off until the host project asks for it.")]
        [SerializeField] private bool allowBrowserFloorRaise;

        [Tooltip("Set exception support to None. Smallest wasm, but a runtime exception kills the " +
            "player instead of being caught. This is the measured configuration.")]
        [SerializeField] private bool disableExceptions = true;

        public bool AllowBrowserFloorRaise => allowBrowserFloorRaise;

        public bool DisableExceptions => disableExceptions;
    }
}
