namespace NetArchTest.Dependencies.DataStructures
{
    using System;
    using System.Collections.Generic;
#if NET10_0_OR_GREATER
    using System.Diagnostics.CodeAnalysis;
#endif
    using System.Diagnostics;
    using System.Text;
    using Mono.Cecil;
#if NET10_0_OR_GREATER
    using NetArchTest.Rules;
#endif
#if NET8_0_OR_GREATER
    using System.Buffers;
    using System.Collections.Frozen;
#endif
#if NET9_0_OR_GREATER
    using System.Runtime.InteropServices;
#endif
   

    /// <summary>
    /// Holds tree structure of full names; child nodes of each parent are indexed for optimal time of search.
    /// </summary>
    /// <example>
    /// The sequence {"System.Linq", "System.Object", "System", "System.Collections.Generic", "NetArchTest.TestStructure.Dependencies.Examples"}
    /// produces the tree
    /// ""
    /// |- "NetArchTest"
    /// |  |- "TestStructure"
    /// |     |- "Dependencies"
    /// |        |- "Examples" (terminated)
    /// |
    /// |- "System" (terminated)
    ///    |- "Collections"
    ///    |  |- "Generic" (terminated)
    ///    |
    ///    |- "Linq" (terminated)
    ///    |- "Object" (terminated)
    /// </example>
    /// <remarks>
    /// In the example above the flag "terminated" means that marked name is presented in the sequence the tree is built for.
    /// Despite of the fact that the namespace "System" takes over its descendants "Linq", "Object" and "Collections.Generic"
    /// all of them are presented in the tree. For dependency search it provides the same results as original implementation
    /// based on the String.StartsWith(...) does.
    /// </remarks>
    internal class NamespaceTree : ISearchTree
    {
        [DebuggerDisplay("Node (nodes : {Nodes.Count})")]
        private sealed class Node
        {
#if NET8_0_OR_GREATER
            private Dictionary<string, Node> _mutableNodes = new Dictionary<string, Node>(StringComparer.Ordinal);
            private FrozenDictionary<string, Node> _frozenNodes;

            private IReadOnlyDictionary<string, Node> Nodes =>
                (IReadOnlyDictionary<string, Node>)_frozenNodes ?? _mutableNodes;

            internal void Freeze()
            {
                _frozenNodes = _mutableNodes.ToFrozenDictionary(StringComparer.Ordinal);
                _mutableNodes = null;
                foreach (var child in _frozenNodes.Values)
                    child.Freeze();
            }
#else
            /// <summary> Maps child namespace to its root node. </summary>
            private Dictionary<string, Node> Nodes { get; } = new Dictionary<string, Node>();
#endif
                        
            public bool IsTerminated
            {
                get; private set;
            }
            /// <summary>Returns full path from root to terminated node. Only available on terminated node.</summary>
            public string FullName
            {
                get; private set;
            }

            /// <summary>
            /// Adds new child node with given name or returns existing one.
            /// </summary>
            /// <param name="name">Name of child node.</param>
            /// <returns>Child node with given name.</returns>
            public Node GetOrAddNode(string name)
            {
                name = NormalizeString(name);

#if NET8_0_OR_GREATER
                Debug.Assert(_mutableNodes != null, "GetOrAddNode called after Freeze()");
#if NET9_0_OR_GREATER
                ref Node value = ref CollectionsMarshal.GetValueRefOrAddDefault(_mutableNodes, name, out bool exists);
                if (!exists) value = new Node();
                return value;
#else
                // NET8_0_OR_GREATER but not NET9_0_OR_GREATER: standard insert on mutable dict.
                if (!_mutableNodes.TryGetValue(name, out var result))
                {
                    result = new Node();
                    _mutableNodes.Add(name, result);
                }
                return result;
#endif
#else
                Node result;
                if (!Nodes.TryGetValue(name, out result))
                {
                    result = new Node();
                    Nodes.Add(name, result);
                }
                return result;
#endif
            }

            /// <summary>
            /// Checks whether child node with given name exists and returns it.
            /// </summary>
            /// <param name="name">Name of child node of interest.</param>
            /// <param name="node">Child node with given name, if it exists; otherwise, null.</param>
            /// <returns>True, if child node with given name exists; otherwise, false.</returns>
            public bool TryGetNode(string name, out Node node)
            {
                name = NormalizeString(name);
#if NET8_0_OR_GREATER
                if (_frozenNodes != null)
                    return _frozenNodes.TryGetValue(name, out node);
                return _mutableNodes.TryGetValue(name, out node);
#else
                return Nodes.TryGetValue(name, out node) && node != null;
#endif
            }

#if NET9_0_OR_GREATER
            // Zero-allocation span-based lookup. Only valid after Freeze().
            // Callers must ensure the segment is NFC-normalized (true for all
            // .NET assembly type names, which are ASCII alphanumeric).
            public bool TryGetNode(ReadOnlySpan<char> name, out Node node)
            {
                if (_frozenNodes != null)
                {
                    var lookup = _frozenNodes.GetAlternateLookup<ReadOnlySpan<char>>();
                    return lookup.TryGetValue(name, out node);
                }
                // Fallback during build phase (should not be reached in practice).
                return TryGetNode(name.ToString(), out node);
            }
#endif
                       
            public void Terminate(string fullName)
            {
                IsTerminated = true;
                FullName = fullName;
            }

            private static string NormalizeString(string str)
            {
                // IsNormalized() is allocation-free; Normalize() always allocates.
                // .NET type names are virtually always already NFC (ASCII alphanumeric).
                return str.IsNormalized(NormalizationForm.FormC) ? str : str.Normalize(NormalizationForm.FormC);
            }
        }

        /// <summary> Holds the root for the namespace tree. </summary>
        private readonly Node _root = new Node();

        private static readonly char[] _namespaceSeparators = new char[] { '.', ':', '/', '+' };

#if NET8_0_OR_GREATER
        private static readonly SearchValues<char> _namespaceSeparatorValues = SearchValues.Create(".:/+");
#endif

        /// <summary>
        /// Initially fills the tree with given names.
        /// </summary>
        /// <param name="fullNames">Sequence of full names.</param>
        /// <param name="parseNames">if names should be parsed by mono parser</param>
        public NamespaceTree(IEnumerable<string> fullNames, bool parseNames = false)
        {
            foreach (string fullName in fullNames)
            {
                Add(fullName, parseNames);
            }
#if NET8_0_OR_GREATER
            _root.Freeze();
#endif
        }

        /// <summary>
        /// Splits full name into subnamespaces and adds corresponding nodes to the tree.
        /// </summary>
        /// <param name="fullName">Can be empty, but not null.</param>
        /// <param name="parseNames">if names should be parsed by mono parser</param>
#if NET10_0_OR_GREATER
        [UnconditionalSuppressMessage("Trim analysis", "IL2026",
            Justification = "ParseTokensRequiringReflection is only invoked when parseNames=true; Tier 1 callers pass false.")]
        [UnconditionalSuppressMessage("AOT analysis", "IL3050",
            Justification = "ParseTokensRequiringReflection is only invoked when parseNames=true; Tier 1 callers pass false.")]
#endif
        private void Add(string fullName, bool parseNames)
        {
            if (fullName == null)
            {
                throw new ArgumentNullException(nameof(fullName));
            }

            var deepestNode = _root;
            var tokens = parseNames
                ? ParseTokensRequiringReflection(fullName)
                : new[] { fullName };
            foreach (var token in tokens)
            {              
                int subnameEndIndex = -1;
                while (subnameEndIndex != token.Length)
                {
                    int subnameStartIndex = subnameEndIndex + 1;
                    subnameEndIndex = GetSubnameEndIndex(token, subnameStartIndex);

                    deepestNode = deepestNode.GetOrAddNode(token.Substring(subnameStartIndex, subnameEndIndex - subnameStartIndex));
                }
            }
            if (!deepestNode.IsTerminated)
            {
                deepestNode.Terminate(fullName);
                TerminatedNodesCount++;
            }
        }

        /// <summary>
        /// Extracted parse path that flows through <see cref="TypeParser"/>'s private reflection
        /// into Mono.Cecil internals. Isolated into its own method so the trim analyzer attributes
        /// it correctly, and so the <c>parseNames=false</c> branch in <see cref="Add"/> remains
        /// trim-/AOT-clean (the analyzer can't follow the conditional otherwise).
        /// </summary>
#if NET10_0_OR_GREATER
        [RequiresUnreferencedCode(NetArchTestAotMessages.DependencySearch)]
        [RequiresDynamicCode(NetArchTestAotMessages.DependencySearch)]
#endif
        private static IEnumerable<string> ParseTokensRequiringReflection(string fullName)
        {
            return TypeParser.Parse(fullName, parseNames: true);
        }

        /// <summary> Count of terminated nodes in the tree. </summary>
        public int TerminatedNodesCount { get; private set; } = 0;

        /// <summary>
        /// Retrieves the sequence of all matching names for given full name.
        /// A name matches some full name, if its node is terminated and whole path from tree root to that node
        /// builds the chain of namespaces in the full name.
        /// </summary>
        /// <param name="fullName">Full name to search matching names for.</param>
        /// <returns>Sequence of all matching names.</returns>
        /// <example>
        /// If the tree contains "System.Collections" and "System.Collections.IList", both are returned
        /// for the full name "System.Collections.IList".
        /// </example>
        public IEnumerable<string> GetAllMatchingNames(string fullName)
        {
            var deepestNode = _root;

#if NET9_0_OR_GREATER
            // SearchValues<char> SIMD scan via implicit string→span in GetSubnameEndIndex.
            // Span is passed inline as a method argument — not stored as a local — so it is
            // safe across yield boundaries (CS4007 only fires on *local* ref-struct variables).
            int subnameEndIndex = -1;
            while (subnameEndIndex != fullName.Length)
            {
                int subnameStartIndex = subnameEndIndex + 1;
                subnameEndIndex = GetSubnameEndIndex(fullName, subnameStartIndex);
                if (!deepestNode.TryGetNode(fullName.AsSpan(subnameStartIndex, subnameEndIndex - subnameStartIndex), out deepestNode))
                {
                    yield break;
                }
                if (deepestNode.IsTerminated)
                {
                    yield return deepestNode.FullName;
                }
            }
#else
            int subnameEndIndex = -1;
            while (subnameEndIndex != fullName.Length)
            {
                int subnameStartIndex = subnameEndIndex + 1;
                subnameEndIndex = GetSubnameEndIndex(fullName, subnameStartIndex);

                string name = fullName.Substring(subnameStartIndex, subnameEndIndex - subnameStartIndex);
                if (!deepestNode.TryGetNode(name, out deepestNode))
                {
                    yield break;
                }

                if (deepestNode.IsTerminated)
                {                  
                    yield return deepestNode.FullName;                    
                }
            }
#endif
        }

        public IEnumerable<string> GetAllMatchingNames(TypeReference reference)
        {
            var deepestNode = _root;
           
            foreach (var token in GetTokens(reference))
            {
                int subnameEndIndex = -1;
                while (subnameEndIndex != token.Length)
                {
                    int subnameStartIndex = subnameEndIndex + 1;
                    subnameEndIndex = GetSubnameEndIndex(token, subnameStartIndex);

#if NET9_0_OR_GREATER
                    // Inline span avoids Substring allocation and the NormalizeString check.
                    // Not stored as a local — safe across yield boundaries (CS4007).
                    if (!deepestNode.TryGetNode(token.AsSpan(subnameStartIndex, subnameEndIndex - subnameStartIndex), out deepestNode))
#else
                    string name = token.Substring(subnameStartIndex, subnameEndIndex - subnameStartIndex);
                    if (!deepestNode.TryGetNode(name, out deepestNode))
#endif
                    {
                        yield break;
                    }

                    if (deepestNode.IsTerminated)
                    {
                        yield return deepestNode.FullName;
                    }
                }
            }
        }

        /// <summary>
        /// Recursively extracts every part from type full name
        /// </summary>      
        private IEnumerable<string> GetTokens(TypeReference reference)
        {
            if ((reference.IsArray == false) && (reference.IsByReference == false) && (reference.IsPointer == false))
            {
                var @namespace = reference.GetNamespace();
                if (!string.IsNullOrEmpty(@namespace))
                {
                    yield return @namespace;
                }
                yield return reference.Name;
            }
            else
            {
                var referenceAsTypeSpecification = reference as TypeSpecification;
                foreach (var token in GetTokens(referenceAsTypeSpecification.ElementType))
                {
                    yield return token;
                }
                if (reference.IsByReference)
                {
                    yield return "&";
                }
                if (reference.IsPointer)
                {
                    yield return "*";
                }
                if (reference.IsArray)
                {
                    var referenceAsArrayType = reference as ArrayType;
                    yield return referenceAsArrayType.Rank == 1 ? "[]" : "[,]";
                }
            }

            if (reference.IsGenericInstance)
            {                
                var referenceAsGenericInstance = reference as GenericInstanceType;
                if (referenceAsGenericInstance.HasGenericArguments)
                {
                    yield return "<";
                    for (int i = 0; i < referenceAsGenericInstance.GenericArguments.Count; i++)
                    {
                        foreach (var token in GetTokens(referenceAsGenericInstance.GenericArguments[i]))
                        {
                            yield return token;                            
                        }
                        yield return ",";
                    }
                }
            }
            
        }

#if NET8_0_OR_GREATER
        private static int GetSubnameEndIndex(ReadOnlySpan<char> namespaceFullName, int subnameStartIndex)
        {
            int idx = namespaceFullName.Slice(subnameStartIndex).IndexOfAny(_namespaceSeparatorValues);
            return idx < 0 ? namespaceFullName.Length : subnameStartIndex + idx;
        }
#else
        private static int GetSubnameEndIndex(string namespaceFullName, int subnameStartIndex)
        {
            int nextSeparatorIndex = namespaceFullName.IndexOfAny(_namespaceSeparators, subnameStartIndex);
            if (nextSeparatorIndex < 0)
            {
                nextSeparatorIndex = namespaceFullName.Length;
            }

            return nextSeparatorIndex;
        }
#endif
    }
}