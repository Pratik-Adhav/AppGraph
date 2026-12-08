using AppGraph.Core.Code;

namespace AppGraph.Core.Links;

public enum EfMappingRule
{
    /// <summary>Fluent <c>ToTable(name, schema)</c>.</summary>
    FluentToTable,

    /// <summary><c>[Table(name, Schema = ...)]</c> on the entity type.</summary>
    TableAttribute,

    /// <summary>Convention: name of the DbSet&lt;T&gt; property on the context.</summary>
    DbSetPropertyName,

    /// <summary>Convention: entity type name (no DbSet).</summary>
    TypeName,
}

/// <summary>An EF Core entity type mapped to a table.</summary>
/// <param name="MappedName"><c>schema.table</c> as EF would map it.</param>
/// <param name="TableId">Catalog table/view ID, or null when the mapped table does not exist (LINK005).</param>
public sealed record EfEntityMapping(
    string EntityTypeId,
    string ContextTypeId,
    string MappedName,
    string? TableId,
    EfMappingRule Rule,
    IReadOnlyList<string> TargetFrameworks);
