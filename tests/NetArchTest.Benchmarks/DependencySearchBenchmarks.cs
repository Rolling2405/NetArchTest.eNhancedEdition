namespace NetArchTest.Benchmarks;

using System.Linq;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Jobs;
using NetArchTest.Rules;

[SimpleJob(RuntimeMoniker.Net80)]
[SimpleJob(RuntimeMoniker.Net100)]
[MemoryDiagnoser]
public class DependencySearchBenchmarks
{
    private Types? _types;

    [GlobalSetup]
    public void Setup()
    {
        _types = Types.InAssembly(typeof(NetArchTest.Rules.Types).Assembly);
    }

    [Benchmark]
    public bool HaveNoDependenciesOnSystem()
    {
        return _types!
            .That()
            .ResideInNamespace("NetArchTest")
            .Should()
            .NotHaveDependencyOnAny("System.Reflection", "System.IO")
            .GetResult()
            .IsSuccessful;
    }

    [Benchmark]
    public int CountTypesWithLinqDependency()
    {
        return _types!
            .That()
            .HaveDependencyOn("System.Linq")
            .GetTypes()
            .Count();
    }
}
