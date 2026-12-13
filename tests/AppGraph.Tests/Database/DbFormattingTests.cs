using AppGraph.DbAnalysis;

namespace AppGraph.Tests.Database;

/// <summary>Pure helpers of Layer 3a (no database needed).</summary>
public class DbFormattingTests
{
    [Theory]
    [InlineData("dbo", "Products", "dbo.Products")]
    [InlineData("audit", "usp_LogOrderAction", "audit.usp_LogOrderAction")]
    [InlineData("dbo", "Order Details", "dbo.[Order Details]")]
    [InlineData("my.schema", "T", "[my.schema].T")]
    [InlineData("dbo", "weird]name", "dbo.[weird]]name]")]
    [InlineData("dbo", "1stTable", "dbo.[1stTable]")]
    [InlineData("dbo", "#tmp$x@y", "dbo.#tmp$x@y")]
    public void Object_ids_quote_only_when_needed(string schema, string name, string expected)
        => Assert.Equal(expected, DbIds.Object(schema, name));

    [Fact]
    public void Column_ids_extend_object_ids()
        => Assert.Equal("dbo.[Order Details].[Unit Price]", DbIds.Column(DbIds.Object("dbo", "Order Details"), "Unit Price"));

    [Theory]
    [InlineData("nvarchar", 200, 0, 0, "nvarchar(100)")]
    [InlineData("nvarchar", -1, 0, 0, "nvarchar(max)")]
    [InlineData("nchar", 20, 0, 0, "nchar(10)")]
    [InlineData("varchar", 30, 0, 0, "varchar(30)")]
    [InlineData("varbinary", -1, 0, 0, "varbinary(max)")]
    [InlineData("decimal", 9, 18, 2, "decimal(18,2)")]
    [InlineData("numeric", 5, 9, 0, "numeric(9,0)")]
    [InlineData("datetime2", 8, 27, 7, "datetime2(7)")]
    [InlineData("time", 5, 16, 3, "time(3)")]
    [InlineData("datetimeoffset", 10, 34, 7, "datetimeoffset(7)")]
    [InlineData("float", 8, 53, 0, "float")]
    [InlineData("float", 4, 24, 0, "float(24)")]
    [InlineData("timestamp", 8, 0, 0, "rowversion")]
    [InlineData("int", 4, 10, 0, "int")]
    [InlineData("sysname", 256, 0, 0, "sysname")]
    [InlineData("uniqueidentifier", 16, 0, 0, "uniqueidentifier")]
    public void System_types_format_as_declared(string type, int maxLength, int precision, int scale, string expected)
        => Assert.Equal(expected, SqlTypeFormatter.Format(type, "sys", isUserDefined: false, maxLength, precision, scale));

    [Fact]
    public void User_defined_types_use_their_schema_qualified_name()
        => Assert.Equal("dbo.Email", SqlTypeFormatter.Format("Email", "dbo", isUserDefined: true, 512, 0, 0));
}
