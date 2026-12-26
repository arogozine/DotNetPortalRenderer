global using System.Runtime.CompilerServices;
global using System.Runtime.InteropServices;
global using XyzTuple = (float X, float Y, float Z);

[module: SkipLocalsInit]
[assembly: InternalsVisibleTo("RenderingEngine")]
[assembly: InternalsVisibleTo("Loading")]
[assembly: InternalsVisibleTo("Tests")]
[assembly: InternalsVisibleTo("Benchmark")]
[assembly: InternalsVisibleTo("RegressionTools")]
