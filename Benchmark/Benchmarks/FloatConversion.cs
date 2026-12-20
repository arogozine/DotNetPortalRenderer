using BenchmarkDotNet.Attributes;

namespace Benchmark;

[DisassemblyDiagnoser(printSource: true, exportCombinedDisassemblyReport: true)]
public class FloatConversion
{
    private readonly float[] _meh;

    public FloatConversion()
    {
        _meh = new float[5000];
        var rand = new Random();

        for (int i = 0; i < _meh.Length; i++)
        {
            _meh[i] = rand.NextSingle();
        }
    }

    [Benchmark(Baseline = true)]
    public int StandardCastFloatAsInt() {
        int ans = 0;
        for (int i = 0; i < _meh.Length; i++)
        {
            ans = (int)_meh[i];
        }
        return ans;
    }

    [Benchmark()]
    public int StandardCastFloatAsIntNative()
    {
        int ans = 0;
        for (int i = 0; i < _meh.Length; i++)
        {
            ans = float.ConvertToIntegerNative<int>(_meh[i]);
        }
        return ans;
    }
}
