// Various compiler attributes
global using System.Runtime.CompilerServices;
global using System.Diagnostics.CodeAnalysis;
global using System.Runtime.InteropServices;

[module: SkipLocalsInit]
[assembly: InternalsVisibleTo("Tests")]
[assembly: InternalsVisibleTo("Benchmark")]
[assembly: InternalsVisibleTo("RegressionTools")]
