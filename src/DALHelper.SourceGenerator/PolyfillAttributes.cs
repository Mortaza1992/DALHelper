// netstandard2.0 (required for Roslyn source generator projects, since the generator runs
// inside the compiler's own process) predates C# 9 records / init-only setters at the BCL
// level. The compiler only needs these marker types to *exist* somewhere visible to the
// compilation - their contents are irrelevant - so defining them locally is the standard,
// widely-used way to unlock 'record' and 'init' syntax in a netstandard2.0 project. This
// does not affect consumers: it is purely a compile-time-only, internal detail of this
// generator project and never ships as a runtime dependency to anyone referencing it.

#if !NET5_0_OR_GREATER
namespace System.Runtime.CompilerServices
{
    internal static class IsExternalInit
    {
    }
}
#endif
