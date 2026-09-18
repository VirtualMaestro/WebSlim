using System.Runtime.CompilerServices;

// The roll-up inside PackedAssetIndex is internal because PackedAssetInfo is not publicly
// constructible, so the only way to test the aggregation is through a seam.
[assembly: InternalsVisibleTo("WebSlim.BuildLevers.Tests")]
