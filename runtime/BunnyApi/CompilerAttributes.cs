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
