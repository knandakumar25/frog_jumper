// Compiler-support types that .NET 5+ ships but Unity's .NET Standard 2.1 profile does not.
// The original sources (net10.0) use `init`, `required` and records; the compiler only needs these
// attributes to exist, they have no runtime behaviour. Internal on purpose: each assembly that
// uses these features compiles its own copy, so no public type collides across assemblies.
namespace System.Runtime.CompilerServices
{
    /// <summary>Marks `init`-only setters (and records). Required by the compiler for C# 9+ init accessors.</summary>
    internal static class IsExternalInit { }

    /// <summary>Marks a member as `required` (C# 11). Applied by the compiler to required properties and fields.</summary>
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Field | AttributeTargets.Property, AllowMultiple = false, Inherited = false)]
    internal sealed class RequiredMemberAttribute : Attribute { }

    /// <summary>Marks a feature the compiler needs to understand (C# 11). The compiler emits it on `required` members.</summary>
    [AttributeUsage(AttributeTargets.All, AllowMultiple = true, Inherited = false)]
    internal sealed class CompilerFeatureRequiredAttribute : Attribute
    {
        /// <summary>The compiler feature the marked member depends on.</summary>
        public string FeatureName { get; }

        /// <summary>Creates the attribute for a named feature.</summary>
        public CompilerFeatureRequiredAttribute(string featureName) { FeatureName = featureName; }

        /// <summary>The name the compiler uses for the `required members` feature.</summary>
        public const string RequiredMembers = nameof(RequiredMembers);
    }
}

namespace System.Diagnostics.CodeAnalysis
{
    /// <summary>Marks a constructor that sets all `required` members itself (C# 11).</summary>
    [AttributeUsage(AttributeTargets.Constructor, AllowMultiple = false, Inherited = false)]
    internal sealed class SetsRequiredMembersAttribute : Attribute { }
}
