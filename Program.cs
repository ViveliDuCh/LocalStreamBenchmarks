using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Running;
using LocalStreamBenchmarks;
using System.IO;
using System.Threading.Tasks;

[MemoryDiagnoser]
[MinIterationCount(3)]  // Fewer iterations for quick testing
[MaxIterationCount(10)]
public class QuickStreamFactoryTests
{
    private string _stringData = null!;

    [Params(100, 10_000)] // Smaller sizes for quick testing
    public int BufferSize;

    [GlobalSetup]
    public void Setup()
    {
        _stringData = new string('A', BufferSize);
    }

    [Benchmark(Baseline = true)]
    public async Task Baseline_CopyToAsync()
    {
        byte[] bytes = System.Text.Encoding.UTF8.GetBytes(_stringData);
        using Stream src = new MemoryStream(bytes, writable: false);
        using Stream dest = new MemoryStream();
        await src.CopyToAsync(dest);
    }

    [Benchmark]
    public async Task StreamFactory_CopyToAsync()
    {
        using Stream src = StreamFactory.StreamFromText(_stringData);
        using Stream dest = new MemoryStream();
        await src.CopyToAsync(dest);
    }
}

class Program
{
    public static void Main(string[] args)
    {
        var config = DefaultConfig.Instance;

        // Run both StreamFactoryTests and ExternalStreamTests
        BenchmarkRunner.Run<StreamFactoryTests>(config, args);
        BenchmarkRunner.Run<ExternalStreamTests>(config, args);

        // Alternative: Use BenchmarkSwitcher to allow selection from command line
        // BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args, config);
    }
}
