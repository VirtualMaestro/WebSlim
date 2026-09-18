using System;
using System.Collections.Generic;
using WebSlim.BuildLevers.Core;
using WebSlim.BuildLevers.Guard;

namespace WebSlim.BuildLevers.Tests
{
    /// <summary>
    /// A lever whose every answer is set by the test. Declared in the test assembly rather than
    /// inside a test method because <c>TypeCache</c> cannot see a type declared in a method — the
    /// tests inject it through <c>LeverRunner</c>'s internal overloads instead of relying on
    /// discovery.
    /// </summary>
    internal sealed class FakeLever : IWebSlimLever
    {
        public FakeLever(string id, LeverOutcome outcome = LeverOutcome.Applied)
        {
            Id = id;
            Title = id + " (fake)";
            Outcome = outcome;
            Denied = new List<DenyListEntry> { new DenyListEntry($"Assets/{id}.asset", id, "fake") };
        }

        public string Id { get; }
        public string Title { get; }
        public int Order { get; set; }
        public bool Supported { get; set; } = true;
        public LeverOutcome Outcome { get; set; }
        public Exception ThrowOnApply { get; set; }
        public List<DenyListEntry> Denied { get; set; }
        public bool WasApplied { get; private set; }

        public bool IsSupported(WebSlimContext context) => Supported;

        public IEnumerable<DenyListEntry> ExpectedAbsent(WebSlimContext context) => Denied;

        public LeverOutcome Apply(WebSlimContext context)
        {
            WasApplied = true;

            if (ThrowOnApply != null)
                throw ThrowOnApply;

            return Outcome;
        }
    }
}
