using BenchmarkDotNet.Running;
using Spotlight.Benchmarks;

BenchmarkSwitcher.FromAssembly(typeof(SearchBenchmarks).Assembly).Run(args);
