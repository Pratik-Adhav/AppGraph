using Microsoft.SqlServer.TransactSql.ScriptDom;

namespace AppGraph.Tests.Database;

/// <summary>
/// Module definitions read from sys.sql_modules must equal the CREATE batches in fixtures/SampleShop/db/SampleShopDb.sql
/// exactly. The script is split into batches with ScriptDom (never by text matching).
/// </summary>
[Collection(DatabaseCollection.Name)]
public class SampleShopDbDefinitionTests(DatabaseFixture fixture)
{
    [SkippableFact]
    public void Every_module_definition_equals_its_create_batch()
    {
        Skip.If(fixture.SkipReason is not null, fixture.SkipReason);

        var expected = CreateBatches();
        var actual = fixture.Inventory.Views.Select(v => (v.Id, v.Definition))
            .Concat(fixture.Inventory.Procedures.Select(p => (p.Id, p.Definition)))
            .Concat(fixture.Inventory.Functions.Select(f => (f.Id, f.Definition)))
            .ToDictionary(x => x.Id, x => x.Definition);

        Assert.Equal(expected.Keys.Order(StringComparer.Ordinal), actual.Keys.Order(StringComparer.Ordinal));
        foreach (var (id, text) in expected)
            Assert.Equal(text, actual[id]?.Trim());
    }

    /// <summary>Object ID → batch text, for each batch that starts with CREATE VIEW/PROCEDURE/FUNCTION.</summary>
    internal static Dictionary<string, string> CreateBatches()
    {
        var script = File.ReadAllText(FixturePaths.SampleShopDbScript);
        var parser = new TSql160Parser(initialQuotedIdentifiers: true);
        var fragment = (TSqlScript)parser.Parse(new StringReader(script), out var errors);
        Assert.Empty(errors);

        var batches = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var batch in fragment.Batches)
        {
            SchemaObjectName? name = batch.Statements.FirstOrDefault() switch
            {
                CreateViewStatement v => v.SchemaObjectName,
                CreateProcedureStatement p => p.ProcedureReference.Name,
                CreateFunctionStatement f => f.Name,
                _ => null,
            };
            if (name is not null)
                batches[$"{name.SchemaIdentifier.Value}.{name.BaseIdentifier.Value}"] = script.Substring(batch.StartOffset, batch.FragmentLength).Trim();
        }
        return batches;
    }
}
