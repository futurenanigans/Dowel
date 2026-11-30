using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Dowel.Generator.Model;

namespace Dowel.Generator.Analysis;

// Collects what is wrong with one repository class. A diagnostic is reported on the symbol or attribute that caused
// it, and on the class name when there is none or it is not in source.
internal sealed class DiagnosticBag(Location classLocation)
{
    private readonly List<DiagnosticInfo> _items = [];

    public int Count => _items.Count;

    public int ErrorCount => _items.Count(item => item.Descriptor.DefaultSeverity == DiagnosticSeverity.Error);

    public void Add(DiagnosticDescriptor descriptor, params string[] arguments)
    {
        Add(classLocation, descriptor, arguments);
    }

    public void Add(ISymbol cause, DiagnosticDescriptor descriptor, params string[] arguments)
    {
        Add(cause.Locations.FirstOrDefault(location => location.IsInSource) ?? classLocation, descriptor, arguments);
    }

    public void Add(AttributeData cause, DiagnosticDescriptor descriptor, params string[] arguments)
    {
        Location location = cause.ApplicationSyntaxReference is { } reference
            ? Location.Create(reference.SyntaxTree, reference.Span)
            : classLocation;
        Add(location, descriptor, arguments);
    }

    public EquatableArray<DiagnosticInfo> ToArray()
    {
        return new EquatableArray<DiagnosticInfo>([.. _items]);
    }

    private void Add(Location location, DiagnosticDescriptor descriptor, string[] arguments)
    {
        _items.Add(new DiagnosticInfo(descriptor, LocationInfo.From(location), new EquatableArray<string>([.. arguments])));
    }
}
