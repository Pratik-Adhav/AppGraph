using AppGraph.Core.Code;
using AppGraph.Core.Diagnostics;

namespace AppGraph.Tests.CodeAnalysis;

/// <summary>Stage 2b paths that SampleShop does not exercise, on in-memory projects.</summary>
public class MemberEdgeCaseTests
{
    private static Dictionary<string, string> Files(params (string Path, string Code)[] files)
        => files.ToDictionary(f => f.Path, f => f.Code);

    private static async Task<CodeInventory> Analyze(string code)
    {
        using var sln = new AdhocSolution();
        sln.AddProject("A", Files(("Code.cs", code)));
        return await sln.AnalyzeAsync();
    }

    private static List<string> Ids(CodeInventory code) => code.Members.Select(m => m.Id["A/A.csproj|".Length..]).ToList();

    [Fact]
    public async Task Overloads_generics_ref_kinds_and_conversions_get_distinct_ids()
    {
        var code = await Analyze("""
            using System.Collections.Generic;
            namespace N;
            public class C<T>
            {
                public void M() { }
                public void M(int x) { }
                public void M(ref int x) { }
                public void M(string x) { }
                public void M(T x) { }
                public void M<U>(U x) { }
                public void M<U, V>(U x) { }
                public void M(List<int> x) { }
                public void M(List<string> x) { }
                public void M(int[] x) { }
                public void M(int[,] x) { }
                public int this[int i] => i;
                public int this[string s] => 0;
                public static implicit operator int(C<T> c) => 0;
                public static implicit operator long(C<T> c) => 0;
                public static C<T> operator +(C<T> a, C<T> b) => a;
            }
            """);

        Assert.Equal(
            [
                "M:N.C`1.M",
                "M:N.C`1.M(System.Collections.Generic.List{System.Int32})",
                "M:N.C`1.M(System.Collections.Generic.List{System.String})",
                "M:N.C`1.M(System.Int32)",
                "M:N.C`1.M(System.Int32@)",
                "M:N.C`1.M(System.Int32[0:,0:])",
                "M:N.C`1.M(System.Int32[])",
                "M:N.C`1.M(System.String)",
                "M:N.C`1.M(`0)", // ordinal: '`' sorts after 'S'
                "M:N.C`1.M``1(``0)",
                "M:N.C`1.M``2(``0)",
                "M:N.C`1.op_Addition(N.C{`0},N.C{`0})",
                "M:N.C`1.op_Implicit(N.C{`0})~System.Int32",
                "M:N.C`1.op_Implicit(N.C{`0})~System.Int64",
                "P:N.C`1.Item(System.Int32)",
                "P:N.C`1.Item(System.String)",
            ],
            Ids(code));
        Assert.Empty(code.Diagnostics);
        Assert.Equal(
            ["Method", "Method", "Method", "Method", "Method", "Method", "Method", "Method", "Method", "Method", "Method",
             "Operator", "Conversion", "Conversion", "Indexer", "Indexer"],
            code.Members.Select(m => m.Kind.ToString()));
        Assert.Equal(["U", "V"], Assert.Single(code.Members, m => m.Id.EndsWith("M``2(``0)")).TypeParameters);
    }

    [Fact]
    public async Task Compiler_synthesized_members_are_excluded_but_primary_constructors_and_positional_properties_kept()
    {
        var code = await Analyze("""
            namespace N;
            public record Person(string Name)
            {
                public override string ToString() => Name;
            }
            public class NoCtor { static int Counter = 1; }
            public class WithStatic { static WithStatic() { } ~WithStatic() { } }
            """);

        Assert.Equal(
            [
                "M:N.Person.#ctor(System.String) Constructor",
                "M:N.Person.ToString Method",
                "M:N.WithStatic.#cctor Constructor",
                "M:N.WithStatic.Finalize Destructor",
                "P:N.Person.Name Property",
            ],
            code.Members.Select(m => $"{m.Id["A/A.csproj|".Length..]} {m.Kind}"));
        Assert.True(Assert.Single(code.Members, m => m.Name == ".cctor").IsStatic);
        Assert.Equal("ext:M:System.Object.ToString", Ref(Assert.Single(code.Members, m => m.Name == "ToString").OverriddenMember!));
    }

    [Fact]
    public async Task Interface_implementations_implicit_explicit_generic_and_external()
    {
        using var sln = new AdhocSolution();
        sln.AddProject("Core", Files(("I.cs", """
            namespace C;
            public interface IRepo<T> { T Get(int id); string Name { get; } }
            public interface IClock { System.DateTime Now(); }
            """)));
        sln.AddProject("App", Files(("Impl.cs", """
            namespace App;
            public sealed class Repo : C.IRepo<string>, C.IClock, System.IDisposable
            {
                public string Get(int id) => "";
                public string Name => "repo";
                System.DateTime C.IClock.Now() => default;
                public void Dispose() { }
                public void Unrelated() { }
            }
            """)), references: ["Core"]);

        var code = await sln.AnalyzeAsync();
        string ImplOf(string suffix) => string.Join(",", Assert.Single(code.Members, m => m.Id.EndsWith(suffix)).ImplementedInterfaceMembers.Select(Ref));

        Assert.Equal("Core/Core.csproj|M:C.IRepo`1.Get(System.Int32)", ImplOf("M:App.Repo.Get(System.Int32)"));
        Assert.Equal("Core/Core.csproj|P:C.IRepo`1.Name", ImplOf("P:App.Repo.Name"));
        Assert.Equal("Core/Core.csproj|M:C.IClock.Now", ImplOf("M:App.Repo.C#IClock#Now"));
        Assert.StartsWith("ext:M:System.IDisposable.Dispose", ImplOf("M:App.Repo.Dispose"));
        Assert.Equal("", ImplOf("M:App.Repo.Unrelated"));

        var explicitImpl = Assert.Single(code.Members, m => m.Id.EndsWith("M:App.Repo.C#IClock#Now"));
        Assert.Equal(DeclaredAccessibility.Private, explicitImpl.Accessibility);
        Assert.Equal("IClock.Now()", explicitImpl.DisplaySignature); // display only; the ID carries the full name
    }

    [Fact]
    public async Task Modifiers_and_overrides()
    {
        var code = await Analyze("""
            using System.Threading.Tasks;
            namespace N;
            public abstract class Base
            {
                public abstract void A();
                public virtual void V() { }
                public virtual int P { get; protected set; }
            }
            public class Derived : Base
            {
                public override void A() { }
                public sealed override void V() { }
                public override int P { get => 1; protected set { } }
                public async Task Run() => await Task.Yield();
                public static int S() => 0;
            }
            public static class Ext { public static int Twice(this int x, params int[] rest) => x * 2; }
            """);

        string Flags(string suffix)
        {
            var m = Assert.Single(code.Members, m => m.Id.EndsWith(suffix));
            return $"{(m.IsAbstract ? "a" : "")}{(m.IsVirtual ? "v" : "")}{(m.IsOverride ? "o" : "")}{(m.IsSealed ? "s" : "")}{(m.IsAsync ? "A" : "")}{(m.IsStatic ? "S" : "")}{(m.IsExtensionMethod ? "x" : "")}";
        }

        Assert.Equal("a", Flags("M:N.Base.A"));
        Assert.Equal("v", Flags("M:N.Base.V"));
        Assert.Equal("o", Flags("M:N.Derived.A"));
        Assert.Equal("os", Flags("M:N.Derived.V"));
        Assert.Equal("A", Flags("M:N.Derived.Run"));
        Assert.Equal("S", Flags("M:N.Derived.S"));
        Assert.Equal("Sx", Flags("M:N.Ext.Twice(System.Int32,System.Int32[])"));

        Assert.Equal("A/A.csproj|M:N.Base.V", Assert.Single(code.Members, m => m.Id.EndsWith("M:N.Derived.V")).OverriddenMember!.MemberId);
        Assert.Equal("A/A.csproj|P:N.Base.P", Assert.Single(code.Members, m => m.Id.EndsWith("P:N.Derived.P")).OverriddenMember!.MemberId);

        var twice = Assert.Single(code.Members, m => m.Name == "Twice");
        Assert.Equal(
            [new ParameterInfo("x", "int", "", false, false, true), new ParameterInfo("rest", "int[]", "", true, false, false)],
            twice.Parameters);
    }

    [Fact]
    public async Task Parameter_and_accessor_details()
    {
        var code = await Analyze("""
            #nullable enable
            namespace N;
            public class C
            {
                public string? Maybe(ref int a, out int b, in int c, string d = "x") { b = 0; return null; }
                public int GetOnly { get; }
                public int PrivateSet { get; private set; }
                public int Init { get; init; }
                public int WriteOnly { set { } }
                protected internal int Mixed { get; private protected set; }
            }
            """);

        var maybe = Assert.Single(code.Members, m => m.Name == "Maybe");
        Assert.Equal("string?", maybe.ReturnType);
        Assert.Equal(
            ["a:int:ref:", "b:int:out:", "c:int:in:", "d:string::optional"],
            maybe.Parameters.Select(p => $"{p.Name}:{p.Type}:{p.RefKind}:{(p.IsOptional ? "optional" : "")}"));

        string Accessors(string name)
        {
            var p = Assert.Single(code.Members, m => m.Name == name);
            return $"{p.Accessibility} get={p.Getter?.Accessibility.ToString() ?? "-"} set={p.Setter?.Accessibility.ToString() ?? "-"}{(p.Setter?.IsInitOnly == true ? "(init)" : "")}";
        }

        Assert.Equal("Public get=Public set=-", Accessors("GetOnly"));
        Assert.Equal("Public get=Public set=Private", Accessors("PrivateSet"));
        Assert.Equal("Public get=Public set=Public(init)", Accessors("Init"));
        Assert.Equal("Public get=- set=Public", Accessors("WriteOnly"));
        Assert.Equal("ProtectedInternal get=ProtectedInternal set=PrivateProtected", Accessors("Mixed"));
    }

    [Fact]
    public async Task Partial_members_merge_and_generated_parts_are_handled()
    {
        using var sln = new AdhocSolution();
        sln.AddProject("A", Files(
            ("Mine.cs", "namespace N;\npublic partial class P\n{\n    partial void Hook();\n    public void Mine() { }\n}\n"),
            ("Mine.Impl.cs", "namespace N;\npartial class P\n{\n    partial void Hook() { }\n}\n"),
            ("P.g.cs", "namespace N;\npartial class P\n{\n    public void FromGenerator() { }\n}\n")));

        var code = await sln.AnalyzeAsync();

        var hook = Assert.Single(code.Members, m => m.Name == "Hook");
        Assert.True(hook.IsPartial);
        Assert.Equal(["A/Mine.Impl.cs:4-4", "A/Mine.cs:4-4"], hook.Locations.Select(l => $"{l.Path}:{l.StartLine}-{l.EndLine}"));

        Assert.DoesNotContain(code.Members, m => m.Name == "FromGenerator");
        var excluded = Assert.Single(code.ExcludedMembers);
        Assert.Equal(("A/A.csproj|M:N.P.FromGenerator", GeneratedCodeReason.FileName), (excluded.Id, excluded.Reason));
    }

    [Fact]
    public async Task Local_functions_nested_duplicated_in_lambdas_accessors_and_top_level()
    {
        using var sln = new AdhocSolution();
        sln.AddProject("A", Files(
            ("Program.cs", """
                Top(1);
                static void Top(int x) { }
                namespace N
                {
                    public class InSameFile { public void M() { void NotTopLevel() { } NotTopLevel(); } }
                }
                """),
            ("C.cs", """
                namespace N;
                public class C
                {
                    public void M(bool flag)
                    {
                        if (flag) { void Helper() { } Helper(); }
                        else { void Helper() { } Helper(); }
                        void Outer() { int Inner(int y) => y; Inner(1); }
                        System.Action a = () => { void InLambda() { } InLambda(); };
                        Outer();
                    }
                    public int P { get { int Calc() => 1; return Calc(); } }
                }
                """)));

        var code = await sln.AnalyzeAsync();
        var locals = code.Members.Where(m => m.Kind == MemberKind.LocalFunction)
            .Select(m => $"{m.Id["A/A.csproj|".Length..]} <- {m.ContainingMemberId!["A/A.csproj|".Length..]}")
            .ToList();

        Assert.Equal(
            [
                "M:N.C.M(System.Boolean)::Helper() <- M:N.C.M(System.Boolean)",
                "M:N.C.M(System.Boolean)::Helper()#2 <- M:N.C.M(System.Boolean)",
                "M:N.C.M(System.Boolean)::InLambda() <- M:N.C.M(System.Boolean)",
                "M:N.C.M(System.Boolean)::Outer() <- M:N.C.M(System.Boolean)",
                "M:N.C.M(System.Boolean)::Outer()::Inner(int) <- M:N.C.M(System.Boolean)::Outer()",
                "M:N.InSameFile.M::NotTopLevel() <- M:N.InSameFile.M",
                "M:Program.{Main}$(System.String[])::Top(int) <- M:Program.{Main}$(System.String[])",
                "P:N.C.P::Calc() <- P:N.C.P",
            ],
            locals);
        Assert.True(Assert.Single(code.Members, m => m.Name == "Top").IsStatic);
        Assert.All(code.Members.Where(m => m.Kind == MemberKind.LocalFunction),
            m => Assert.Equal(DeclaredAccessibility.NotApplicable, m.Accessibility));
    }

    [Fact]
    public async Task Members_of_file_local_types_are_disambiguated_by_file()
    {
        using var sln = new AdhocSolution();
        sln.AddProject("A", Files(
            ("One.cs", "namespace N; file class Hidden { public void M(Hidden h) { } }"),
            ("Two.cs", "namespace N; file class Hidden { public void M(Hidden h) { } public class Nested { public void X() { } } }")));

        var code = await sln.AnalyzeAsync();

        Assert.Equal(
            ["M:N.Hidden.M(N.Hidden)@A/One.cs", "M:N.Hidden.M(N.Hidden)@A/Two.cs", "M:N.Hidden.Nested.X@A/Two.cs"],
            Ids(code));
        Assert.Contains("A/A.csproj|N.Hidden@A/Two.cs+Nested", code.Types.Select(t => t.Id));
        Assert.Empty(code.Diagnostics);
    }

    [Fact]
    public async Task Members_merge_across_tfms_and_report_shape_differences()
    {
        using var sln = new AdhocSolution();
        sln.AddProject("Lib", Files(("Lib.cs", """
                namespace L;
                public class C
                {
                    public void Both() { }
                #if T2
                    public void OnlyT2() { }
                    public virtual void Shifty() { }
                #else
                    public void Shifty() { }
                #endif
                }
                """)),
            targets: [("t1", []), ("t2", ["T2"])]);

        var code = await sln.AnalyzeAsync();

        Assert.Equal(
            ["M:L.C.Both t1;t2", "M:L.C.OnlyT2 t2", "M:L.C.Shifty t1;t2"],
            code.Members.Select(m => $"{m.Id["Lib/Lib.csproj|".Length..]} {string.Join(";", m.TargetFrameworks)}"));
        var diagnostic = Assert.Single(code.Diagnostics);
        Assert.Equal(DiagnosticCodes.TypeShapeDiffersAcrossTargets, diagnostic.Code);
        Assert.Contains("M:L.C.Shifty", diagnostic.Message);
        Assert.False(Assert.Single(code.Members, m => m.Name == "Shifty").IsVirtual); // first TFM's shape kept
    }

    [Fact]
    public async Task Duplicate_ids_from_invalid_code_are_reported_not_merged()
    {
        var code = await Analyze("namespace N; public class C { public void M(int a) { } public void M(int b) { } }");

        Assert.Single(code.Members, m => m.Name == "M");
        Assert.Contains(code.Diagnostics, d => d.Code == DiagnosticCodes.DuplicateId);
        Assert.Contains(code.Diagnostics, d => d.Code == DiagnosticCodes.CompilerError && d.Message.StartsWith("CS0111"));
    }

    private static string Ref(MemberReference r) => r.MemberId ?? $"ext:{r.DocumentationId}";
}
