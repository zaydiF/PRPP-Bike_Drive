# Comfort material calculator

This directory can be copied independently of the desktop application. Add
`MaterialCalculator.cs` to a C# project with a reference to `System.Numerics`,
or build the source into a library from this directory on Windows:

```powershell
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:library /reference:System.Numerics.dll /out:Comfort.Calculator.dll .\MaterialCalculator.cs
```

Supply dictionaries keyed by the product-type and material-type IDs used in
your data store. A material loss is a fraction: `0.008m` represents `0.8%`.
The calculator snapshots the dictionaries when constructed and does not need
a database, application assets, or external packages.

```csharp
using System.Collections.Generic;
using Comfort.Calculator;

var calculator = new MaterialCalculator(
    new Dictionary<int, decimal> { { 1, 3.5m } },
    new Dictionary<int, decimal> { { 1, 0.008m } });

int amount = calculator.Calculate(
    productTypeId: 1, materialTypeId: 1, quantity: 2, length: 2m, width: 3m);
// amount = 43
```

The result is `ceil(quantity × length × width × coefficient × (1 + loss))`.
Use compatible units for length and width; there is no unit conversion.
`Calculate` returns `-1` for nonpositive IDs, quantity or dimensions, unknown
IDs, nonpositive coefficients, loss fractions outside `[0, 1]`, or a result
greater than `Int32.MaxValue`. The input dimensions are C# `decimal` values.
