namespace AppGraph.DbAnalysis;

/// <summary>
/// Server-agnostic IDs for database objects: <c>schema.object</c>, <c>schema.object.column</c>, <c>schema.constraint</c>.
/// A name part is written bare when it is a regular identifier (letters, digits, _, @, #, $; not starting with a digit),
/// otherwise bracket-quoted with ']' doubled, so IDs stay unambiguous for names containing '.', spaces or brackets.
/// Names keep the casing stored in the catalog.
/// </summary>
public static class DbIds
{
    public static string Part(string name)
    {
        var regular = name.Length > 0
                      && !char.IsDigit(name[0])
                      && name.All(ch => char.IsLetterOrDigit(ch) || ch is '_' or '@' or '#' or '$');
        return regular ? name : "[" + name.Replace("]", "]]") + "]";
    }

    public static string Object(string schema, string name) => $"{Part(schema)}.{Part(name)}";

    public static string Column(string objectId, string column) => $"{objectId}.{Part(column)}";
}
