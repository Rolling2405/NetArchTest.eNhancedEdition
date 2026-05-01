using System;
using System.Diagnostics;
#if NET10_0_OR_GREATER
using System.Diagnostics.CodeAnalysis;
#endif
using Mono.Cecil;
using NetArchTest.Rules;

namespace NetArchTest.Assemblies.PublicUse
{
    [DebuggerDisplay("{FullName}")]
    internal sealed class TypeContainer : IType
    {
        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        private readonly TypeDefinition _monoTypeDefinition;
        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        private readonly Lazy<Type> _reflactionType;
        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        private readonly Lazy<string> _sourceFilePath;


        public Type ReflectionType => _reflactionType.Value;
        public string FullName => _monoTypeDefinition.FullName;
        public string Name => _monoTypeDefinition.Name;
        public string Explanation { get; }
        public string SourceFilePath => _sourceFilePath.Value;


#if NET10_0_OR_GREATER
        [UnconditionalSuppressMessage("Trim analysis", "IL2026",
            Justification = "Lazy<Type> body delegates to ResolveReflectionType (annotated). Tier 1 paths never read ReflectionType.")]
        [UnconditionalSuppressMessage("AOT analysis", "IL3050",
            Justification = "Lazy<Type> body delegates to ResolveReflectionType (annotated). Tier 1 paths never read ReflectionType.")]
#endif
        internal TypeContainer(TypeDefinition monoTypeDefinition, string explanation)
        {
            _monoTypeDefinition = monoTypeDefinition;
            _reflactionType = new Lazy<Type>(() => ResolveReflectionType(_monoTypeDefinition));
            _sourceFilePath = new Lazy<string>(() => _monoTypeDefinition.GetFilePath());
            Explanation = explanation;
        }


        /// <summary>
        /// Extracted Lazy initializer body so the trim analyzer can attribute the
        /// reflection-into-Mono.Cecil call cleanly. Tier 1 paths never read
        /// <see cref="ReflectionType"/>, so this method is unreachable for AOT consumers
        /// who only use Tier 1.
        /// </summary>
#if NET10_0_OR_GREATER
        [RequiresUnreferencedCode(NetArchTestAotMessages.DependencySearch)]
        [RequiresDynamicCode(NetArchTestAotMessages.DependencySearch)]
#endif
        private static Type ResolveReflectionType(TypeDefinition monoTypeDefinition)
        {
            try
            {
                return monoTypeDefinition.ToType();
            }
            catch
            {
            }
            return null;
        }


        public static implicit operator Type(TypeContainer type)
        {
            return type.ReflectionType;
        }
    }
}