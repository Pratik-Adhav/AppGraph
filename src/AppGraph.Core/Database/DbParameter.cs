namespace AppGraph.Core.Database;

/// <param name="Name">Including the leading '@'.</param>
/// <param name="Ordinal">1-based (sys.parameters.parameter_id).</param>
/// <remarks>
/// Default values of T-SQL procedure parameters are not exposed by the catalog (sys.parameters.has_default_value is
/// only set for CLR modules), so they are not recorded here; they are visible in the module definition.
/// </remarks>
public sealed record DbParameter(string Name, int Ordinal, string DataType, bool IsOutput, bool IsReadOnly);
