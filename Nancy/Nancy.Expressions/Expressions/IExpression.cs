using Unipi.Nancy.Expressions.Utility;
using Unipi.Nancy.Expressions.Nodes;
using Unipi.Nancy.Expressions.Visitors;

namespace Unipi.Nancy.Expressions;

/// <summary>
/// Core interface for Nancy expressions.
/// Does not specify its return or operand types, and therefore no operation.
/// </summary>
/// <remarks>
/// To be used as a common root for simple variable assignments.
/// To have computation methods, see casts to other types like <see cref="CurveExpression"/> or <see cref="RationalExpression"/>.
/// </remarks>
[System.Text.Json.Serialization.JsonConverter(typeof(Json.ExpressionSystemJsonConverter))]
public interface IExpression
{
    /// <summary>
    /// The immediate operands in order, or an empty list for a leaf.
    /// </summary>
    /// <remarks>
    /// A binary expression gives its left operand first.
    /// Reading the list preserves the operand instances and does not compute them.
    /// The unary, binary and n-ary expression interfaces supply their operands here.
    /// </remarks>
    public IReadOnlyList<IExpression> Children => [];

    /// <summary>
    /// The name of the expression.
    /// </summary>
    /// <remarks>
    /// Names collide across reassignment: binding the same script variable twice produces two expressions carrying the same <see cref="Name"/>, and this property alone cannot tell them apart.
    /// Where that distinction matters, see <see cref="Generation"/>.
    /// </remarks>
    public string Name { get; }

    /// <summary>
    /// A caller-supplied marker for which binding of <see cref="Name"/> produced this expression, across repeated reassignment of the same script variable.
    /// </summary>
    /// <remarks>
    /// The library stores this value as given, and neither assigns nor interprets it, the same way it treats <see cref="Name"/>.
    /// </remarks>
    public int Generation { get; }
    
    /// <summary>
    /// Formats the expression in LaTeX.
    /// </summary>
    /// <param name="depth">Level of the expression tree up to which to print the expression fully expanded.</param>
    /// <param name="showRationalsAsName">
    /// If true, shows rational numbers with their expression name in place of their value.
    /// </param>
    public string ToLatexString(
        int depth = 20,
        bool showRationalsAsName = false
    );

    /// <summary>
    /// Returns the representation of the expression using characters of the Unicode character set.
    /// </summary>
    /// <param name="depth">Level of the expression tree up to which to print the expression fully expanded.</param>
    /// <param name="showRationalsAsName">
    /// If true, shows rational numbers with their expression name in place of their value.
    /// </param>
    public string ToUnicodeString(
        int depth = 20,
        bool showRationalsAsName = false
    );

    /// <summary>
    /// Returns the representation of the expression as MPPG source text, valid under syntax version 1.3,
    /// or 1.4 if the expression uses a monotonicity closure ($\mathrm{UND}$, $\mathrm{LND}$, $\mathrm{UNI}$, $\mathrm{LNI}$).
    /// </summary>
    /// <param name="depth">Level of the expression tree up to which to print the expression fully expanded.</param>
    /// <param name="showRationalsAsName">
    /// If true, shows rational numbers with their expression name in place of their value.
    /// </param>
    /// <exception cref="Visitors.MppgFormattingException">
    /// If the expression contains an operation for which the MPPG syntax has no notation.
    /// </exception>
    /// <remarks>
    /// The result is a single expression, with no statement around it, and does not require the expression to be computed.
    /// It only parses in a context where the names it uses are declared.
    /// </remarks>
    public string ToMppgString(
        int depth = 20,
        bool showRationalsAsName = false
    );

    /// <summary>
    /// Represents the expression in textual format.
    /// </summary>
    public string ToString();

    /// <summary>
    /// Returns the serialization of the expression in JSON format, as the whole tree of its nodes.
    /// </summary>
    /// <remarks>
    /// Written by <see cref="Json.ExpressionNewtonsoftJsonConverter"/> with its defaults; its documentation gives the format.
    /// For trees deeper than 64 nested JSON objects and arrays, register the converter with a larger <see cref="Newtonsoft.Json.JsonSerializerSettings.MaxDepth"/>.
    /// </remarks>
    public string ToJson();

    /// <summary>
    /// True if the expression has already been computed.
    /// </summary>
    public bool IsComputed { get; }

    /// <summary>
    /// Discards the value this expression remembers, and the values of its subtree where <paramref name="scope"/> says so.
    /// </summary>
    /// <param name="scope">How far down the expression the cached values are discarded.</param>
    /// <param name="force">
    /// If true, discards everything a computation left behind, so that computing again repeats all of its work:
    /// every value but a leaf's, however cheap, every cached predicate, and the properties cached by the value a leaf holds.
    /// Also discards retained computation exceptions, allowing the cleared nodes to retry.
    /// For timing a computation from a cold start.
    /// </param>
    /// <remarks>
    /// An expression's operands can belong to another hierarchy, as a horizontal deviation's curve operands do, so a node clearing its subtree reaches children whose value type it does not name.
    /// </remarks>
    public void ClearValueCache(CacheClearScope scope = CacheClearScope.Subtree, bool force = false);

    /// <summary>
    /// Computes the expression, without returning its result.
    /// </summary>
    /// <remarks>
    /// Useful to perform operations through the <see cref="IExpression"/> interface, avoiding unnecessary casts.
    /// A cast to <see cref="IGenericExpression{T}"/> is needed to access the computed result value.
    /// </remarks>
    public void ComputeWithoutResult();
    
    /// <summary>
    /// Evaluates the computational complexity of the expression.
    /// </summary>
    /// <returns>The value representative of the complexity of the expression</returns>
    public double Estimate();
    
    /// <summary>
    /// This method can be used as a starting point to build a symbolic path through the expression.
    /// </summary>
    /// <returns>Returns the position of the root of the expression</returns>
    public ExpressionPosition RootPosition();
}