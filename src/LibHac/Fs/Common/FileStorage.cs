using System;
using System.Runtime.CompilerServices;
using LibHac.Common;
using LibHac.Diag;
using LibHac.Fs.Fsa;
using LibHac.Os;

// ReSharper disable once CheckNamespace
namespace LibHac.Fs;

/// <summary>
/// Allows interacting with an <see cref="IFile"/> via an <see cref="IStorage"/> interface.
/// </summary>
/// <remarks>Based on nnSdk 14.3.0 (FS 14.1.0)</remarks>
public class FileStorage : IStorage
{
    private const long InvalidSize = -1;

    private SharedRef<IFile> _baseFileShared;
    private IFile _baseFile;
    private long _fileSize;

    protected FileStorage()
    {
        _fileSize = InvalidSize;
    }

    public FileStorage(IFile baseFile)
    {
        _baseFile = baseFile;
        _fileSize = InvalidSize;
    }

    public FileStorage(ref readonly SharedRef<IFile> baseFile)
    {
        _baseFile = baseFile.Get;
        _baseFileShared = SharedRef<IFile>.CreateCopy(in baseFile);
        _fileSize = InvalidSize;
    }

    public override void Dispose()
    {
        _baseFileShared.Destroy();
        base.Dispose();
    }

    protected void SetFile(IFile file)
    {
        Assert.SdkRequiresNotNull(file);
        Assert.SdkRequiresNull(_baseFile);

        _baseFile = file;
    }

    public override Result Read(long offset, Span<byte> destination)
    {
        if (destination.Length == 0)
            return Result.Success;

        Result res = UpdateSize();
        if (res.IsFailure()) return res.Miss();

        res = CheckAccessRange(offset, destination.Length, _fileSize);
        if (res.IsFailure()) return res.Miss();

        return _baseFile.Read(out _, offset, destination, ReadOption.None);
    }

    public override Result Write(long offset, ReadOnlySpan<byte> source)
    {
        if (source.Length == 0)
            return Result.Success;

        Result res = UpdateSize();
        if (res.IsFailure()) return res.Miss();

        res = CheckAccessRange(offset, source.Length, _fileSize);
        if (res.IsFailure()) return res.Miss();

        return _baseFile.Write(offset, source, WriteOption.None);
    }

    public override Result Flush()
    {
        return _baseFile.Flush();
    }

    public override Result GetSize(out long size)
    {
        UnsafeHelpers.SkipParamInit(out size);

        Result res = UpdateSize();
        if (res.IsFailure()) return res.Miss();

        size = _fileSize;
        return Result.Success;
    }

    public override Result SetSize(long size)
    {
        _fileSize = InvalidSize;
        return _baseFile.SetSize(size);
    }

    public override Result OperateRange(Span<byte> outBuffer, OperationId operationId, long offset, long size, ReadOnlySpan<byte> inBuffer)
    {
        switch (operationId)
        {
            case OperationId.InvalidateCache:
            {
                Result res = _baseFile.OperateRange(OperationId.InvalidateCache, offset, size);
                if (res.IsFailure()) return res.Miss();

                return Result.Success;
            }
            case OperationId.QueryRange:
            {
                if (size == 0)
                {
                    if (outBuffer.Length != Unsafe.SizeOf<QueryRangeInfo>())
                        return ResultFs.InvalidSize.Log();

                    SpanHelpers.AsStruct<QueryRangeInfo>(outBuffer).Clear();
                    return Result.Success;
                }

                Result res = UpdateSize();
                if (res.IsFailure()) return res.Miss();

                res = CheckOffsetAndSize(offset, size);
                if (res.IsFailure()) return res.Miss();

                return _baseFile.OperateRange(outBuffer, operationId, offset, size, inBuffer);
            }
            default:
                return ResultFs.UnsupportedOperateRangeForFileStorage.Log();
        }
    }

    private Result UpdateSize()
    {
        if (_fileSize != InvalidSize)
            return Result.Success;

        Result res = _baseFile.GetSize(out long size);
        if (res.IsFailure()) return res.Miss();

        _fileSize = size;
        return Result.Success;
    }
}

/// <summary>
/// Opens a file from an <see cref="IFileSystem"/> and allows interacting with it through an
/// <see cref="IStorage"/> interface. The opened file will automatically be closed when the
/// <see cref="FileStorageBasedFileSystem"/> is disposed.
/// </summary>
/// <remarks>Based on nnSdk 14.3.0 (FS 14.1.0)</remarks>
public class FileStorageBasedFileSystem : FileStorage
{
    private SharedRef<IFileSystem> _baseFileSystem;
    private UniqueRef<IFile> _baseFile;

    public override void Dispose()
    {
        _baseFile.Destroy();
        _baseFileSystem.Destroy();

        base.Dispose();
    }

    /// <summary>
    /// Initializes this <see cref="FileStorageBasedFileSystem"/> with the file at the specified path.
    /// </summary>
    /// <param name="baseFileSystem">The <see cref="IFileSystem"/> containing the file to open.</param>
    /// <param name="path">The full path of the file to open.</param>
    /// <param name="mode">Specifies the access permissions of the opened file.</param>
    /// <returns><see cref="Result.Success"/>: The operation was successful.<br/>
    /// <see cref="ResultFs.PathNotFound"/>: The specified path does not exist or is a directory.<br/>
    /// <see cref="ResultFs.TargetLocked"/>: When opening as <see cref="OpenMode.Write"/>,
    /// the file is already opened as <see cref="OpenMode.Write"/>.</returns>
    public Result Initialize(ref readonly SharedRef<IFileSystem> baseFileSystem, ref readonly Path path, OpenMode mode)
    {
        using UniqueRef<IFile> baseFile = new();

        Result res = baseFileSystem.Get.OpenFile(ref baseFile.Ref, in path, mode);
        if (res.IsFailure()) return res.Miss();

        SetFile(baseFile.Get);
        _baseFileSystem.SetByCopy(in baseFileSystem);
        _baseFile.Set(ref baseFile.Ref);

        return Result.Success;
    }
}
