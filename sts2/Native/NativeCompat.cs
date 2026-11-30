using System.Reflection;
using System.Runtime.ExceptionServices;

namespace SpireLegacy;

/// <summary>
/// Binds native members whose compiled signature differs between supported game branches
/// (for example an optional parameter added on one branch). The DLL is built against one
/// branch, so a direct call fails with MissingMethodException on the other.
/// Picks the overload whose leading parameters accept the given arguments and whose
/// remaining parameters are optional, then fills those with their defaults.
/// </summary>
public static class NativeCompat
{
    private const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    public static object? Call(Type type, object? target, string name, params object?[] args)
    {
        var method = Pick(type.GetMethods(All).Where(m => m.Name == name && m.IsStatic == (target == null)), args)
            ?? throw new MissingMethodException(type.FullName, name);
        return Unwrap(() => method.Invoke(target, Fill(method, args)));
    }

    public static T New<T>(params object?[] args)
    {
        var ctor = Pick(typeof(T).GetConstructors(All), args)
            ?? throw new MissingMethodException(typeof(T).FullName, ".ctor");
        return (T)Unwrap(() => ctor.Invoke(Fill(ctor, args)))!;
    }

    // Rethrow the native exception itself, so callers catching e.g. IOException behave as with a direct call.
    private static object? Unwrap(Func<object?> invoke)
    {
        try { return invoke(); }
        catch (TargetInvocationException e) when (e.InnerException != null) { ExceptionDispatchInfo.Capture(e.InnerException).Throw(); throw; }
    }

    private static TMember? Pick<TMember>(IEnumerable<TMember> members, object?[] args) where TMember : MethodBase =>
        members.Where(m => Accepts(m.GetParameters(), args)).OrderBy(m => m.GetParameters().Length).FirstOrDefault();

    private static bool Accepts(ParameterInfo[] ps, object?[] args) =>
        ps.Length >= args.Length
        && ps.Take(args.Length).Zip(args).All(x => x.Second == null
            ? !x.First.ParameterType.IsValueType || Nullable.GetUnderlyingType(x.First.ParameterType) != null
            : x.First.ParameterType.IsInstanceOfType(x.Second))
        && ps.Skip(args.Length).All(p => p.HasDefaultValue);

    private static object?[] Fill(MethodBase m, object?[] args) =>
        args.Concat(m.GetParameters().Skip(args.Length).Select(p => p.DefaultValue)).ToArray();
}
