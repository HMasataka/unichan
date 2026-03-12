using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using Unichan.Editor.Protocol;
using UnityEditor;
using UnityEngine;

namespace Unichan.Editor.Tools
{
    /// <summary>
    /// Resolves a component type name (string) to a System.Type via a 3-phase strategy:
    /// Phase 1: Direct Type.GetType match (fully-qualified / assembly-qualified)
    /// Phase 2: TypeCache search by short name or full name, with Unity namespace priority
    /// Phase 3: Levenshtein distance suggestions for typo correction
    /// </summary>
    internal static class ComponentTypeResolver
    {
        /// <summary>
        /// Resolves the "componentType" parameter from a JObject to a System.Type.
        /// Returns (type, null) on success or (null, errorResult) on failure.
        /// </summary>
        public static (Type type, ToolResult error) Resolve(JObject arguments, string paramName = "componentType")
        {
            var token = arguments?[paramName];
            if (token == null)
            {
                return (null, CreateErrorResult($"Missing required parameter: {paramName}"));
            }

            string typeName;
            try
            {
                typeName = token.Value<string>();
            }
            catch
            {
                return (null, CreateErrorResult($"Parameter '{paramName}' must be a string"));
            }

            if (string.IsNullOrEmpty(typeName))
            {
                return (null, CreateErrorResult($"Parameter '{paramName}' must not be empty"));
            }

            var (type, error) = ResolveType(typeName);
            if (type != null)
            {
                return (type, null);
            }

            return (null, CreateErrorResult(error));
        }

        /// <summary>
        /// Resolves a type name string to a System.Type derived from Component.
        /// Returns (type, null) on success or (null, errorMessage) on failure.
        /// </summary>
        public static (Type type, string error) ResolveType(string typeName)
        {
            // Phase 1: Direct Type.GetType
            var directType = Type.GetType(typeName);
            if (directType != null)
            {
                if (typeof(Component).IsAssignableFrom(directType))
                {
                    return (directType, null);
                }

                return (null, $"'{typeName}' is not a Component type (resolved to {directType.FullName})");
            }

            // Phase 2: TypeCache search
            var allComponentTypes = TypeCache.GetTypesDerivedFrom<Component>();
            var candidates = new List<Type>();

            foreach (var t in allComponentTypes)
            {
                if (t.Name == typeName || t.FullName == typeName)
                {
                    candidates.Add(t);
                }
            }

            if (candidates.Count == 1)
            {
                return (candidates[0], null);
            }

            if (candidates.Count > 1)
            {
                // Prioritize UnityEngine / UnityEditor namespaces
                Type unityMatch = null;
                int unityMatchCount = 0;

                foreach (var c in candidates)
                {
                    var ns = c.Namespace ?? "";
                    if (ns.StartsWith("UnityEngine") || ns.StartsWith("UnityEditor"))
                    {
                        unityMatch = c;
                        unityMatchCount++;
                    }
                }

                if (unityMatchCount == 1)
                {
                    return (unityMatch, null);
                }

                // Still ambiguous -- report all candidates
                var fullNames = new List<string>();
                foreach (var c in candidates)
                {
                    fullNames.Add(c.FullName);
                }
                fullNames.Sort();
                return (null,
                    $"Ambiguous component type '{typeName}'. Candidates: {string.Join(", ", fullNames)}");
            }

            // Phase 3: Levenshtein suggestions
            var suggestions = FindSuggestions(typeName, allComponentTypes);
            if (suggestions.Count > 0)
            {
                return (null,
                    $"Unknown component type: '{typeName}'. Did you mean: {string.Join(", ", suggestions)}?");
            }

            return (null, $"Unknown component type: '{typeName}'");
        }

        private static List<string> FindSuggestions(string typeName, TypeCache.TypeCollection allTypes)
        {
            const int maxDistance = 3;
            const int maxSuggestions = 5;

            var scored = new List<(string name, int distance)>();

            foreach (var t in allTypes)
            {
                int dist = LevenshteinDistance(typeName, t.Name);
                if (dist <= maxDistance)
                {
                    scored.Add((t.Name, dist));
                }
            }

            // Sort by distance, then alphabetically
            scored.Sort((a, b) =>
            {
                int cmp = a.distance.CompareTo(b.distance);
                return cmp != 0 ? cmp : string.Compare(a.name, b.name, StringComparison.Ordinal);
            });

            // Deduplicate and take up to maxSuggestions
            var result = new List<string>();
            var seen = new HashSet<string>();
            foreach (var (name, _) in scored)
            {
                if (seen.Add(name))
                {
                    result.Add(name);
                    if (result.Count >= maxSuggestions)
                    {
                        break;
                    }
                }
            }

            return result;
        }

        /// <summary>
        /// Standard Levenshtein distance (DP, O(m*n)).
        /// </summary>
        internal static int LevenshteinDistance(string a, string b)
        {
            if (a == null) a = "";
            if (b == null) b = "";

            int m = a.Length;
            int n = b.Length;

            var d = new int[m + 1, n + 1];

            for (int i = 0; i <= m; i++)
            {
                d[i, 0] = i;
            }
            for (int j = 0; j <= n; j++)
            {
                d[0, j] = j;
            }

            for (int i = 1; i <= m; i++)
            {
                for (int j = 1; j <= n; j++)
                {
                    int cost = a[i - 1] == b[j - 1] ? 0 : 1;
                    d[i, j] = Math.Min(
                        Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1),
                        d[i - 1, j - 1] + cost);
                }
            }

            return d[m, n];
        }

        private static ToolResult CreateErrorResult(string message)
        {
            var content = new JArray
            {
                new JObject
                {
                    ["type"] = "text",
                    ["text"] = message
                }
            };
            return new ToolResult(content, isError: true);
        }
    }
}
