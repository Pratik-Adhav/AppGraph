namespace AppGraph.Core.Database;

/// <summary>
/// An object-level row of sys.sql_expression_dependencies: a module (view, procedure, function, ...) names another entity.
/// SQL Server records these at CREATE time from the module's static text; references inside dynamic SQL and references to
/// system objects (e.g. sys.sp_executesql) are not recorded. Self-references (computed columns) are omitted.
/// </summary>
/// <param name="ReferencingId">ID of the module that contains the reference.</param>
/// <param name="ReferencedId">ID of the referenced object when SQL Server resolved it in this database; otherwise null.</param>
/// <param name="ReferencedName">The name as written (schema may be absent): <c>dbo.Products</c>, <c>Products</c>, <c>OtherDb.dbo.T</c>.</param>
/// <param name="ReferencedClass">OBJECT_OR_COLUMN, TYPE, XML_SCHEMA_COLLECTION, PARTITION_FUNCTION.</param>
/// <param name="IsCallerDependent">The schema is resolved at run time from the caller (unqualified name in a non-schema-bound module).</param>
/// <param name="IsAmbiguous">The name could refer to more than one entity (e.g. a UDF or a column of a user-defined type).</param>
/// <param name="IsCrossDatabase">The reference names another database or server.</param>
public sealed record DbDependency(
    string ReferencingId,
    string? ReferencedId,
    string ReferencedName,
    string ReferencedClass,
    bool IsCallerDependent,
    bool IsAmbiguous,
    bool IsCrossDatabase);
