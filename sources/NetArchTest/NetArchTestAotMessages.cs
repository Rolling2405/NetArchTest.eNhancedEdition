namespace NetArchTest.Rules
{
    /// <summary>
    /// Centralized AOT/trim warning messages used by <see cref="System.Diagnostics.CodeAnalysis.RequiresUnreferencedCodeAttribute"/>
    /// and <see cref="System.Diagnostics.CodeAnalysis.RequiresDynamicCodeAttribute"/> annotations.
    /// </summary>
    /// <remarks>
    /// Annotations are gated by <c>#if NET10_0_OR_GREATER</c>; netstandard2.0 consumers see no behavioral or
    /// public-surface change. Tier definitions (kept in sync with PR description):
    /// <list type="bullet">
    /// <item><description><c>DependencySearch</c> — methods that flow through <c>TypeParser</c>'s private reflection into Mono.Cecil.</description></item>
    /// </list>
    /// </remarks>
    internal static class NetArchTestAotMessages
    {
        public const string DependencySearch =
            "Dependency-search rules use private reflection into Mono.Cecil internals via TypeParser " +
            "and may behave incorrectly under trimming or NativeAOT.";
    }
}
