namespace AppGraph.Core.Links;

public enum DataTechnology
{
    AdoNet,
    Dapper,
    EfCore,
}

/// <summary>How a link was established.</summary>
public enum LinkVia
{
    /// <summary>CommandType.StoredProcedure with a constant procedure name.</summary>
    StoredProcedureCommand,

    /// <summary>A constant SQL text, parsed with ScriptDom (Dapper/ADO.NET text commands, EF FromSql/ExecuteSql/SqlQuery).</summary>
    InlineSql,

    /// <summary>EF Core DbSet&lt;T&gt; / Set&lt;T&gt;() / DbContext.Add|Update|Remove usage, through the entity's table mapping.</summary>
    EfEntity,
}
