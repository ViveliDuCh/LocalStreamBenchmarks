using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Diagnosers;
using CommunityToolkit.HighPerformance;
using Nerdbank.Streams;
using System;
using System.Buffers;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Intrinsics.Arm;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
#if WINDOWS
using BenchmarkDotNet.Diagnostics.Windows;
#endif

namespace LocalStreamBenchmarks;

/// <summary>
/// Benchmarks for StreamFactory methods comparing against CommunityToolkit.HighPerformance and NerdBank's approaches.
/// </summary>
//[MinIterationCount(3)]  // Fewer iterations for quick testing
//[MaxIterationCount(10)]
#if WINDOWS
[EtwProfiler] // ETW (Event Tracing for Windows) - Windows only
#endif
[EventPipeProfiler(EventPipeProfile.CpuSampling)]
[MemoryDiagnoser]
[GroupBenchmarksBy(BenchmarkLogicalGroupRule.ByCategory)]
[CategoriesColumn]
[BenchmarkCategory("ExternalStreamTests")]
public class ExternalStreamTests
{
    private byte[] _readWriteBuffer;
    private byte[] _byteData;

    [Params(1, 100, 100_000, 100_000_000)]
    public int BufferSize;

    [GlobalSetup]
    public void GlobalSetup()
    {
        // Initialize read/write buffer (largest size needed for UTF-8 expansion)
        _readWriteBuffer = new byte[BufferSize * 4]; // UTF-8 can expand up to 4x

        // Initialize byte data with random values
        _byteData = new byte[BufferSize];
        new Random(42).NextBytes(_byteData);
    }

    // Baseline for Memory and ROM: MemoryStream
    // ----- Creo que es mejor hacer wrap del byte array directamente para los casos de write
    // En Read se use el otro arreglo, en write creo que deberia leerse de _byteData
    // No y aparte ese es el arreglo del que se lee en el read() entonces debe tener info!!
    // CAMBIAR EL ARREGLO QUE SE PONE EN WRITE() A _byteData********
    private Stream GetMemoryStream_Baseline() => new MemoryStream(_byteData);

    // Baseline for sequence: MemoryStream
    private Stream GetReadOnlyDataStream_Sequence_Baseline()
    {
        var sequence = new ReadOnlySequence<byte>(_byteData);
        byte[] array = sequence.ToArray();
        return new MemoryStream(array, writable: false);
    }

    // CommunityToolkit: writable Memory<byte> stream
    private Stream GetCommunityToolkit_MemoryStream() => _byteData.AsMemory().AsStream();

    // CommunityToolkit: ReadOnlyMemory<byte> stream
    private Stream GetCommunityToolkit_MemoryStream_ROM()
        => new ReadOnlyMemory<byte>(_byteData).AsStream();

    // CommunityToolkit: ReadOnlySequence<byte> stream
    private Stream GetCommunityToolkit_ReadOnlySequenceStream() 
        => CommunityToolkit.HighPerformance.ReadOnlySequenceExtensions.AsStream(new ReadOnlySequence<byte>(_byteData));

    // NerdBank:  ReadOnlySequence<byte> stream
    private Stream GetNerdBank_ReadOnlySequenceStream()
        => Nerdbank.Streams.StreamExtensions.AsStream(new ReadOnlySequence<byte>(_byteData));

    // Factory: writable Memory<byte> stream
    private Stream GetWritableDataStream() => StreamFactory.StreamFromWritableData(_byteData.AsMemory());

    // Factory: ReadOnlyMemory<byte> stream
    private Stream GetReadOnlyDataStream_ROM() => StreamFactory.StreamFromReadOnlyData(_byteData.AsMemory());

    // Factory: ReadOnlySequence<byte> stream
    private Stream GetReadOnlyDataStream_Sequence() => StreamFactory.StreamFromReadOnlyData(new ReadOnlySequence<byte>(_byteData));

    // ------------------------ ComunityToolkit.HighPerformance------------------------
    
    // ReadByte
    // Baseline: CommunityToolkit.HighPerformance - Memory
    [BenchmarkCategory("ComToolkit_ReadByte_Memory"), Benchmark(Baseline = true)]
    public void ReadByte_Memory_Baseline()
    {
        using Stream stream = GetCommunityToolkit_MemoryStream();
        while (stream.ReadByte() != -1) ;
    }

    [BenchmarkCategory("ComToolkit_ReadByte_Memory"), Benchmark]
    public void ReadByte_Memory()
    {
        using Stream stream = GetWritableDataStream();
        while (stream.ReadByte() != -1) ;
    }

    // Baseline: CommunityToolkit.HighPerformance - ROM
    [BenchmarkCategory("ComToolkit_ReadByte_ROM"), Benchmark(Baseline = true)]
    public void ReadByte_ROM_Baseline()
    {
        using Stream stream = GetCommunityToolkit_MemoryStream_ROM();
        while (stream.ReadByte() != -1) ;
    }

    [BenchmarkCategory("ComToolkit_ReadByte_ROM"), Benchmark]
    public void ReadByte_ROM()
    {
        using Stream stream = GetReadOnlyDataStream_ROM();
        while (stream.ReadByte() != -1) ;
    }

    // Baseline: CommunityToolkit.HighPerformance - Sequence
    [BenchmarkCategory("ComToolkit_ReadByte_Sequence"), Benchmark(Baseline = true)]
    public void ReadByte_Sequence_Baseline()
    {
        using Stream stream = GetCommunityToolkit_ReadOnlySequenceStream();
        while (stream.ReadByte() != -1) ;
    }

    [BenchmarkCategory("ComToolkit_ReadByte_Sequence"), Benchmark]
    public void ReadByte_Sequence()
    {
        using Stream stream = GetReadOnlyDataStream_Sequence();
        while (stream.ReadByte() != -1) ;
    }

    // ReadByteArray
    // Baseline: CommunityToolkit.HighPerformance - Memory
    [BenchmarkCategory("ComToolkit_ReadByteArray_Memory"), Benchmark(Baseline = true)]
    public void ReadByteArray_Memory_Baseline()
    {
        using Stream stream = GetCommunityToolkit_MemoryStream();
        while (stream.Read(_readWriteBuffer, 0, _readWriteBuffer.Length) > 0) ;
    }

    [BenchmarkCategory("ComToolkit_ReadByteArray_Memory"), Benchmark]
    public void ReadByteArray_Memory()
    {
        using Stream stream = GetWritableDataStream();
        while (stream.Read(_readWriteBuffer, 0, _readWriteBuffer.Length) > 0) ;
    }

    // Baseline: CommunityToolkit.HighPerformance - ROM
    [BenchmarkCategory("ComToolkit_ReadByteArray_ROM"), Benchmark(Baseline = true)]
    public void ReadByteArray_ROM_Baseline()
    {
        using Stream stream = GetCommunityToolkit_MemoryStream_ROM();
        while (stream.Read(_readWriteBuffer, 0, _readWriteBuffer.Length) > 0) ;
    }

    [BenchmarkCategory("ComToolkit_ReadByteArray_ROM"), Benchmark]
    public void ReadByteArray_ROM()
    {
        using Stream stream = GetReadOnlyDataStream_ROM();
        while (stream.Read(_readWriteBuffer, 0, _readWriteBuffer.Length) > 0) ;
    }

    // Baseline: CommunityToolkit.HighPerformance - Sequence
    [BenchmarkCategory("ComToolkit_ReadByteArray_Sequence"), Benchmark(Baseline = true)]
    public void ReadByteArray_Sequence_Baseline()
    {
        using Stream stream = GetCommunityToolkit_ReadOnlySequenceStream();
        while (stream.Read(_readWriteBuffer, 0, _readWriteBuffer.Length) > 0) ;
    }

    [BenchmarkCategory("ComToolkit_ReadByteArray_Sequence"), Benchmark]
    public void ReadByteArray_Sequence()
    {
        using Stream stream = GetReadOnlyDataStream_Sequence();
        while (stream.Read(_readWriteBuffer, 0, _readWriteBuffer.Length) > 0) ;
    }

#if NET9_0_OR_GREATER
    // ReadSpan
    // Baseline: CommunityToolkit.HighPerformance - Memory
    [BenchmarkCategory("ComToolkit_ReadSpan_Memory"), Benchmark(Baseline = true)]
    public void ReadSpan_Memory_Baseline()
    {
        using Stream stream = GetCommunityToolkit_MemoryStream();
        while (stream.Read(_readWriteBuffer) > 0) ;
    }

    [BenchmarkCategory("ComToolkit_ReadSpan_Memory"), Benchmark]
    public void ReadSpan_Memory()
    {
        using Stream stream = GetWritableDataStream();
        while (stream.Read(_readWriteBuffer) > 0) ;
    }

    // Baseline: CommunityToolkit.HighPerformance - ROM
    [BenchmarkCategory("ComToolkit_ReadSpan_ROM"), Benchmark(Baseline = true)]
    public void ReadSpan_ROM_Baseline()
    {
        using Stream stream = GetCommunityToolkit_MemoryStream_ROM();
        while (stream.Read(_readWriteBuffer) > 0) ;
    }

    [BenchmarkCategory("ComToolkit_ReadSpan_ROM"), Benchmark]
    public void ReadSpan_ROM()
    {
        using Stream stream = GetReadOnlyDataStream_ROM();
        while (stream.Read(_readWriteBuffer) > 0) ;
    }

    // Baseline: CommunityToolkit.HighPerformance - Sequence
    [BenchmarkCategory("ComToolkit_ReadSpan_Sequence"), Benchmark(Baseline = true)]
    public void ReadSpan_Sequence_Baseline()
    {
        using Stream stream = GetCommunityToolkit_ReadOnlySequenceStream();
        while (stream.Read(_readWriteBuffer) > 0) ;
    }

    [BenchmarkCategory("ComToolkit_ReadSpan_Sequence"), Benchmark]
    public void ReadSpan_Sequence()
    {
        using Stream stream = GetReadOnlyDataStream_Sequence();
        while (stream.Read(_readWriteBuffer) > 0) ;
    }

    // ReadAsync
    // Baseline: CommunityToolkit.HighPerformance - Memory
    [BenchmarkCategory("ComToolkit_ReadAsync_Memory"), Benchmark(Baseline = true)]
    public async Task ReadAsync_Memory_Baseline()
    {
        using Stream stream = GetCommunityToolkit_MemoryStream();
        while (await stream.ReadAsync(_readWriteBuffer, 0, _readWriteBuffer.Length, CancellationToken.None) > 0) ;
    }

    [BenchmarkCategory("ComToolkit_ReadAsync_Memory"), Benchmark]
    public async Task ReadAsync_Memory()
    {
        using Stream stream = GetWritableDataStream();
        while (await stream.ReadAsync(_readWriteBuffer, 0, _readWriteBuffer.Length, CancellationToken.None) > 0) ;
    }

    // Baseline: CommunityToolkit.HighPerformance - ROM
    [BenchmarkCategory("ComToolkit_ReadAsync_ROM"), Benchmark(Baseline = true)]
    public async Task ReadAsync_ROM_Baseline()
    {
        using Stream stream = GetCommunityToolkit_MemoryStream_ROM();
        while (await stream.ReadAsync(_readWriteBuffer, 0, _readWriteBuffer.Length, CancellationToken.None) > 0) ;
    }

    [BenchmarkCategory("ComToolkit_ReadAsync_ROM"), Benchmark]
    public async Task ReadAsync_ROM()
    {
        using Stream stream = GetReadOnlyDataStream_ROM();
        while (await stream.ReadAsync(_readWriteBuffer, 0, _readWriteBuffer.Length, CancellationToken.None) > 0) ;
    }

    // Baseline: CommunityToolkit.HighPerformance - Sequence
    [BenchmarkCategory("ComToolkit_ReadAsync_Sequence"), Benchmark(Baseline = true)]
    public async Task ReadAsync_Sequence_Baseline()
    {
        using Stream stream = GetCommunityToolkit_ReadOnlySequenceStream();
        while (await stream.ReadAsync(_readWriteBuffer, 0, _readWriteBuffer.Length, CancellationToken.None) > 0) ;
    }

    [BenchmarkCategory("ComToolkit_ReadAsync_Sequence"), Benchmark]
    public async Task ReadAsync_Sequence()
    {
        using Stream stream = GetReadOnlyDataStream_Sequence();
        while (await stream.ReadAsync(_readWriteBuffer, 0, _readWriteBuffer.Length, CancellationToken.None) > 0) ;
    }

    // ReadAsyncMemory
    // Baseline: CommunityToolkit.HighPerformance - Memory
    [BenchmarkCategory("ComToolkit_ReadAsyncMemory_Memory"), Benchmark(Baseline = true)]
    public async Task ReadAsyncMemory_Memory_Baseline()
    {
        using Stream stream = GetCommunityToolkit_MemoryStream();
        while (await stream.ReadAsync(_readWriteBuffer, CancellationToken.None) > 0) ;
    }

    [BenchmarkCategory("ComToolkit_ReadAsyncMemory_Memory"), Benchmark]
    public async Task ReadAsyncMemory_Memory()
    {
        using Stream stream = GetWritableDataStream();
        while (await stream.ReadAsync(_readWriteBuffer, CancellationToken.None) > 0) ;
    }

    // Baseline: CommunityToolkit.HighPerformance - ROM
    [BenchmarkCategory("ComToolkit_ReadAsyncMemory_ROM"), Benchmark(Baseline = true)]
    public async Task ReadAsyncMemory_ROM_Baseline()
    {
        using Stream stream = GetCommunityToolkit_MemoryStream_ROM();
        while (await stream.ReadAsync(_readWriteBuffer, CancellationToken.None) > 0) ;
    }

    [BenchmarkCategory("ComToolkit_ReadAsyncMemory_ROM"), Benchmark]
    public async Task ReadAsyncMemory_ROM()
    {
        using Stream stream = GetReadOnlyDataStream_ROM();
        while (await stream.ReadAsync(_readWriteBuffer, CancellationToken.None) > 0) ;
    }

    // Baseline: CommunityToolkit.HighPerformance - Sequence
    [BenchmarkCategory("ComToolkit_ReadAsyncMemory_Sequence"), Benchmark(Baseline = true)]
    public async Task ReadAsyncMemory_Sequence_Baseline()
    {
        using Stream stream = GetCommunityToolkit_ReadOnlySequenceStream();
        while (await stream.ReadAsync(_readWriteBuffer, CancellationToken.None) > 0) ;
    }

    [BenchmarkCategory("ComToolkit_ReadAsyncMemory_Sequence"), Benchmark]
    public async Task ReadAsyncMemory_Sequence()
    {
        using Stream stream = GetReadOnlyDataStream_Sequence();
        while (await stream.ReadAsync(_readWriteBuffer, CancellationToken.None) > 0) ;
    }
#endif
    // -------------------------- NerdBank-----------------------------
    // ReadByte
    // Baseline: NerdBank
    [BenchmarkCategory("NerdBank_ReadByte_Sequence"), Benchmark(Baseline = true)]
    public void NerdBank_ReadByte_Sequence_Baseline()
    {
        using Stream stream = GetNerdBank_ReadOnlySequenceStream();
        while (stream.ReadByte() != -1) ;
    }

    [BenchmarkCategory("NerdBank_ReadByte_Sequence"), Benchmark]
    public void NerdBank_ReadByte_Sequence()
    {
        using Stream stream = GetReadOnlyDataStream_Sequence();
        while (stream.ReadByte() != -1) ;
    }

    // ReadByteArray
    // Baseline: MemoryStream
    [BenchmarkCategory("NerdBank_ReadByteArray_Sequence"), Benchmark(Baseline = true)]
    public void NerdBank_ReadByteArray_Sequence_Baseline()
    {
        using Stream stream = GetNerdBank_ReadOnlySequenceStream();
        while (stream.Read(_readWriteBuffer, 0, _readWriteBuffer.Length) > 0) ;
    }

    [BenchmarkCategory("NerdBank_ReadByteArray_Sequence"), Benchmark]
    public void NerdBank_ReadByteArray_Sequence()
    {
        using Stream stream = GetReadOnlyDataStream_Sequence();
        while (stream.Read(_readWriteBuffer, 0, _readWriteBuffer.Length) > 0) ;
    }

#if NET9_0_OR_GREATER
    // ReadSpan
    // Baseline: MemoryStream
    [BenchmarkCategory("NerdBank_ReadSpan_Sequence"), Benchmark(Baseline = true)]
    public void NerdBank_ReadSpan_Sequence_Baseline()
    {
        using Stream stream = GetNerdBank_ReadOnlySequenceStream();
        while (stream.Read(_readWriteBuffer) > 0) ;
    }

    // ReadOnlySequence<byte>
    [BenchmarkCategory("NerdBank_ReadSpan_Sequence"), Benchmark]
    public void NerdBank_ReadSpan_Sequence()
    {
        using Stream stream = GetReadOnlyDataStream_Sequence();
        while (stream.Read(_readWriteBuffer) > 0) ;
    }

    // ReadAsync
    // Baseline: MemoryStream
    [BenchmarkCategory("NerdBank_ReadAsync_Sequence"), Benchmark(Baseline = true)]
    public async Task NerdBank_ReadAsync_Sequence_Baseline()
    {
        using Stream stream = GetNerdBank_ReadOnlySequenceStream();
        while (await stream.ReadAsync(_readWriteBuffer, 0, _readWriteBuffer.Length, CancellationToken.None) > 0) ;
    }

    [BenchmarkCategory("NerdBank_ReadAsync_Sequence"), Benchmark]
    public async Task NerdBank_ReadAsync_Sequence()
    {
        using Stream stream = GetReadOnlyDataStream_Sequence();
        while (await stream.ReadAsync(_readWriteBuffer, 0, _readWriteBuffer.Length, CancellationToken.None) > 0) ;
    }

    // ReadAsyncMemory
    // Baseline: MemoryStream
    [BenchmarkCategory("NerdBank_ReadAsyncMemory_Sequence"), Benchmark(Baseline = true)]
    public async Task NerdBank_ReadAsyncMemory_Sequence_Baseline()
    {
        using Stream stream = GetNerdBank_ReadOnlySequenceStream();
        while (await stream.ReadAsync(_readWriteBuffer, CancellationToken.None) > 0) ;
    }

    [BenchmarkCategory("NerdBank_ReadAsyncMemory_Sequence"), Benchmark]
    public async Task NerdBank_ReadAsyncMemory_Sequence()
    {
        using Stream stream = GetReadOnlyDataStream_Sequence();
        while (await stream.ReadAsync(_readWriteBuffer, CancellationToken.None) > 0) ;
    }
#endif
}

