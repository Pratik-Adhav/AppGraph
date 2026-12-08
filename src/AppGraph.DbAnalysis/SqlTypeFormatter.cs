namespace AppGraph.DbAnalysis;

/// <summary>Formats a catalog type (sys.types + length/precision/scale) the way it is declared in T-SQL.</summary>
public static class SqlTypeFormatter
{
    /// <param name="maxLength">sys.columns/sys.parameters.max_length: bytes, -1 for (max).</param>
    public static string Format(string typeName, string typeSchema, bool isUserDefined, int maxLength, int precision, int scale)
    {
        if (isUserDefined)
            return DbIds.Object(typeSchema, typeName); // alias or table type: declared by its own name

        return typeName switch
        {
            "nvarchar" or "nchar" => $"{typeName}({(maxLength == -1 ? "max" : (maxLength / 2).ToString())})",
            "varchar" or "char" or "varbinary" or "binary" => $"{typeName}({(maxLength == -1 ? "max" : maxLength.ToString())})",
            "decimal" or "numeric" => $"{typeName}({precision},{scale})",
            "datetime2" or "time" or "datetimeoffset" => $"{typeName}({scale})",
            "float" => precision == 53 ? "float" : $"float({precision})",
            "timestamp" => "rowversion", // same type; 'timestamp' is the deprecated synonym sys.types still uses
            _ => typeName,
        };
    }
}
