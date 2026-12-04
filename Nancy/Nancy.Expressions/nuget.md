# Nancy.Expressions
## _A Computer Algebra System for Deterministic Network Calculus_

Nancy.Epressions is a C# library the allows to construct, manipulate, visualize, simplify and compute (min,+) and (max,+) expressions using ultimately pseudo-periodic piecewise affine curves.

It is built on top of [Nancy] for the implementation of its operators, but it opens to stronger optimizations thanks to its expression-level view of computations.

Checkout the [webpage](https://rzippo.github.io/nancy/) for tutorials and the full documentation, or the [tutorial notebooks](./examples/) on GitHub to play directly with code.

To walk an expression tree, start with an `IExpression` and enumerate its `Children`.
Each entry is an immediate operand in order, and a leaf has an empty list.

## Expression JSON

System.Text.Json writes and reads a full expression tree by default, including expressions in collections and object properties.

```csharp
IExpression expression = new RationalNumberExpression(2, "x");
string json = System.Text.Json.JsonSerializer.Serialize(expression);
var copy = System.Text.Json.JsonSerializer.Deserialize<IExpression>(json);
```

For named references or custom expression settings, register an `ExpressionSystemJsonConverter` in the serializer options.
With Newtonsoft.Json, use `expression.ToJson()` and the typed `FromJson` shortcuts, or register an `ExpressionNewtonsoftJsonConverter` with the serializer.

System.Text.Json and the Newtonsoft.Json expression shortcuts normally use a depth limit of 64 nested JSON objects and arrays.
Each n-ary operation uses two levels for its node and its operands array.
For deeper trees, pass `new System.Text.Json.JsonSerializerOptions { MaxDepth = 128 }` to both System.Text.Json calls.
When supplying your own `Utf8JsonReader`, set its limit in `JsonReaderOptions.MaxDepth`.
With Newtonsoft.Json, pass `new JsonSerializerSettings { MaxDepth = 128, Converters = { new ExpressionNewtonsoftJsonConverter() } }` to both `JsonConvert` calls.
An explicit `MaxDepth = null` allows unlimited depth on both reads and writes in Newtonsoft.Json.
When registering the converter directly, specify a positive limit if you need a bound on writes as well as reads; Json.NET presents an omitted write limit to the converter as null.

## Academic attribution

This software is an academic product, just like papers are. If you build on someone else's scientific ideas, you will obviously cite their paper reporting these ideas. 
This is standard academic practice. Like it or not, citations are the academic currency. 

```
If you use the Nancy library, or any software including parts of it or derived from it, 
we would appreciate it if you could cite the original paper describing it:

R. Zippo, G. Stea, "Nancy: an efficient parallel Network Calculus library", 
SoftwareX, Volume 19, July 2022, DOI: 10.1016/j.softx.2022.101178
```

The MIT license allows you to use this software for almost any purpose. However, if you use or include this software or its code (in full or in part) in your own, the fact that you are doing so in full compliance to the license does not exempt you from following standard academic practices regarding attribution and citation. 
This means that it is still your duty to ensure that users of your software:

  1. know that it use or includes our work, and 
  
  2. they can cite the above paper for correct attribution (along with your own work, possibly). 

The above two requirements are met, for open source projects, if you report the statement above in the readme of any code that uses or includes ours. 
