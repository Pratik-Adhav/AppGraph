using System.Text.Json;
using AppGraph.Core.Code;
using AppGraph.Core.Diagnostics;
using AppGraph.Core.Relationships;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using DiagnosticSeverity = AppGraph.Core.Diagnostics.DiagnosticSeverity;
using DiagnosticSource = AppGraph.Core.Diagnostics.DiagnosticSource;
using RoslynTypeKind = Microsoft.CodeAnalysis.TypeKind;
using ServiceLifetime = AppGraph.Core.Relationships.ServiceLifetime;

namespace AppGraph.CodeAnalysis;

/// <summary>
/// Layer 2c: relationships, read from Roslyn's IOperation tree (the bound semantic form of code), never from syntax
/// text. Every call edge targets the symbol the compiler bound at that site.
/// </summary>
/// <remarks>
/// <para>
/// Not recorded as calls (by design): pattern-based compiler calls (GetEnumerator/MoveNext for foreach, Dispose for
/// using, GetAwaiter for await, Deconstruct), implicit base-constructor calls, and built-in operators. Delegate,
/// function-pointer, dynamic and reflection calls cannot be resolved statically; they are reported as diagnostics with a
/// location (for reflection, the call to the reflection API itself is a normal bound edge).
/// </para>
/// <para>
/// Attribution: calls inside lambdas belong to the enclosing member; calls inside local functions belong to the local
/// function; calls in field/property initializers belong to the containing type (<see cref="CallerKind.TypeInitializer"/>).
/// </para>
/// </remarks>
public static partial class CodeInventoryBuilder
{
    private sealed record WalkContext(TargetContext C, string TypeId, INamedTypeSymbol Type, Dictionary<ISymbol, string> LocalIds);

    // ------------------------------------------------------------------ entry points from the type/member passes

    /// <summary>Field declarations/initializers, property initializers and type-level attributes.</summary>
    private static void AnalyzeTypeRelationships(TargetContext c, INamedTypeSymbol type, string typeId)
    {
        var w = new WalkContext(c, typeId, type, new Dictionary<ISymbol, string>(SymbolEqualityComparer.Default));
        AddAttributeUsages(w, type);

        // Type arguments in the base list are dependencies (IOrderRepository : IRepository<Order, int> uses Order). The
        // base type/interface itself is INHERITS/IMPLEMENTS, not USES.
        var declarationSyntax = UserDeclarations(c, type).FirstOrDefault()?.GetSyntax(c.CancellationToken);
        if (declarationSyntax is not null)
        {
            SyntaxNode baseListLocation = declarationSyntax is BaseTypeDeclarationSyntax { BaseList: { } baseList } ? baseList : declarationSyntax;
            var bases = type.Interfaces.AsEnumerable();
            if (type.BaseType is { } baseType && !IsImplicitBase(baseType))
                bases = bases.Prepend(baseType);
            foreach (var argument in bases.SelectMany(b => b.TypeArguments))
                AddUsage(w, argument, TypeUsageKind.TypeArgument, baseListLocation);
        }

        foreach (var member in type.GetMembers())
        {
            if (member is IFieldSymbol { IsImplicitlyDeclared: false } field)
            {
                foreach (var declaration in UserDeclarations(c, field))
                {
                    var syntax = declaration.GetSyntax(c.CancellationToken);
                    if (type.TypeKind != RoslynTypeKind.Enum)
                        AddUsage(w, field.Type, TypeUsageKind.Field, TypeSyntaxOf(syntax));
                    AddAttributeUsages(w, field);
                    if (syntax is VariableDeclaratorSyntax { Initializer: { } initializer })
                        Walk(w, c.Model(syntax.SyntaxTree).GetOperation(initializer, c.CancellationToken), typeId, CallerKind.TypeInitializer);
                }
            }
            else if (member is IPropertySymbol { IsImplicitlyDeclared: false } property)
            {
                foreach (var declaration in UserDeclarations(c, property))
                {
                    if (declaration.GetSyntax(c.CancellationToken) is PropertyDeclarationSyntax { Initializer: { } initializer } syntax)
                        Walk(w, c.Model(syntax.SyntaxTree).GetOperation(initializer, c.CancellationToken), typeId, CallerKind.TypeInitializer);
                }
            }
        }
    }

    /// <summary>Declaration-level usages, constructor injection, and the member's bodies.</summary>
    private static void AnalyzeMemberRelationships(
        TargetContext c,
        ISymbol member,
        string memberId,
        string typeId,
        IReadOnlyList<SyntaxReference> userDeclarations,
        Dictionary<ISymbol, string> localIds)
    {
        var type = member.ContainingType;
        var w = new WalkContext(c, typeId, type, localIds);
        var firstSyntax = userDeclarations[0].GetSyntax(c.CancellationToken);

        AddAttributeUsages(w, member);

        if (member is IMethodSymbol method)
        {
            var isConstructor = method.MethodKind == MethodKind.Constructor;
            var injectionCandidate = isConstructor
                                     && type.TypeKind == RoslynTypeKind.Class
                                     && !type.IsRecord
                                     && method.DeclaredAccessibility == Accessibility.Public;

            foreach (var parameter in method.Parameters)
            {
                var location = ParameterLocation(c, parameter) ?? firstSyntax;
                AddAttributeUsages(w, parameter);
                if (injectionCandidate && IsInjectableType(parameter.Type))
                {
                    AddUsage(w, parameter.Type, TypeUsageKind.ConstructorInjection, location);
                    AddInjection(w, memberId, parameter);
                }
                else
                {
                    AddUsage(w, parameter.Type, isConstructor ? TypeUsageKind.ConstructorParameter : TypeUsageKind.Parameter, location);
                }
            }

            if (method.MethodKind is not (MethodKind.Constructor or MethodKind.StaticConstructor or MethodKind.Destructor))
                AddUsage(w, method.ReturnType, TypeUsageKind.ReturnType, TypeSyntaxOf(firstSyntax));
        }
        else if (member is IPropertySymbol property)
        {
            AddUsage(w, property.Type, TypeUsageKind.Property, TypeSyntaxOf(firstSyntax));
            foreach (var parameter in property.Parameters)
                AddUsage(w, parameter.Type, TypeUsageKind.Parameter, ParameterLocation(c, parameter) ?? firstSyntax);
        }

        // Local functions' own signatures.
        foreach (var local in localIds.Keys.OfType<IMethodSymbol>())
        {
            var localSyntax = local.DeclaringSyntaxReferences[0].GetSyntax(c.CancellationToken);
            foreach (var parameter in local.Parameters)
                AddUsage(w, parameter.Type, TypeUsageKind.Parameter, ParameterLocation(c, parameter) ?? localSyntax);
            AddUsage(w, local.ReturnType, TypeUsageKind.ReturnType, TypeSyntaxOf(localSyntax));
        }

        foreach (var declaration in userDeclarations)
        {
            var syntax = declaration.GetSyntax(c.CancellationToken);
            var model = c.Model(declaration.SyntaxTree);
            foreach (var root in OperationRoots(syntax))
                Walk(w, model.GetOperation(root, c.CancellationToken), memberId, CallerKind.Member);
        }
    }

    /// <summary>Syntax nodes whose IOperation is a body. Property initializers are type-level (see AnalyzeTypeRelationships).</summary>
    private static IEnumerable<SyntaxNode> OperationRoots(SyntaxNode declaration) => declaration switch
    {
        BaseMethodDeclarationSyntax method => [method],
        PropertyDeclarationSyntax { ExpressionBody: { } body } => [body],
        IndexerDeclarationSyntax { ExpressionBody: { } body } => [body],
        BasePropertyDeclarationSyntax property => property.AccessorList?.Accessors
            .Where(a => a.Body is not null || a.ExpressionBody is not null)
            .Cast<SyntaxNode>() ?? [],
        CompilationUnitSyntax unit => [unit], // top-level statements only
        TypeDeclarationSyntax { ParameterList: not null } primary => [primary], // primary constructor (incl. base call)
        _ => [], // positional record property
    };

    private static IEnumerable<SyntaxReference> UserDeclarations(TargetContext c, ISymbol symbol)
        => symbol.DeclaringSyntaxReferences.Where(d => c.Detector.Classify(symbol, d, c.CancellationToken) is null);

    // ------------------------------------------------------------------ IOperation walk

    private static void Walk(WalkContext w, IOperation? operation, string callerId, CallerKind callerKind)
    {
        if (operation is null)
            return;

        switch (operation)
        {
            case INameOfOperation:
                return; // nameof(x.P) is not a read of P

            case ILocalFunctionOperation localFunction:
                var localId = w.LocalIds.GetValueOrDefault(localFunction.Symbol) ?? callerId;
                foreach (var child in operation.ChildOperations)
                    Walk(w, child, localId, CallerKind.Member);
                return;

            case IInvocationOperation invocation:
                HandleInvocation(w, invocation, callerId, callerKind);
                break;

            case IObjectCreationOperation creation:
                if (creation.Constructor is { } constructor)
                    AddCall(w, callerId, callerKind, constructor, CallKind.ObjectCreation, operation);
                if (creation.Type is { } createdType)
                    AddUsage(w, createdType, TypeUsageKind.ObjectCreation, operation.Syntax);
                break;

            case IPropertyReferenceOperation { Property.ContainingType.IsAnonymousType: true }:
                break; // new { id = x }: anonymous-type members are compiler-made, not call targets

            case IPropertyReferenceOperation propertyReference:
                var (get, set) = AccessOf(propertyReference);
                if (get)
                    AddCall(w, callerId, callerKind, propertyReference.Property, CallKind.PropertyGet, operation);
                if (set)
                    AddCall(w, callerId, callerKind, propertyReference.Property, CallKind.PropertySet, operation);
                if (propertyReference.Property.IsStatic)
                    AddUsage(w, propertyReference.Property.ContainingType, TypeUsageKind.StaticMemberAccess, operation.Syntax);
                break;

            case IFieldReferenceOperation { Field.IsStatic: true } fieldReference:
                AddUsage(w, fieldReference.Field.ContainingType, TypeUsageKind.StaticMemberAccess, operation.Syntax);
                break;

            case IMethodReferenceOperation methodReference:
                AddCall(w, callerId, callerKind, methodReference.Method, CallKind.MethodReference, operation);
                if (methodReference.Method is { IsStatic: true, IsExtensionMethod: false, MethodKind: not MethodKind.LocalFunction })
                    AddUsage(w, methodReference.Method.ContainingType, TypeUsageKind.StaticMemberAccess, operation.Syntax);
                break;

            case IBinaryOperation { OperatorMethod: { } op }:
                AddCall(w, callerId, callerKind, op, CallKind.Operator, operation);
                break;
            case IUnaryOperation { OperatorMethod: { } op }:
                AddCall(w, callerId, callerKind, op, CallKind.Operator, operation);
                break;
            case ICompoundAssignmentOperation { OperatorMethod: { } op }:
                AddCall(w, callerId, callerKind, op, CallKind.Operator, operation);
                break;
            case IIncrementOrDecrementOperation { OperatorMethod: { } op }:
                AddCall(w, callerId, callerKind, op, CallKind.Operator, operation);
                break;

            case IConversionOperation conversion:
                if (conversion.OperatorMethod is { } conversionMethod)
                    AddCall(w, callerId, callerKind, conversionMethod, CallKind.Conversion, operation);
                if (!conversion.IsImplicit)
                    AddUsage(w, conversion.Type, TypeUsageKind.Cast, operation.Syntax);
                break;

            case IVariableDeclaratorOperation declarator:
                AddUsage(w, declarator.Symbol.Type, TypeUsageKind.Local, operation.Syntax);
                break;
            case IDeclarationPatternOperation declarationPattern:
                AddUsage(w, declarationPattern.MatchedType, TypeUsageKind.TypeCheck, operation.Syntax);
                break;
            case ITypePatternOperation typePattern:
                AddUsage(w, typePattern.MatchedType, TypeUsageKind.TypeCheck, operation.Syntax);
                break;
            case IIsTypeOperation isType:
                AddUsage(w, isType.TypeOperand, TypeUsageKind.TypeCheck, operation.Syntax);
                break;
            case ITypeOfOperation typeOf:
                AddUsage(w, typeOf.TypeOperand, TypeUsageKind.TypeOf, operation.Syntax);
                break;
            case ICatchClauseOperation catchClause:
                AddUsage(w, catchClause.ExceptionType, TypeUsageKind.Catch, operation.Syntax);
                break;

            case IDynamicInvocationOperation or IDynamicObjectCreationOperation or IDynamicIndexerAccessOperation:
            case IDynamicMemberReferenceOperation when operation.Parent is not IDynamicInvocationOperation:
                Unresolved(w, DiagnosticCodes.DynamicCall,
                    $"Dynamic {DescribeDynamic(operation)} in '{callerId}': bound at runtime, target unknown.", operation);
                break;

            case IFunctionPointerInvocationOperation:
                Unresolved(w, DiagnosticCodes.FunctionPointerCall,
                    $"Function-pointer call in '{callerId}': target unknown.", operation);
                break;

            case IInvalidOperation when !HasInvalidAncestor(operation): // report the outermost broken expression once
                Unresolved(w, DiagnosticCodes.InvalidOperation,
                    $"Code in '{callerId}' could not be bound (compile error): '{Truncate(operation.Syntax.ToString())}'.", operation);
                break;
        }

        foreach (var child in operation.ChildOperations)
            Walk(w, child, callerId, callerKind);
    }

    private static void HandleInvocation(WalkContext w, IInvocationOperation invocation, string callerId, CallerKind callerKind)
    {
        var target = invocation.TargetMethod;

        if (target.MethodKind == MethodKind.DelegateInvoke)
        {
            var delegateType = invocation.Instance?.Type?.ToDisplayString(TypeIds.ReferenceDisplay) ?? target.ContainingType.ToDisplayString(TypeIds.ReferenceDisplay);
            Unresolved(w, DiagnosticCodes.DelegateCall,
                $"Call through delegate of type '{delegateType}' in '{callerId}': runtime target unknown.", invocation);
            return;
        }

        // Implicit base-constructor calls (no ': base(...)' written) are not recorded.
        if (invocation.IsImplicit && target.MethodKind == MethodKind.Constructor)
            return;

        var kind = target.MethodKind == MethodKind.Constructor ? CallKind.ConstructorInitializer : CallKind.Invocation;
        AddCall(w, callerId, callerKind, target, kind, invocation);

        if (target is { IsStatic: true, IsExtensionMethod: false, MethodKind: not MethodKind.LocalFunction })
            AddUsage(w, target.ContainingType, TypeUsageKind.StaticMemberAccess, invocation.Syntax);
        foreach (var typeArgument in target.TypeArguments)
            AddUsage(w, typeArgument, TypeUsageKind.TypeArgument, invocation.Syntax);

        if (IsReflectionApi(target))
        {
            Unresolved(w, DiagnosticCodes.ReflectionCall,
                $"Reflection call '{target.ContainingType.Name}.{target.Name}' in '{callerId}': the member it reaches is unknown.", invocation);
        }

        TryAddDiBinding(w, invocation, callerId);
    }

    /// <summary>Whether a property reference reads, writes, or both.</summary>
    private static (bool Get, bool Set) AccessOf(IPropertyReferenceOperation reference) => reference.Parent switch
    {
        ISimpleAssignmentOperation assignment when assignment.Target == reference => (false, true),
        ICompoundAssignmentOperation compound when compound.Target == reference => (true, true),
        ICoalesceAssignmentOperation coalesce when coalesce.Target == reference => (true, true),
        IIncrementOrDecrementOperation => (true, true),
        _ => (true, false),
    };

    private static bool IsReflectionApi(IMethodSymbol method)
    {
        var type = method.ContainingType;
        var ns = TypeIds.NamespaceName(type.ContainingNamespace);
        return (ns == "System.Reflection" && method.Name is "Invoke" or "GetValue" or "SetValue")
               || (TypeIds.IsType(type, "System", "Activator") && method.Name.StartsWith("CreateInstance", StringComparison.Ordinal))
               || (TypeIds.IsType(type, "System", "Type") && method.Name == "InvokeMember");
    }

    private static bool HasInvalidAncestor(IOperation operation)
    {
        for (var parent = operation.Parent; parent is not null; parent = parent.Parent)
        {
            if (parent is IInvalidOperation)
                return true;
        }
        return false;
    }

    private static string DescribeDynamic(IOperation operation) => operation switch
    {
        IDynamicInvocationOperation => "invocation",
        IDynamicObjectCreationOperation => "object creation",
        IDynamicIndexerAccessOperation => "indexer access",
        _ => "member access",
    };

    private static string Truncate(string text)
    {
        var singleLine = string.Join(' ', text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()));
        return singleLine.Length <= 80 ? singleLine : singleLine[..77] + "...";
    }

    // ------------------------------------------------------------------ calls

    private static void AddCall(WalkContext w, string callerId, CallerKind callerKind, ISymbol target, CallKind kind, IOperation site)
    {
        var c = w.C;
        var definition = target is IMethodSymbol m ? (m.ReducedFrom ?? m).OriginalDefinition : target.OriginalDefinition;

        string? memberId;
        string documentationId;
        string? typeId;
        string assembly;
        bool inSolution;

        if (definition is IMethodSymbol { MethodKind: MethodKind.LocalFunction } && w.LocalIds.TryGetValue(definition, out var localId))
        {
            (memberId, documentationId, typeId, assembly, inSolution) = (localId, localId, w.TypeId, c.Compilation.AssemblyName ?? "", true);
        }
        else
        {
            var reference = Reference(c, definition);
            memberId = reference.MemberId;
            documentationId = reference.DocumentationId;
            assembly = reference.AssemblyName;
            inSolution = memberId is not null;
            typeId = inSolution && definition.ContainingType is { } containing
                ? TypeIds.TypeId(c.State.AssemblyToProject[assembly], TypeIds.MetadataName(containing, c.State.SolutionDirectory))
                : null;
        }

        // Receiver static type (instance calls), so interface/virtual dispatch can be narrowed to subtypes of it.
        var receiver = site switch
        {
            IInvocationOperation invocationSite => invocationSite.Instance,
            IPropertyReferenceOperation propertySite => propertySite.Instance,
            IMethodReferenceOperation methodSite => methodSite.Instance,
            _ => null,
        };
        string? receiverTypeId = null;
        if (receiver is not null && Unwrap(receiver).Type is INamedTypeSymbol receiverType && receiverType.TypeKind != RoslynTypeKind.Error)
            receiverTypeId = ToTypeRef(c, receiverType, definitionDisplay: true).TypeId;

        var key = new CallKey(callerId, callerKind, kind, memberId, documentationId, typeId, assembly, inSolution, receiverTypeId);
        c.State.Relationships.AddCall(key, c.Project.ProjectId, Location(c, site.Syntax), c.TargetFramework, c.TfmOrder);
    }

    // ------------------------------------------------------------------ usages

    private static void AddUsage(WalkContext w, ITypeSymbol? type, TypeUsageKind kind, SyntaxNode location)
    {
        if (type is null)
            return;
        foreach (var named in UsedNamedTypes(type))
        {
            var target = ToTypeRef(w.C, named, definitionDisplay: true);
            if (target.TypeId == w.TypeId)
                continue; // self-use
            w.C.State.Relationships.AddUsage(w.TypeId, target, kind, Location(w.C, location), w.C.TargetFramework, w.C.TfmOrder);
        }
    }

    /// <summary>The named types a type mentions: itself and, recursively, its type arguments, array elements and tuple elements.</summary>
    private static IEnumerable<INamedTypeSymbol> UsedNamedTypes(ITypeSymbol type)
    {
        switch (type)
        {
            case IArrayTypeSymbol array:
                foreach (var t in UsedNamedTypes(array.ElementType))
                    yield return t;
                break;
            case IPointerTypeSymbol pointer:
                foreach (var t in UsedNamedTypes(pointer.PointedAtType))
                    yield return t;
                break;
            case INamedTypeSymbol { IsTupleType: true } tuple:
                foreach (var element in tuple.TupleElements)
                foreach (var t in UsedNamedTypes(element.Type))
                    yield return t;
                break;
            case INamedTypeSymbol { IsAnonymousType: true }:
                break;
            case INamedTypeSymbol named:
                if (named.TypeKind != RoslynTypeKind.Error && !IsKeywordType(named))
                    yield return named;
                foreach (var argument in named.TypeArguments)
                foreach (var t in UsedNamedTypes(argument))
                    yield return t;
                break;
        }
    }

    /// <summary>C# keyword types (int, string, object, decimal, ...) and Nullable&lt;T&gt; itself: never recorded as USES.</summary>
    private static bool IsKeywordType(INamedTypeSymbol type) => type.OriginalDefinition.SpecialType is
        SpecialType.System_Object or SpecialType.System_Void or SpecialType.System_Boolean or SpecialType.System_Char
        or SpecialType.System_SByte or SpecialType.System_Byte or SpecialType.System_Int16 or SpecialType.System_UInt16
        or SpecialType.System_Int32 or SpecialType.System_UInt32 or SpecialType.System_Int64 or SpecialType.System_UInt64
        or SpecialType.System_Decimal or SpecialType.System_Single or SpecialType.System_Double or SpecialType.System_String
        or SpecialType.System_IntPtr or SpecialType.System_UIntPtr or SpecialType.System_Nullable_T;

    private static bool IsInjectableType(ITypeSymbol type)
        => type is INamedTypeSymbol { TypeKind: RoslynTypeKind.Interface or RoslynTypeKind.Class } named
           && !IsKeywordType(named);

    private static void AddAttributeUsages(WalkContext w, ISymbol symbol)
    {
        foreach (var attribute in symbol.GetAttributes())
        {
            if (attribute.AttributeClass is { } attributeClass && attribute.ApplicationSyntaxReference is { } application
                                                               && w.C.Detector.ClassifyTree(application.SyntaxTree, w.C.CancellationToken) is null)
                AddUsage(w, attributeClass, TypeUsageKind.Attribute, application.GetSyntax(w.C.CancellationToken));
        }
    }

    private static void AddInjection(WalkContext w, string constructorId, IParameterSymbol parameter)
    {
        var typeRef = ToTypeRef(w.C, (INamedTypeSymbol)parameter.Type, definitionDisplay: false);
        w.C.State.Relationships.AddInjection(
            new ConstructorInjection(w.TypeId, constructorId, parameter.Name, typeRef, []), w.C.TargetFramework, w.C.TfmOrder);
    }

    private static TypeRef ToTypeRef(TargetContext c, INamedTypeSymbol type, bool definitionDisplay)
    {
        var definition = type.OriginalDefinition;
        var assembly = definition.ContainingAssembly?.Identity.Name ?? "";
        var metadataName = TypeIds.MetadataName(definition, c.State.SolutionDirectory);
        var typeId = c.State.AssemblyToProject.TryGetValue(assembly, out var projectId) ? TypeIds.TypeId(projectId, metadataName) : null;
        var display = (definitionDisplay ? definition : type).ToDisplayString(TypeIds.ReferenceDisplay);
        return new TypeRef(typeId, metadataName, assembly, display);
    }

    // ------------------------------------------------------------------ DI registrations

    private static readonly Dictionary<string, string> DiParameterRoles = new(StringComparer.Ordinal)
    {
        ["services"] = "this",
        ["collection"] = "this",
        ["serviceType"] = "service",
        ["service"] = "service",
        ["implementationType"] = "implementationType",
        ["implementationFactory"] = "factory",
        ["implementationInstance"] = "instance",
        ["instance"] = "instance",
        ["serviceKey"] = "key",
    };

    private static void TryAddDiBinding(WalkContext w, IInvocationOperation invocation, string callerId)
    {
        var target = invocation.TargetMethod;
        var definition = (target.ReducedFrom ?? target).OriginalDefinition;
        if (!IsDiRegistrationMethod(definition, out var lifetime, out var isTryAdd, out var isKeyed))
            return;

        var c = w.C;
        var arguments = new Dictionary<string, IOperation>(StringComparer.Ordinal);
        foreach (var argument in invocation.Arguments)
        {
            var name = argument.Parameter?.Name ?? "";
            if (!DiParameterRoles.TryGetValue(name, out var role))
            {
                Unresolved(w, DiagnosticCodes.DiRegistrationUnresolved,
                    $"DI registration '{definition.Name}' in '{callerId}' has an unrecognized parameter '{name}'; not recorded.", invocation);
                return;
            }
            arguments[role] = argument.Value;
        }

        var typeArguments = target.TypeArguments;
        var service = typeArguments.Length >= 1 ? typeArguments[0] : TypeOfArgument(arguments.GetValueOrDefault("service"));
        if (service is not INamedTypeSymbol namedService)
        {
            Unresolved(w, DiagnosticCodes.DiRegistrationUnresolved,
                $"DI registration '{definition.Name}' in '{callerId}': the service type is not a compile-time type argument or typeof(); not recorded.", invocation);
            return;
        }

        ITypeSymbol? implementation;
        ImplementationKind implementationKind;
        if (typeArguments.Length == 2)
        {
            implementation = typeArguments[1];
            implementationKind = arguments.ContainsKey("factory") ? ImplementationKind.Factory : ImplementationKind.Type;
        }
        else if (arguments.TryGetValue("implementationType", out var implementationTypeArgument))
        {
            implementation = TypeOfArgument(implementationTypeArgument);
            implementationKind = ImplementationKind.Type;
            if (implementation is null)
            {
                Unresolved(w, DiagnosticCodes.DiRegistrationUnresolved,
                    $"DI registration '{definition.Name}' in '{callerId}': the implementation type is not a typeof(); not recorded.", invocation);
                return;
            }
        }
        else if (arguments.TryGetValue("instance", out var instance))
        {
            implementation = Unwrap(instance).Type; // the instance expression's own static type, before conversion
            implementationKind = ImplementationKind.Instance;
        }
        else if (arguments.ContainsKey("factory"))
        {
            implementation = null; // what a factory returns at runtime is not knowable statically
            implementationKind = ImplementationKind.Factory;
        }
        else
        {
            implementation = service; // AddScoped<T>() / AddScoped(typeof(T)): self-registration
            implementationKind = ImplementationKind.Type;
        }

        string? serviceKey = null;
        if (isKeyed)
        {
            var key = arguments.GetValueOrDefault("key");
            // The key parameter is object, so a literal arrives wrapped in an implicit conversion (which has no constant value).
            serviceKey = key is not null && Unwrap(key).ConstantValue is { HasValue: true } constant
                ? constant.Value?.ToString() ?? "null"
                : "<non-constant>";
        }

        var binding = new DiBinding(
            lifetime,
            ToTypeRef(c, namedService, definitionDisplay: false),
            implementation is INamedTypeSymbol namedImplementation ? ToTypeRef(c, namedImplementation, definitionDisplay: false) : null,
            implementationKind,
            definition.GetDocumentationCommentId() ?? definition.ToDisplayString(),
            isTryAdd,
            serviceKey,
            callerId,
            Location(c, invocation.Syntax),
            []);
        c.State.Relationships.AddBinding(binding, c.Project.ProjectId, c.TargetFramework, c.TfmOrder);
    }

    /// <summary>
    /// <c>{Try}Add{Keyed}{Singleton|Scoped|Transient}</c> on ServiceCollectionServiceExtensions or
    /// ServiceCollectionDescriptorExtensions (Microsoft.Extensions.DependencyInjection). Identified by the bound symbol.
    /// </summary>
    private static bool IsDiRegistrationMethod(IMethodSymbol method, out ServiceLifetime lifetime, out bool isTryAdd, out bool isKeyed)
    {
        lifetime = default;
        isTryAdd = false;
        isKeyed = false;

        var type = method.ContainingType;
        if (!TypeIds.IsType(type, "Microsoft.Extensions.DependencyInjection", "ServiceCollectionServiceExtensions")
            && !TypeIds.IsType(type, "Microsoft.Extensions.DependencyInjection.Extensions", "ServiceCollectionDescriptorExtensions"))
            return false;

        var name = method.Name;
        isTryAdd = name.StartsWith("TryAdd", StringComparison.Ordinal);
        var rest = isTryAdd ? name["TryAdd".Length..] : name.StartsWith("Add", StringComparison.Ordinal) ? name["Add".Length..] : null;
        if (rest is null)
            return false;

        isKeyed = rest.StartsWith("Keyed", StringComparison.Ordinal);
        if (isKeyed)
            rest = rest["Keyed".Length..];

        switch (rest)
        {
            case "Singleton": lifetime = ServiceLifetime.Singleton; return true;
            case "Scoped": lifetime = ServiceLifetime.Scoped; return true;
            case "Transient": lifetime = ServiceLifetime.Transient; return true;
            default: return false;
        }
    }

    private static ITypeSymbol? TypeOfArgument(IOperation? operation)
        => operation is null ? null : Unwrap(operation) is ITypeOfOperation typeOf ? typeOf.TypeOperand : null;

    private static IOperation Unwrap(IOperation operation)
    {
        while (operation is IConversionOperation { IsImplicit: true } conversion)
            operation = conversion.Operand;
        return operation;
    }

    // ------------------------------------------------------------------ helpers

    private static void Unresolved(WalkContext w, string code, string message, IOperation operation)
        => w.C.State.Relationships.AddDiagnostic(new AnalysisDiagnostic(
            DiagnosticSeverity.Warning, code, DiagnosticSource.CodeAnalysis, message, w.C.Project.ProjectId,
            Location(w.C, operation.Syntax)));

    private static SourceLocation Location(TargetContext c, SyntaxNode node)
    {
        var span = node.GetLocation().GetLineSpan();
        return new SourceLocation(
            RelativePath(c.State.SolutionDirectory, node.SyntaxTree.FilePath),
            span.StartLinePosition.Line + 1,
            span.EndLinePosition.Line + 1);
    }

    private static SyntaxNode? ParameterLocation(TargetContext c, IParameterSymbol parameter)
        => parameter.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax(c.CancellationToken);

    /// <summary>The type syntax of a declaration (return type, property type, field type), for usage locations.</summary>
    private static SyntaxNode TypeSyntaxOf(SyntaxNode declaration) => declaration switch
    {
        MethodDeclarationSyntax m => m.ReturnType,
        LocalFunctionStatementSyntax l => l.ReturnType,
        OperatorDeclarationSyntax o => o.ReturnType,
        ConversionOperatorDeclarationSyntax co => co.Type,
        BasePropertyDeclarationSyntax p => p.Type,
        VariableDeclaratorSyntax { Parent: VariableDeclarationSyntax v } => v.Type,
        ParameterSyntax { Type: { } t } => t,
        _ => declaration,
    };

    // ------------------------------------------------------------------ state

    private sealed record CallKey(
        string CallerId, CallerKind CallerKind, CallKind Kind, string? MemberId, string DocumentationId,
        string? TypeId, string Assembly, bool InSolution, string? ReceiverTypeId);

    private sealed record UsageKey(string FromTypeId, string? TypeId, string MetadataName, string Assembly);

    private sealed class Aggregate<TValue>(TValue value, List<string> tfmOrder)
    {
        public TValue Value { get; } = value;
        public List<string> TfmOrder { get; } = tfmOrder;
        public HashSet<string> Tfms { get; } = new(StringComparer.OrdinalIgnoreCase);
        public HashSet<SourceLocation> Locations { get; } = [];
        public HashSet<TypeUsageKind> Kinds { get; } = [];

        public List<string> OrderedTfms => TfmOrder.Where(Tfms.Contains).ToList();

        public List<SourceLocation> OrderedLocations
            => Locations.OrderBy(l => l.Path, StringComparer.Ordinal).ThenBy(l => l.StartLine).ThenBy(l => l.EndLine).ToList();
    }

    private sealed class RelationshipState
    {
        private readonly Dictionary<CallKey, Aggregate<CallKey>> _calls = [];
        private readonly Dictionary<UsageKey, Aggregate<TypeRef>> _usages = [];
        private readonly Dictionary<(string, string, string), Aggregate<ConstructorInjection>> _injections = [];
        private readonly Dictionary<string, Aggregate<DiBinding>> _bindings = new(StringComparer.Ordinal);
        private readonly List<AnalysisDiagnostic> _diagnostics = [];
        private readonly HashSet<AnalysisDiagnostic> _seenDiagnostics = [];

        public void AddCall(CallKey key, string projectId, SourceLocation location, string tfm, List<string> tfmOrder)
        {
            if (!_calls.TryGetValue(key, out var aggregate))
                _calls[key] = aggregate = new Aggregate<CallKey>(key, tfmOrder);
            aggregate.Tfms.Add(tfm);
            aggregate.Locations.Add(location);
        }

        public void AddUsage(string fromTypeId, TypeRef target, TypeUsageKind kind, SourceLocation location, string tfm, List<string> tfmOrder)
        {
            var key = new UsageKey(fromTypeId, target.TypeId, target.MetadataName, target.AssemblyName);
            if (!_usages.TryGetValue(key, out var aggregate))
                _usages[key] = aggregate = new Aggregate<TypeRef>(target, tfmOrder);
            aggregate.Tfms.Add(tfm);
            aggregate.Locations.Add(location);
            aggregate.Kinds.Add(kind);
        }

        public void AddInjection(ConstructorInjection injection, string tfm, List<string> tfmOrder)
        {
            var key = (injection.ConstructorId, injection.ParameterName, injection.ParameterType.Display);
            if (!_injections.TryGetValue(key, out var aggregate))
                _injections[key] = aggregate = new Aggregate<ConstructorInjection>(injection, tfmOrder);
            aggregate.Tfms.Add(tfm);
        }

        public void AddBinding(DiBinding binding, string projectId, string tfm, List<string> tfmOrder)
        {
            var key = JsonSerializer.Serialize(binding);
            if (!_bindings.TryGetValue(key, out var aggregate))
                _bindings[key] = aggregate = new Aggregate<DiBinding>(binding, tfmOrder);
            aggregate.Tfms.Add(tfm);
        }

        public void AddDiagnostic(AnalysisDiagnostic diagnostic)
        {
            if (_seenDiagnostics.Add(diagnostic))
                _diagnostics.Add(diagnostic);
        }

        public RelationshipInventory ToInventory(CodeInventory code, IReadOnlyList<ProjectDependency> projectDependencies)
        {
            var memberIds = code.Members.Select(m => m.Id).ToHashSet(StringComparer.Ordinal);
            var typeKinds = code.Types.ToDictionary(t => t.Id, t => t.Kind, StringComparer.Ordinal);

            var typeRelationships = code.Edges
                .Select(e => new TypeRelationship(
                    e.FromTypeId,
                    e.ToTypeId,
                    e.Kind == TypeRelationKind.BaseType || typeKinds.GetValueOrDefault(e.FromTypeId) == Core.Code.TypeKind.Interface
                        ? TypeRelationshipKind.Inherits
                        : TypeRelationshipKind.Implements,
                    e.TargetDisplay,
                    e.TargetFrameworks))
                .OrderBy(r => r.FromTypeId, StringComparer.Ordinal)
                .ThenBy(r => r.ToTypeId, StringComparer.Ordinal)
                .ToList();

            var implementations = code.Members
                .SelectMany(m => m.ImplementedInterfaceMembers
                    .Select(i => new MemberImplementation(i.MemberId, i.DocumentationId, i.AssemblyName, m.Id, MemberImplementationKind.InterfaceImplementation))
                    .Concat(m.OverriddenMember is { } o
                        ? [new MemberImplementation(o.MemberId, o.DocumentationId, o.AssemblyName, m.Id, MemberImplementationKind.Override)]
                        : []))
                .OrderBy(i => i.BaseDocumentationId, StringComparer.Ordinal)
                .ThenBy(i => i.ImplementationMemberId, StringComparer.Ordinal)
                .ToList();

            var calls = _calls.Values
                .Select(a =>
                {
                    var k = a.Value;
                    var targetKind = !k.InSolution ? CallTargetKind.External
                        : memberIds.Contains(k.MemberId!) ? CallTargetKind.SolutionMember
                        : CallTargetKind.SynthesizedMember;
                    return new CallEdge(k.CallerId, k.CallerKind, k.Kind, targetKind, k.MemberId, k.DocumentationId,
                        k.TypeId, k.Assembly, k.ReceiverTypeId, a.OrderedLocations, a.OrderedTfms);
                })
                .OrderBy(e => e.CallerId, StringComparer.Ordinal)
                .ThenBy(e => e.TargetDocumentationId, StringComparer.Ordinal)
                .ThenBy(e => e.Kind)
                .ThenBy(e => e.ReceiverTypeId ?? "", StringComparer.Ordinal)
                .ToList();

            List<TypeUsage> Usages(bool external) => _usages
                .Where(kv => (kv.Key.TypeId is null) == external)
                .Select(kv => new TypeUsage(kv.Key.FromTypeId, kv.Value.Value, kv.Value.Kinds.Order().ToList(), kv.Value.OrderedLocations, kv.Value.OrderedTfms))
                .OrderBy(u => u.FromTypeId, StringComparer.Ordinal)
                .ThenBy(u => u.Target.TypeId ?? u.Target.MetadataName, StringComparer.Ordinal)
                .ThenBy(u => u.Target.AssemblyName, StringComparer.Ordinal)
                .ToList();

            var injections = _injections.Values
                .Select(a => a.Value with { TargetFrameworks = a.OrderedTfms })
                .OrderBy(i => i.ConstructorId, StringComparer.Ordinal)
                .ThenBy(i => i.ParameterName, StringComparer.Ordinal)
                .ToList();

            var bindings = _bindings.Values
                .Select(a => a.Value with { TargetFrameworks = a.OrderedTfms })
                .OrderBy(b => b.Location.Path, StringComparer.Ordinal)
                .ThenBy(b => b.Location.StartLine)
                .ThenBy(b => b.Service.Display, StringComparer.Ordinal)
                .ToList();

            var diagnostics = _diagnostics
                .OrderBy(d => d.ProjectId ?? "", StringComparer.Ordinal)
                .ThenBy(d => d.Location?.Path ?? "", StringComparer.Ordinal)
                .ThenBy(d => d.Location?.StartLine ?? 0)
                .ThenBy(d => d.Code, StringComparer.Ordinal)
                .ThenBy(d => d.Message, StringComparer.Ordinal)
                .ToList();

            return new RelationshipInventory(
                projectDependencies.OrderBy(d => d.FromProjectId, StringComparer.Ordinal).ThenBy(d => d.ToProjectId, StringComparer.Ordinal).ToList(),
                typeRelationships,
                calls,
                implementations,
                Usages(external: false),
                Usages(external: true),
                injections,
                bindings,
                diagnostics);
        }
    }
}
