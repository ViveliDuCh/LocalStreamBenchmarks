using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Diagnosers;
using BenchmarkDotNet.Running;
using MyBenchmarks;
using System;
using System.Buffers;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

#if WINDOWS
using BenchmarkDotNet.Diagnostics.Windows;
#endif

namespace LocalStreamBenchmarks;

/// <summary>
/// Benchmarks for StreamFactory methods comparing against traditional MemoryStream approaches.
/// </summary>
[MinIterationCount(3)]  // Fewer iterations for quick testing
[MaxIterationCount(10)]
#if WINDOWS
[EtwProfiler] // ETW - Event Tracing for Windows
#endif
[EventPipeProfiler(EventPipeProfile.CpuSampling)]
[MemoryDiagnoser]
[GroupBenchmarksBy(BenchmarkLogicalGroupRule.ByCategory)]
[CategoriesColumn]
[BenchmarkCategory("Libraries")]
public class StreamFactoryTests
{
    private byte[] _readWriteBuffer;
    private byte[] _byteData;
    private string _stringData;
    private char[] _charData;

    [Params(1, 100, 100_000, 100_000_000)]
    public int BufferSize;

// This version is for dotnet/performance style benchmarks that has categories to decide which benchmarks to run so the setup is selective to that
// In this version, we run all benchmarks, so it makes sense to have a single global setup
//    // Setup for byte data read operations
//    [GlobalSetup(Targets = new[] {
//            nameof(ReadOnlyData_ReadByte_Baseline),
//            nameof(WritableData_ReadByte),
//            nameof(ReadOnlyData_ReadByte_ROM),
//            nameof(ReadOnlyData_ReadByteArray_Baseline),
//            nameof(Writable_ReadByteArray),
//            nameof(ReadOnlyData_ReadByteArray_ROM),
//#if NET9_0_OR_GREATER
//            nameof(ReadOnlyData_ReadSpan),
//            nameof(Writable_ReadSpan),
//            nameof(ReadOnlyData_ReadSpan_ROM),
//            nameof(ReadOnlyData_ReadAsync),
//            nameof(Writable_ReadAsync),
//            nameof(ReadOnlyData_ReadAsync_ROM),
//            nameof(ReadOnlyData_ReadAsyncMemory),
//            nameof(Writable_ReadAsyncMemory),
//            nameof(ReadOnlyData_ReadAsyncMemory_ROM),
//#endif
//        })]
//    public void ReadOnlyData_ReadSetup()
//    {
//        _readWriteBuffer = new byte[BufferSize];
//        _byteData = new byte[BufferSize];
//        new Random(42).NextBytes(_byteData);
//    }

//    // Setup for byte data write operations
//    [GlobalSetup(Targets = new[] {
//            nameof(ReadOnlyData_WriteByte_Baseline),
//            nameof(WritableData_WriteByte),
//            nameof(WritableData_WriteByteArray_Baseline),
//            nameof(WritableData_WriteByteArray),
//#if NET9_0_OR_GREATER
//            nameof(WritableData_WriteSpan_Baseline),
//            nameof(WritableData_WriteSpan),
//            nameof(WriteData_WriteAsync_Baseline),
//            nameof(WritableData_WriteAsync),
//            nameof(WriteData_WriteAsyncMemory),
//            nameof(Writable_WriteAsyncMemory),
//#endif
//        })]
//    public void WritableData_WriteSetup()
//    {
//        _readWriteBuffer = new byte[BufferSize];
//        new Random(42).NextBytes(_readWriteBuffer);
//        _byteData = new byte[BufferSize];
//    }

//    // Make another benchmark class for string
//    // compare the read without unwind with the API proposed
//    // Setup for string/text operations
//    [GlobalSetup(Targets = new[] {
//            nameof(Text_ReadByteArray_String_Baseline),
//            nameof(Text_ReadByteArray_String),
//#if NET9_0_OR_GREATER
//            nameof(Text_ReadSpan_String_Baseline),
//            nameof(Text_ReadSpan_String),
//#endif
//        })]
//    public void Text_ReadSetup() // UTF-8
//    {
//        _readWriteBuffer = new byte[BufferSize * 4]; // UTF-8 can expand up to 4x
//        _stringData = new string('A', BufferSize);
//        _charData = _stringData.ToCharArray();
//    }

//    // Setup for ReadOnlySequence operations
//    [GlobalSetup(Targets = new[] {
//            nameof(ReadByte_Sequence_Baseline),
//            nameof(ReadOnlyData_ReadByte_Sequence),
//            nameof(ReadByteArray_Sequence_Baseline),
//            nameof(ReadOnlyData_ReadByteArray_Sequence),
//#if NET9_0_OR_GREATER
//            nameof(ReadSpan_Sequence_Baseline),
//            nameof(ReadOnlyData_ReadSpan_Sequence),
//            nameof(ReadAsync_Sequence_Baseline),
//            nameof(ReadOnlyData_ReadAsync_Sequence),
//            nameof(ReadAsyncMemory_Sequence_Baseline),
//            nameof(ReadOnlyData_ReadAsyncMemory_Sequence),
//#endif
//        })]
//    public void Sequence_ReadSetup()
//    {
//        _readWriteBuffer = new byte[BufferSize];
//        _byteData = new byte[BufferSize];
//        new Random(42).NextBytes(_byteData);
//    }

    [GlobalSetup]
    public void GlobalSetup()
    {
        // Initialize read/write buffer (largest size needed for UTF-8 expansion)
        _readWriteBuffer = new byte[BufferSize * 4]; // UTF-8 can expand up to 4x

        // Initialize byte data with random values
        _byteData = new byte[BufferSize];
        new Random(42).NextBytes(_byteData);

        // Initialize string data
        _stringData = new string('A', BufferSize);
        _charData = _stringData.ToCharArray();
    }

    // Baseline for ReadOnly/Memory{byte}: MemoryStream
    private Stream GetMemoryStream_Baseline() => new MemoryStream(_byteData);

    // Baseline for string: Suggested stream wrapper from https://github.com/dotnet/runtime/issues/46663
    private Stream GetTextStream_String_Baseline() => new SuggestedStringStream(_stringData, Encoding.UTF8);

    // Baseline for sequence: MemoryStream
    private Stream GetReadOnlyDataStream_Sequence_Baseline()
    {
        var sequence = new ReadOnlySequence<byte>(_byteData);
        byte[] array = sequence.ToArray();
        return new MemoryStream(array, writable: false);
    }

    // Factory: writable Memory<byte> stream
    private Stream GetWritableDataStream() => StreamFactory.StreamFromWritableData(_byteData.AsMemory());

    // Factory: ReadOnlyMemory<byte> stream
    private Stream GetReadOnlyDataStream_ROM() => StreamFactory.StreamFromReadOnlyData(_byteData.AsMemory());

    // Factory:  ReadOnlySequence<byte> stream
    private Stream GetReadOnlyDataStream_Sequence() => StreamFactory.StreamFromReadOnlyData(new ReadOnlySequence<byte>(_byteData));

    // Factory: string stream
    private Stream GetTextStream_String() => StreamFactory.StreamFromText(_stringData);

    // Factory: ReadOnlyMemory<char> stream
    private Stream GetTextStream_ROMChar() => StreamFactory.StreamFromText(_charData.AsMemory());

    //// Baseline for char memory: encode then wrap in MemoryStream
    //private Stream GetTextStream_ROMChar_Baseline()
    //{
    //    byte[] bytes = Encoding.UTF8.GetBytes(_charData);
    //    return new MemoryStream(bytes, writable: false);
    //}


    // Read-Byte
    // Baseline: MemoryStream
    [BenchmarkCategory("ReadByte"),Benchmark(Baseline = true)]
    public void ReadByte_Baseline()
    {
        using Stream stream = GetMemoryStream_Baseline();
        while (stream.ReadByte() != -1);
    }

    // Memory<byte>
    [BenchmarkCategory("ReadByte"), Benchmark]
    public void WritableData_ReadByte()
    {
        using Stream stream = GetWritableDataStream();
        while (stream.ReadByte() != -1) ;
    }

    // ReadOnlyMemory<byte>
    [BenchmarkCategory("ReadByte"), Benchmark]
    public void ReadOnlyData_ReadByte_ROM()
    {
        using Stream stream = GetReadOnlyDataStream_ROM();
        while (stream.ReadByte() != -1) ;
    }


    // Read byte array
    // Baseline: MemoryStream
    [BenchmarkCategory("ReadByteArray"),Benchmark(Baseline =true)]
    public void ReadOnlyData_ReadByteArray_Baseline()
    {
        using Stream stream = GetMemoryStream_Baseline();
        while (stream.Read(_readWriteBuffer, 0, _readWriteBuffer.Length) > 0);
    }

    //Memory<byte>
    [BenchmarkCategory("ReadByteArray"), Benchmark]
    public void Writable_ReadByteArray()
    {
        using Stream stream = GetWritableDataStream();
        while (stream.Read(_readWriteBuffer, 0, _readWriteBuffer.Length) > 0);
    }

    // ReadOnlyMemory<byte>
    [BenchmarkCategory("ReadByteArray"), Benchmark]
    public void ReadOnlyData_ReadByteArray_ROM()
    {
        using Stream stream = GetReadOnlyDataStream_ROM();
        while (stream.Read(_readWriteBuffer, 0, _readWriteBuffer.Length) > 0);
    }

#if NET9_0_OR_GREATER
    // Read Span
    // Baseline: MemoryStream
    [BenchmarkCategory("ReadSpan"), Benchmark(Baseline = true)]
    public void ReadSpan_Baseline()
    {
        using Stream stream = GetMemoryStream_Baseline();
        while (stream.Read(_readWriteBuffer) > 0);
    }

    //Memory<byte>
    [BenchmarkCategory("ReadSpan"), Benchmark]
    public void Writable_ReadSpan()
    {
        using Stream stream = GetWritableDataStream();
        while (stream.Read(_readWriteBuffer) > 0);
    }

    // ReadOnlyMemory<byte>
    [BenchmarkCategory("ReadSpan"), Benchmark]
    public void ReadOnlyData_ReadSpan_ROM()
    {
        using Stream stream = GetReadOnlyDataStream_ROM();
        while (stream.Read(_readWriteBuffer) > 0);
    }

    // ReadAsync
    // NoWAS, = Don’t run this benchmark for the WASM (browser/WebAssembly) runtime
    // In dotnet/performance this category would be: [BenchmarkCategory("NoWASM"), Benchmark]
    // Baseline: MemoryStream
    [BenchmarkCategory("ReadAsync"), Benchmark(Baseline = true)]
    public async Task ReadOnlyData_ReadAsync()
    {
        using Stream stream = GetMemoryStream_Baseline();
        while (await stream.ReadAsync(_readWriteBuffer, 0, _readWriteBuffer.Length, CancellationToken.None) > 0) ;
    }

    //Memory<byte>
    [BenchmarkCategory("ReadAsync"), Benchmark]
    public async Task Writable_ReadAsync()
    {
        using Stream stream = GetWritableDataStream();
        while (await stream.ReadAsync(_readWriteBuffer, 0, _readWriteBuffer.Length, CancellationToken.None) > 0) ;
    }

    // ReadOnlyMemory<byte>
    [BenchmarkCategory("ReadAsync"), Benchmark]
    public async Task ReadOnlyData_ReadAsync_ROM()
    {
        using Stream stream = GetReadOnlyDataStream_ROM();
        while (await stream.ReadAsync(_readWriteBuffer, 0, _readWriteBuffer.Length, CancellationToken.None) > 0) ;
    }

    // ReadAsyncMemory
    // Baseline: MemoryStream
    [BenchmarkCategory("ReadAsyncMemory"), Benchmark(Baseline =true)]
    public async Task ReadAsyncMemory_Baseline()
    {
        using Stream stream = GetMemoryStream_Baseline();
        while (await stream.ReadAsync(_readWriteBuffer, CancellationToken.None) > 0) ;
    }

    //Memory<byte>
    [BenchmarkCategory("ReadAsyncMemory"), Benchmark]
    public async Task Writable_ReadAsyncMemory()
    {
        using Stream stream = GetWritableDataStream();
        while (await stream.ReadAsync(_readWriteBuffer, CancellationToken.None) > 0);
    }

    // ReadOnlyMemory<byte>
    [BenchmarkCategory("ReadAsyncMemory"), Benchmark]
    public async Task ReadOnlyData_ReadAsyncMemory_ROM()
    {
        using Stream stream = GetReadOnlyDataStream_ROM();
        while (await stream.ReadAsync(_readWriteBuffer, CancellationToken.None) > 0);
    }
#endif

    // ReadOnlySequence<byte>
    // ReadByte
    // Baseline: MemoryStream
    [BenchmarkCategory("ReadByte_Sequence"), Benchmark(Baseline = true)]
    public void ReadByte_Sequence_Baseline()
    {
        using Stream stream = GetReadOnlyDataStream_Sequence_Baseline();
        while (stream.ReadByte() != -1) ;
    }

    [BenchmarkCategory("ReadByte_Sequence"), Benchmark]
    public void ReadOnlyData_ReadByte_Sequence()
    {
        using Stream stream = GetReadOnlyDataStream_Sequence();
        while (stream.ReadByte() != -1) ;
    }

    // ReadByteArray
    // Baseline: MemoryStream
    [BenchmarkCategory("ReadByteArray_Sequence"), Benchmark(Baseline = true)]
    public void ReadByteArray_Sequence_Baseline()
    {
        using Stream stream = GetReadOnlyDataStream_Sequence_Baseline();
        while (stream.Read(_readWriteBuffer, 0, _readWriteBuffer.Length) > 0) ;
    }

    [BenchmarkCategory("ReadByteArray_Sequence"), Benchmark]
    public void ReadOnlyData_ReadByteArray_Sequence()
    {
        using Stream stream = GetReadOnlyDataStream_Sequence();
        while (stream.Read(_readWriteBuffer, 0, _readWriteBuffer.Length) > 0) ;
    }

#if NET9_0_OR_GREATER
    // ReadSpan
    // Baseline: MemoryStream
    [BenchmarkCategory("ReadSpan_Sequence"), Benchmark(Baseline = true)]
    public void ReadSpan_Sequence_Baseline()
    {
        using Stream stream = GetReadOnlyDataStream_Sequence_Baseline();
        while (stream.Read(_readWriteBuffer) > 0) ;
    }

    // ReadOnlySequence<byte>
    [BenchmarkCategory("ReadSpan_Sequence"), Benchmark]
    public void ReadOnlyData_ReadSpan_Sequence()
    {
        using Stream stream = GetReadOnlyDataStream_Sequence();
        while (stream.Read(_readWriteBuffer) > 0) ;
    }

    // ReadAsync
    // Baseline: MemoryStream
    [BenchmarkCategory("ReadAsync_Sequence"), Benchmark(Baseline = true)]
    public async Task ReadAsync_Sequence_Baseline()
    {
        using Stream stream = GetReadOnlyDataStream_Sequence_Baseline();
        while (await stream.ReadAsync(_readWriteBuffer, 0, _readWriteBuffer.Length, CancellationToken.None) > 0) ;
    }

    [BenchmarkCategory("ReadAsync_Sequence"), Benchmark]
    public async Task ReadOnlyData_ReadAsync_Sequence()
    {
        using Stream stream = GetReadOnlyDataStream_Sequence();
        while (await stream.ReadAsync(_readWriteBuffer, 0, _readWriteBuffer.Length, CancellationToken.None) > 0) ;
    }

    // ReadAsyncMemory
    // Baseline: MemoryStream
    [BenchmarkCategory("ReadAsyncMemory_Sequence"), Benchmark(Baseline = true)]
    public async Task ReadAsyncMemory_Sequence_Baseline()
    {
        using Stream stream = GetReadOnlyDataStream_Sequence_Baseline();
        while (await stream.ReadAsync(_readWriteBuffer, CancellationToken.None) > 0) ;
    }

    [BenchmarkCategory("ReadAsyncMemory_Sequence"), Benchmark]
    public async Task ReadOnlyData_ReadAsyncMemory_Sequence()
    {
        using Stream stream = GetReadOnlyDataStream_Sequence();
        while (await stream.ReadAsync(_readWriteBuffer, CancellationToken.None) > 0) ;
    }
#endif

    // Write-Byte
    // Baseline: MemoryStream
    [BenchmarkCategory("WriteByte"), Benchmark(Baseline = true)]
    public void ReadOnlyData_WriteByte_Baseline()
    {
        using Stream stream = GetMemoryStream_Baseline();
        for (int i = 0; i < _byteData.Length; i++)
            stream.WriteByte(_byteData[i]);
    }

    // Memory<byte>
    [BenchmarkCategory("WriteByte"), Benchmark]
    public void WritableData_WriteByte()
    {
        using Stream stream = GetWritableDataStream();
        for (int i = 0; i < _byteData.Length; i++)
            stream.WriteByte(_byteData[i]);
    }

    // Write byte array
    // Baseline: MemoryStream
    [BenchmarkCategory("WriteByteArray"), Benchmark(Baseline = true)]
    public void WritableData_WriteByteArray_Baseline()
    {
        using Stream stream = GetMemoryStream_Baseline();
        stream.Write(_readWriteBuffer, 0, _byteData.Length);
    }

    // Memory<byte>
    [BenchmarkCategory("WriteByteArray"), Benchmark]
    public void WritableData_WriteByteArray()
    {
        using Stream stream = GetWritableDataStream();
        stream.Write(_readWriteBuffer, 0, _byteData.Length);
    }

#if NET9_0_OR_GREATER
    // Write read-only span
    // Baseline: MemoryStream
    [BenchmarkCategory("WriteReadOnlySpan"), Benchmark(Baseline = true)]
    public void WriteSpan_Baseline()
    {
        using Stream stream = GetMemoryStream_Baseline();
        stream.Write(_readWriteBuffer.AsSpan(0, _byteData.Length));
    }

    // Memory<byte>
    [BenchmarkCategory("WriteReadOnlySpan"), Benchmark]
    public void WritableData_WriteSpan()
    {
        using Stream stream = GetWritableDataStream();
        stream.Write(_readWriteBuffer.AsSpan(0, _byteData.Length));
    }

    // WriteAsync - Byte Array
    // Baseline: MemoryStream
    [BenchmarkCategory("WriteAsync"), Benchmark(Baseline = true)]
    public async Task WriteAsync_Baseline()
    {
        using Stream stream = GetMemoryStream_Baseline();
        await stream.WriteAsync(_readWriteBuffer, 0, _byteData.Length, CancellationToken.None);
    }

    //Memory<byte>
    [BenchmarkCategory("WriteAsync"), Benchmark]
    public async Task WritableData_WriteAsync()
    {
        using Stream stream = GetWritableDataStream();
        await stream.WriteAsync(_readWriteBuffer, 0, _byteData.Length, CancellationToken.None);
    }

    // WriteAsync-ReadOnlyMemory
    //In dotnet/performance, here would go: [BenchmarkCategory("NoWASM"),Benchmark]
    // Baseline: MemoryStream
    [BenchmarkCategory("WriteAsyncMemory"), Benchmark(Baseline = true)]
    public async Task WriteAsyncMemory_Baseline()
    {
        using Stream stream = GetMemoryStream_Baseline();
        await stream.WriteAsync(_readWriteBuffer.AsMemory(0, _byteData.Length), CancellationToken.None);
    }

    //Memory<byte>
    [BenchmarkCategory("WriteAsyncMemory"), Benchmark]
    public async Task Writable_WriteAsyncMemory()
    {
        using Stream stream = GetWritableDataStream();
        await stream.WriteAsync(_readWriteBuffer.AsMemory(0, _byteData.Length), CancellationToken.None);
    }
#endif

    [BenchmarkCategory("ReadByteArray_String"), Benchmark(Baseline = true)]
    public void ReadByteArray_String_Baseline()
    {
        using Stream stream = GetTextStream_String_Baseline();
        while (stream.Read(_readWriteBuffer, 0, _readWriteBuffer.Length) > 0) ;
    }

    [BenchmarkCategory("ReadByteArray_String"), Benchmark]
    public void ReadByteArray_String()
    {
        using Stream stream = GetTextStream_String();
        while (stream.Read(_readWriteBuffer, 0, _readWriteBuffer.Length) > 0) ;
    }

#if NET9_0_OR_GREATER
    [BenchmarkCategory("ReadSpan_String"), Benchmark(Baseline = true)]
    public void ReadSpan_String_Baseline()
    {
        using Stream stream = GetTextStream_String_Baseline();
        while (stream.Read(_readWriteBuffer) > 0);
    }

    [BenchmarkCategory("ReadSpan_String"), Benchmark]
    public void ReadSpan_String()
    {
        using Stream stream = GetTextStream_String();
        while (stream.Read(_readWriteBuffer) > 0);
    }
#endif

    //[Benchmark]
    //public void Text_CharMemory_ReadByteArray_Baseline()
    //{
    //    using Stream stream = GetTextStream_ROMChar_Baseline();
    //    while (stream.Read(_readWriteBuffer, 0, _readWriteBuffer.Length) > 0) ;
    //}

    //[Benchmark]
    //public void Text_CharMemory_ReadByteArray()
    //{
    //    using Stream stream = GetTextStream_ROMChar();
    //    while (stream.Read(_readWriteBuffer, 0, _readWriteBuffer.Length) > 0) ;
    //}
    //[Benchmark]
    //public void Text_String_CopyTo()
    //{
    //    using Stream src = GetTextStream_String();
    //    using Stream dest = new MemoryStream();
    //    src.CopyTo(dest);
    //}

    //[Benchmark]
    //[BenchmarkCategory("NoWASM")]
    //public async Task Text_String_CopyToAsync()
    //{
    //    using Stream src = GetTextStream_String();
    //    using Stream dest = new MemoryStream();
    //    await src.CopyToAsync(dest);
    //}
}