// C# 13/14 metadata read by .NET 8. Keep these attributes on the originating
// methods so reflection can still find params collections and extension groups.
using System;
namespace System.Runtime.CompilerServices;

[AttributeUsage(AttributeTargets.Parameter)]
public sealed class ParamCollectionAttribute : Attribute { }

[AttributeUsage(AttributeTargets.All)]
public sealed class ExtensionMarkerAttribute : Attribute
{
    public string Name { get; }
    public ExtensionMarkerAttribute(string name) => Name = name;
}
