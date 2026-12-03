namespace TUIKit.Compatibility
{
    using System.Diagnostics;

    // Bridges APIs that differ between netstandard2.0 and the modern targets.
    internal static class RuntimeCompat
    {
        // Kills the process and, where the runtime supports it, its descendants.
        internal static void KillProcessTree(Process process)
        {
#if NET8_0_OR_GREATER
            process.Kill(entireProcessTree: true);
#else
            process.Kill();
#endif
        }
    }
}
