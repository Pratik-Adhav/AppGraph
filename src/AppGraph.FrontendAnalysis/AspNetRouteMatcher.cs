using System.Globalization;
using AppGraph.Core.Frontend;

namespace AppGraph.FrontendAnalysis;

/// <summary>One URL path segment: literal text, or (part of) a value only known at run time.</summary>
internal sealed record UrlSegment(string Text, bool Dynamic, string? Type);

/// <summary>
/// Matches a frontend URL path against ASP.NET Core route templates the way ASP.NET Core routing does: literal segments
/// case-insensitively, parameters (<c>{id}</c>, <c>{id:int}</c>, <c>{id?}</c>, <c>{id=5}</c>, <c>{*rest}</c>) with their
/// constraints, and route precedence (literal before constrained parameter before parameter before optional/catch-all).
/// </summary>
internal static class AspNetRouteMatcher
{
    /// <summary>The URL path as segments; null (with the reason) when its start or host is a run-time value.</summary>
    public static (List<UrlSegment>? Segments, string? Problem, string? Note) PathOf(IReadOnlyList<UrlPart> parts)
    {
        if (parts.Count == 0)
            return (null, "the call has no URL argument", null);
        if (parts[0].Dynamic)
            return (null, $"the URL starts with a value only known at run time ({parts[0].Text})", null);

        var list = parts.ToList();
        var first = list[0].Text;
        string? note = null;
        var schemeEnd = first.IndexOf("://", StringComparison.Ordinal);
        var authorityStart = schemeEnd >= 0 && first[..schemeEnd].All(char.IsLetter) ? schemeEnd + 3 : first.StartsWith("//", StringComparison.Ordinal) ? 2 : -1;
        if (authorityStart >= 0)
        {
            var slash = first.IndexOf('/', authorityStart);
            if (slash < 0)
            {
                if (list.Count > 1)
                    return (null, $"the host is only known at run time ({first}{{{list[1].Text}}})", null);
                first = "/";
            }
            else
            {
                first = first[slash..];
            }
        }
        else if (!first.StartsWith('/'))
        {
            first = "/" + first;
            note = "relative URL: resolved against the application root (<base href=\"/\">)";
        }
        list[0] = list[0] with { Text = first };

        var segments = new List<UrlSegment>();
        var text = "";
        var dynamic = false;
        string? type = null;
        void Flush()
        {
            if (text.Length > 0)
                segments.Add(new UrlSegment(text, dynamic, dynamic ? type : null));
            text = "";
            dynamic = false;
            type = null;
        }

        foreach (var part in list)
        {
            if (part.Dynamic)
            {
                // A value inside a segment ("v{n}") makes the whole segment dynamic; its type is kept when it is the whole segment.
                type = text.Length == 0 && !dynamic ? part.Type : null;
                text += "{" + part.Text + "}";
                dynamic = true;
                continue;
            }
            var literal = part.Text;
            var cut = literal.IndexOfAny(['?', '#']);
            var ends = cut >= 0;
            if (ends)
                literal = literal[..cut];
            var pieces = literal.Split('/');
            for (var i = 0; i < pieces.Length; i++)
            {
                if (i > 0)
                    Flush();
                text += pieces[i];
            }
            if (ends)
                break;
        }
        Flush();
        return (segments, null, note);
    }

    internal sealed record RouteSegment(string Text, bool IsParameter, string? Name, IReadOnlyList<string> Constraints, bool Optional, bool CatchAll, bool Complex);

    public static List<RouteSegment> Parse(string route)
    {
        var result = new List<RouteSegment>();
        foreach (var raw in route.Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            var isSingleParameter = raw.StartsWith('{') && raw.EndsWith('}') && raw.IndexOf('{', 1) < 0;
            if (!raw.Contains('{'))
            {
                result.Add(new RouteSegment(raw, false, null, [], false, false, false));
            }
            else if (!isSingleParameter)
            {
                result.Add(new RouteSegment(raw, true, null, [], false, false, Complex: true)); // e.g. {name}.{ext}
            }
            else
            {
                var inner = raw[1..^1];
                var catchAll = inner.StartsWith('*');
                inner = inner.TrimStart('*');
                var optional = inner.EndsWith('?');
                if (optional)
                    inner = inner[..^1];
                var equals = IndexOutsideParentheses(inner, '=');
                if (equals >= 0)
                {
                    optional = true; // a default value makes it optional for matching
                    inner = inner[..equals];
                }
                var pieces = SplitOutsideParentheses(inner, ':');
                result.Add(new RouteSegment(raw, true, pieces[0], pieces.Skip(1).ToList(), optional, catchAll, false));
            }
        }
        return result;
    }

    /// <summary>
    /// Whether the route matches the URL path; when it does, the precedence (lower is preferred, compared segment by segment)
    /// and what could not be verified.
    /// </summary>
    public static (bool Matches, int[] Precedence, List<string> Unverified) Match(IReadOnlyList<RouteSegment> route, IReadOnlyList<UrlSegment> url)
    {
        var unverified = new List<string>();
        var precedence = route.Select(Rank).ToArray();
        for (var i = 0; i < route.Count; i++)
        {
            var r = route[i];
            if (r.CatchAll)
                return (true, precedence, unverified);
            if (i >= url.Count)
            {
                // Missing trailing segments are fine only for optional parameters (or defaults).
                return route.Skip(i).All(x => x.IsParameter && (x.Optional || x.CatchAll)) ? (true, precedence, unverified) : (false, precedence, unverified);
            }
            var u = url[i];
            if (!r.IsParameter)
            {
                if (u.Dynamic || !string.Equals(u.Text, r.Text, StringComparison.OrdinalIgnoreCase))
                    return (false, precedence, unverified);
                continue;
            }
            if (r.Complex)
            {
                unverified.Add($"segment '{u.Text}' against the complex route segment '{r.Text}' is not verified");
                continue;
            }
            foreach (var constraint in r.Constraints)
            {
                var verdict = u.Dynamic ? CheckType(constraint, u.Type) : CheckLiteral(constraint, u.Text);
                if (verdict == false)
                    return (false, precedence, unverified);
                if (verdict is null)
                    unverified.Add(u.Dynamic
                        ? $"{u.Text}{(u.Type is null ? "" : $" ({u.Type})")} against {{{r.Name}:{constraint}}} cannot be verified"
                        : $"'{u.Text}' against {{{r.Name}:{constraint}}} is not verified");
            }
        }
        return url.Count > route.Count ? (false, precedence, unverified) : (true, precedence, unverified);
    }

    /// <summary>ASP.NET Core route precedence per segment: literal 1, complex 2, constrained parameter 3, parameter 4, optional 5, catch-all 6.</summary>
    private static int Rank(RouteSegment s) => !s.IsParameter ? 1 : s.Complex ? 2 : s.CatchAll ? 6 : s.Optional ? 5 : s.Constraints.Count > 0 ? 3 : 4;

    public static int Compare(int[] a, int[] b)
    {
        for (var i = 0; i < Math.Min(a.Length, b.Length); i++)
        {
            if (a[i] != b[i])
                return a[i].CompareTo(b[i]);
        }
        return b.Length.CompareTo(a.Length); // more segments is more specific
    }

    /// <summary>A literal URL segment against a route constraint: true (satisfies), false (violates), null (cannot evaluate).</summary>
    private static bool? CheckLiteral(string constraint, string value)
    {
        var (name, args) = Split(constraint);
        var inv = CultureInfo.InvariantCulture;
        switch (name)
        {
            case "int": return int.TryParse(value, NumberStyles.Integer, inv, out _);
            case "long": return long.TryParse(value, NumberStyles.Integer, inv, out _);
            case "decimal": return decimal.TryParse(value, NumberStyles.Number, inv, out _);
            case "double": return double.TryParse(value, NumberStyles.Float | NumberStyles.AllowThousands, inv, out _);
            case "float": return float.TryParse(value, NumberStyles.Float | NumberStyles.AllowThousands, inv, out _);
            case "bool": return bool.TryParse(value, out _);
            case "guid": return Guid.TryParse(value, out _);
            case "datetime": return DateTime.TryParse(value, inv, DateTimeStyles.None, out _);
            case "alpha": return value.Length > 0 && value.All(c => c is >= 'a' and <= 'z' or >= 'A' and <= 'Z');
            case "required": return value.Length > 0;
            case "minlength": return Int(args, 0) is { } min ? value.Length >= min : null;
            case "maxlength": return Int(args, 0) is { } max ? value.Length <= max : null;
            case "length":
                return args.Count == 1 && Int(args, 0) is { } exact ? value.Length == exact
                    : args.Count == 2 && Int(args, 0) is { } lo && Int(args, 1) is { } hi ? value.Length >= lo && value.Length <= hi : null;
            case "min": return long.TryParse(value, NumberStyles.Integer, inv, out var v1) && Long(args, 0) is { } mn ? v1 >= mn : false;
            case "max": return long.TryParse(value, NumberStyles.Integer, inv, out var v2) && Long(args, 0) is { } mx ? v2 <= mx : false;
            case "range": return long.TryParse(value, NumberStyles.Integer, inv, out var v3) && Long(args, 0) is { } a && Long(args, 1) is { } b ? v3 >= a && v3 <= b : false;
            default: return null; // regex(...), custom constraints
        }
    }

    /// <summary>A run-time value of a TypeScript type against a constraint. TypeScript has no integer type: number satisfies int/long.</summary>
    private static bool? CheckType(string constraint, string? type)
    {
        var (name, _) = Split(constraint);
        return name switch
        {
            "int" or "long" or "decimal" or "double" or "float" or "min" or "max" or "range" => type == "number" ? true : type == "boolean" ? false : null,
            "bool" => type == "boolean" ? true : type == "number" ? false : null,
            _ => null,
        };
    }

    private static (string Name, IReadOnlyList<string> Args) Split(string constraint)
    {
        var open = constraint.IndexOf('(');
        if (open < 0 || !constraint.EndsWith(')'))
            return (constraint.ToLowerInvariant(), []);
        return (constraint[..open].ToLowerInvariant(), constraint[(open + 1)..^1].Split(',', StringSplitOptions.TrimEntries));
    }

    private static int? Int(IReadOnlyList<string> args, int i) => i < args.Count && int.TryParse(args[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : null;

    private static long? Long(IReadOnlyList<string> args, int i) => i < args.Count && long.TryParse(args[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : null;

    private static int IndexOutsideParentheses(string text, char c)
    {
        var depth = 0;
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] == '(') depth++;
            else if (text[i] == ')') depth--;
            else if (text[i] == c && depth == 0) return i;
        }
        return -1;
    }

    private static List<string> SplitOutsideParentheses(string text, char c)
    {
        var result = new List<string>();
        var depth = 0;
        var start = 0;
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] == '(') depth++;
            else if (text[i] == ')') depth--;
            else if (text[i] == c && depth == 0)
            {
                result.Add(text[start..i]);
                start = i + 1;
            }
        }
        result.Add(text[start..]);
        return result;
    }
}
