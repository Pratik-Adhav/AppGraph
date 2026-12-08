using AppGraph.Core.Code;
using AppGraph.Core.Diagnostics;
using AppGraph.Core.Relationships;
using Microsoft.CodeAnalysis;

namespace AppGraph.Tests.CodeAnalysis;

/// <summary>Stage 2c paths that SampleShop does not exercise, on in-memory projects.</summary>
public class RelationshipEdgeCaseTests
{
    private const string P = "A/A.csproj|";

    private static readonly MetadataReference DiAbstractions = MetadataReference.CreateFromFile(
        typeof(Microsoft.Extensions.DependencyInjection.ServiceCollectionServiceExtensions).Assembly.Location);

    private static async Task<RelationshipInventory> Analyze(string code, bool withDi = false, bool allowUnsafe = false)
    {
        using var sln = new AdhocSolution();
        sln.AddProject("A", new Dictionary<string, string> { ["Code.cs"] = code },
            extraReferences: withDi ? [DiAbstractions] : null, allowUnsafe: allowUnsafe);
        return (await sln.AnalyzeAllAsync()).Relationships;
    }

    private static string S(string id) => id.StartsWith(P) ? id[P.Length..] : id;

    private static List<string> Calls(RelationshipInventory r, string callerSuffix)
        => r.Calls.Where(c => c.CallerId.Contains(callerSuffix))
            .Select(c => $"{c.Kind} {(c.TargetKind == CallTargetKind.External ? c.TargetDocumentationId : S(c.TargetMemberId!))} {c.TargetKind}")
            .ToList();

    [Fact]
    public async Task Unresolvable_calls_are_diagnostics_with_locations_not_edges()
    {
        var r = await Analyze("""
            using System;
            namespace N;
            public class C
            {
                public unsafe void M(Action callback, Func<int, int> f, dynamic d, delegate*<void> fp, Type t)
                {
                    callback();
                    f(1);
                    d.Anything(1);
                    var x = d.Prop;
                    fp();
                    Activator.CreateInstance(t);
                    t.GetMethod("X")!.Invoke(null, null);
                }
            }
            """, allowUnsafe: true);

        Assert.Equal(
            [
                "REL002 7 Call through delegate of type 'System.Action'",
                "REL002 8 Call through delegate of type 'System.Func<int, int>'",
                "REL001 9 Dynamic invocation",
                "REL001 10 Dynamic member access",
                "REL006 11 Function-pointer call",
                "REL003 12 Reflection call 'Activator.CreateInstance'",
                "REL003 13 Reflection call 'MethodBase.Invoke'",
            ],
            r.Diagnostics.Select(d => $"{d.Code} {d.Location!.StartLine} {d.Message.Split(" in '")[0]}"));
        Assert.All(r.Diagnostics, d => Assert.Equal("A/Code.cs", d.Location!.Path));

        // No edges for the unresolvable calls; the reflection APIs themselves are ordinary bound calls.
        Assert.Equal(
            [
                "Invocation M:System.Activator.CreateInstance(System.Type) External",
                "Invocation M:System.Reflection.MethodBase.Invoke(System.Object,System.Object[]) External",
                "Invocation M:System.Type.GetMethod(System.String) External",
            ],
            Calls(r, "|M:N.C.M("));
    }

    [Fact]
    public async Task Invalid_code_is_reported_not_guessed()
    {
        var r = await Analyze("namespace N; public class C { public void M() { Missing.Call(); } }");

        var diagnostic = Assert.Single(r.Diagnostics);
        Assert.Equal((DiagnosticCodes.InvalidOperation, 1), (diagnostic.Code, diagnostic.Location!.StartLine));
        Assert.Empty(r.Calls);
    }

    [Fact]
    public async Task Property_access_kinds_operators_conversions_and_method_groups()
    {
        var r = await Analyze("""
            using System.Linq;
            namespace N;
            public class V
            {
                public int P { get; set; }
                public static V operator +(V a, V b) => a;
                public static explicit operator int(V v) => 0;
                public static int Map(int x) => x;
            }
            public class C
            {
                public void M(V v)
                {
                    var a = v.P;
                    v.P = 1;
                    v.P += 2;
                    v.P++;
                    var sum = v + v;
                    var i = (int)v;
                    var mapped = new[] { 1 }.Select(V.Map);
                    var name = nameof(v.P);
                    var o = new V { P = 3 };
                }
            }
            """);

        Assert.Equal(
            [
                "ObjectCreation M:N.V.#ctor SynthesizedMember",
                "PropertyGet P:N.V.P SolutionMember",
                "PropertySet P:N.V.P SolutionMember",
                "Operator M:N.V.op_Addition(N.V,N.V) SolutionMember",
                "Conversion M:N.V.op_Explicit(N.V)~System.Int32 SolutionMember",
                "MethodReference M:N.V.Map(System.Int32) SolutionMember",
                "Invocation M:System.Linq.Enumerable.Select``2(System.Collections.Generic.IEnumerable{``0},System.Func{``0,``1}) External",
            ],
            Calls(r, "M:N.C.M(N.V)").OrderBy(c => c switch
            {
                _ when c.StartsWith("ObjectCreation") => 0,
                _ when c.StartsWith("PropertyGet") => 1,
                _ when c.StartsWith("PropertySet") => 2,
                _ when c.StartsWith("Operator") => 3,
                _ when c.StartsWith("Conversion") => 4,
                _ when c.StartsWith("MethodReference") => 5,
                _ => 6,
            }));

        // get: a = v.P, += and ++ (lines 14, 16, 17); set: =, +=, ++, object initializer (15, 16, 17, 22). nameof (21) is neither.
        var get = Assert.Single(r.Calls, c => c.Kind == CallKind.PropertyGet);
        Assert.Equal([14, 16, 17], get.Locations.Select(l => l.StartLine));
        var set = Assert.Single(r.Calls, c => c.Kind == CallKind.PropertySet);
        Assert.Equal([15, 16, 17, 22], set.Locations.Select(l => l.StartLine));
    }

    [Fact]
    public async Task Callers_lambdas_local_functions_initializers_and_constructor_initializers()
    {
        var r = await Analyze("""
            using System;
            namespace N;
            public class Base { public Base(int x) { } }
            public class C : Base
            {
                private static readonly int Seed = Make();
                public int Auto { get; } = Make();
                public C() : this(1) { }
                public C(int x) : base(x) { }
                public void M()
                {
                    Func<int> f = () => Make();
                    Local();
                    void Local() { Make(); }
                }
                public static int Make() => 1;
                public record R(int A);
                public bool Same(R a, R b) => a == b;
            }
            """);

        Assert.Equal(
            [
                "C.#ctor -> ConstructorInitializer M:N.C.#ctor(System.Int32)",
                "C.#ctor(System.Int32) -> ConstructorInitializer M:N.Base.#ctor(System.Int32)",
                "C.M -> Invocation M:N.C.M::Local()",
                "C.M -> Invocation M:N.C.Make",
                "C.M::Local() -> Invocation M:N.C.Make",
                "C.Same(N.C.R,N.C.R) -> Operator M:N.C.R.op_Equality(N.C.R,N.C.R)",
                "N.C -> Invocation M:N.C.Make",
            ],
            r.Calls.Select(c => $"{S(c.CallerId).Replace("M:N.", "")} -> {c.Kind} {S(c.TargetMemberId!)}").Order(StringComparer.Ordinal));

        Assert.Equal(CallerKind.TypeInitializer, Assert.Single(r.Calls, c => c.CallerId == P + "N.C").CallerKind);
        Assert.Equal([6, 7], Assert.Single(r.Calls, c => c.CallerId == P + "N.C").Locations.Select(l => l.StartLine));
        Assert.Equal(CallTargetKind.SynthesizedMember, Assert.Single(r.Calls, c => c.Kind == CallKind.Operator).TargetKind);
        Assert.DoesNotContain(r.Calls, c => c.TargetDocumentationId == "M:System.Object.#ctor"); // implicit base() not recorded
    }

    [Fact]
    public async Task Uses_kinds_and_exclusions()
    {
        var r = await Analyze("""
            using System;
            using System.Collections.Generic;
            namespace N;
            public class Dep { public static int S; }
            public class Item { }
            public interface IRepo<T> { }
            [Obsolete]
            public class C : IRepo<Item>
            {
                private List<Item> _items = new();
                public Item Get(Dep d, int n, string s) { return null!; }
                public void M(object o)
                {
                    var x = Dep.S;
                    if (o is Item i) { }
                    var t = typeof(Item);
                    var c = (Dep)o;
                    try { } catch (InvalidOperationException) { }
                    var tuple = (new Item(), 1);
                    var anon = new { A = new Dep() };
                    C self = this;
                }
            }
            """);

        Assert.Equal(
            [
                "N.Dep: Parameter,Local,ObjectCreation,StaticMemberAccess,Cast",
                "N.Item: Field,ReturnType,Local,ObjectCreation,TypeArgument,TypeCheck,TypeOf",
            ],
            r.TypeUsages.Where(u => u.FromTypeId == P + "N.C")
                .Select(u => $"{S(u.Target.TypeId!)}: {string.Join(",", u.Kinds)}"));

        // Keyword types (int, string, object), self (C), the anonymous type and the base interface itself are not USES.
        Assert.DoesNotContain(r.TypeUsages, u => u.Target.TypeId == P + "N.IRepo`1" || u.Target.TypeId == P + "N.C");
        Assert.Equal(
            ["System.Collections.Generic.List`1: Field,ObjectCreation", "System.InvalidOperationException: Catch", "System.ObsoleteAttribute: Attribute", "System.Type: Local"],
            r.ExternalTypeUsages.Where(u => u.FromTypeId == P + "N.C")
                .Select(u => $"{u.Target.MetadataName}: {string.Join(",", u.Kinds)}"));
    }

    [Fact]
    public async Task Constructor_injection_rules()
    {
        var r = await Analyze("""
            namespace N;
            public interface IDep { }
            public class Impl : IDep { }
            public class Service { public Service(IDep dep, Impl impl, string name, int n, System.Action a) { } }
            public class Internal { internal Internal(IDep dep) { } }
            public abstract class Abstract { protected Abstract(IDep dep) { } }
            public record Rec(IDep Dep);
            public class Primary(IDep dep) { }
            """);

        Assert.Equal(
            ["M:N.Primary.#ctor(N.IDep) dep", "M:N.Service.#ctor(N.IDep,N.Impl,System.String,System.Int32,System.Action) dep",
             "M:N.Service.#ctor(N.IDep,N.Impl,System.String,System.Int32,System.Action) impl"],
            r.ConstructorInjections.Select(i => $"{S(i.ConstructorId)} {i.ParameterName}"));
        Assert.Contains(TypeUsageKind.ConstructorParameter, Assert.Single(r.TypeUsages, u => u.FromTypeId == P + "N.Abstract").Kinds);
        Assert.DoesNotContain(TypeUsageKind.ConstructorInjection, Assert.Single(r.TypeUsages, u => u.FromTypeId == P + "N.Rec").Kinds);
    }

    [Fact]
    public async Task Di_registration_forms()
    {
        var r = await Analyze("""
            using System;
            using Microsoft.Extensions.DependencyInjection;
            using Microsoft.Extensions.DependencyInjection.Extensions;
            namespace N;
            public interface IA { }
            public class A : IA { }
            public interface IRepo<T> { }
            public class Repo<T> : IRepo<T> { }
            public static class Setup
            {
                public static void Register(IServiceCollection services, Type runtimeType)
                {
                    services.AddScoped<IA, A>();
                    services.AddTransient<A>();
                    services.AddSingleton<IA>(new A());
                    services.AddSingleton<IA>(sp => new A());
                    services.AddScoped<IA, A>(sp => new A());
                    services.AddScoped(typeof(IRepo<>), typeof(Repo<>));
                    services.AddTransient(typeof(A));
                    services.TryAddScoped<IA, A>();
                    services.AddKeyedSingleton<IA, A>("primary");
                    services.AddScoped(runtimeType);
                    ServiceCollectionServiceExtensions.AddSingleton<IA, A>(services);
                }
            }
            """, withDi: true);

        Assert.Equal(
            [
                "13 Scoped N.IA -> N.A Type",
                "14 Transient N.A -> N.A Type",
                "15 Singleton N.IA -> N.A Instance",
                "16 Singleton N.IA -> - Factory",
                "17 Scoped N.IA -> N.A Factory",
                "18 Scoped N.IRepo`1 -> N.Repo`1 Type",
                "19 Transient N.A -> N.A Type",
                "20 Scoped N.IA -> N.A Type try",
                "21 Singleton N.IA -> N.A Type key=primary",
                "23 Singleton N.IA -> N.A Type",
            ],
            r.DiBindings.Select(b =>
                $"{b.Location.StartLine} {b.Lifetime} {S(b.Service.TypeId!)} -> {(b.Implementation is null ? "-" : S(b.Implementation.TypeId!))} {b.ImplementationKind}" +
                (b.IsTryAdd ? " try" : "") + (b.ServiceKey is null ? "" : $" key={b.ServiceKey}")));
        Assert.All(r.DiBindings, b => Assert.Equal("M:N.Setup.Register(Microsoft.Extensions.DependencyInjection.IServiceCollection,System.Type)", S(b.RegisteredInId)));

        // A runtime Type cannot be resolved statically: reported, not recorded.
        var unresolved = Assert.Single(r.Diagnostics);
        Assert.Equal((DiagnosticCodes.DiRegistrationUnresolved, 22), (unresolved.Code, unresolved.Location!.StartLine));
    }

    [Fact]
    public async Task Interface_inheritance_and_implementation_links()
    {
        var r = await Analyze("""
            namespace N;
            public interface IBase { void Run(); }
            public interface IDerived : IBase { }
            public abstract class B { public abstract void Go(); }
            public class C : B, IDerived { public void Run() { } public override void Go() { } }
            public class Caller { public void M(IDerived d, B b) { d.Run(); b.Go(); } }
            """);

        Assert.Equal(
            ["N.C Inherits N.B", "N.C Implements N.IDerived", "N.IDerived Inherits N.IBase"],
            r.TypeRelationships.Select(t => $"{S(t.FromTypeId)} {t.Kind} {S(t.ToTypeId)}"));
        Assert.Equal(
            ["M:N.B.Go <- M:N.C.Go Override", "M:N.IBase.Run <- M:N.C.Run InterfaceImplementation"],
            r.MemberImplementations.Select(i => $"{S(i.BaseMemberId!)} <- {S(i.ImplementationMemberId)} {i.Kind}"));

        // Calls stay on the bound (interface/abstract) member.
        Assert.Equal(
            ["Invocation M:N.B.Go SolutionMember", "Invocation M:N.IBase.Run SolutionMember"],
            Calls(r, "M:N.Caller.M(N.IDerived,N.B)"));
    }
}
