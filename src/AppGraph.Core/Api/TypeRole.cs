namespace AppGraph.Core.Api;

public enum Role
{
    Controller,
    Service,
    Repository,
}

/// <summary>Which classification rule fired (see ApiSurfaceBuilder for the ordered rule list).</summary>
public enum RoleRule
{
    ControllerBaseType,
    ControllerAttribute,
    ControllerNameConvention,
    DbContextBaseType,
    DataAccessCalls,
    RepositoryBaseClass,
    DiImplementation,
    DiServiceInterface,
    ImplementedBy,
    NameConvention,
}

/// <param name="Evidence">Human-readable justification, e.g. "calls Dapper (M:Dapper.SqlMapper.QueryAsync``1(...))".</param>
public sealed record TypeRole(string TypeId, Role Role, Confidence Confidence, RoleRule Rule, string Evidence);
