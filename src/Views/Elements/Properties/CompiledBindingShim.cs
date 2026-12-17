#if AVALONIA11
using System.Linq.Expressions;
using Avalonia.Data.Converters;

namespace ClassicDiagnostics.Avalonia.Views.Elements.Properties;

/// <summary>
///     Minimal stand-in for Avalonia 12's <c>CompiledBinding.Create</c>. Avalonia 11 has no
///     compiled-binding API for code-created controls, so an equivalent reflection binding
///     with the same path is produced instead.
/// </summary>
internal static class CompiledBinding
{
    public static Binding Create<TIn, TOut>(
        Expression<Func<TIn, TOut>> expression,
        object? source = null,
        IValueConverter? converter = null,
        BindingMode mode = BindingMode.Default,
        object? converterParameter = null)
    {
        return new Binding(GetPath(expression))
        {
            Source = source,
            Converter = converter,
            Mode = mode,
            ConverterParameter = converterParameter,
        };
    }

    private static string GetPath(LambdaExpression expression)
    {
        var segments = new Stack<string>();
        Expression? current = expression.Body;
        while (current is MemberExpression member)
        {
            segments.Push(member.Member.Name);
            current = member.Expression;
        }

        return string.Join('.', segments);
    }
}
#endif
