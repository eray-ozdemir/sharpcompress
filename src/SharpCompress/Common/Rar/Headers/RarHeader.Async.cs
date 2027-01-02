using System;
using System.Threading;
using System.Threading.Tasks;
using SharpCompress.Common.Rar;
using SharpCompress.IO;

namespace SharpCompress.Common.Rar.Headers;

internal partial class RarHeader
{
    internal static async ValueTask<RarHeader?> TryReadBaseAsync(
        AsyncRarCrcBinaryReader reader,
        bool isRar5,
        IArchiveEncoding archiveEncoding,
        CancellationToken cancellationToken = default
    )
    {
        var header = new RarHeader();
        try
        {
            await header
                .InitializeAsync(reader, isRar5, archiveEncoding, cancellationToken)
                .ConfigureAwait(false);
            return header;
        }
        // The archive ends if there is no other header. A RAR5 header that starts but can't be read is
        // damaged, and ending there would hide the entries after it.
        catch (InvalidFormatException) when (!isRar5 || !header._hasCrc)
        {
            return null;
        }
    }

    private async ValueTask InitializeAsync(
        AsyncRarCrcBinaryReader reader,
        bool isRar5,
        IArchiveEncoding archiveEncoding,
        CancellationToken cancellationToken
    )
    {
        _headerType = HeaderType.Null;
        _isRar5 = isRar5;
        ArchiveEncoding = archiveEncoding;
        if (IsRar5)
        {
            HeaderCrc = await reader.ReadUInt32Async(cancellationToken).ConfigureAwait(false);
            _hasCrc = true;
            reader.ResetCrc();
            HeaderSize = (int)
                await reader.ReadRarVIntUInt32Async(3, cancellationToken).ConfigureAwait(false);
            reader.Mark();
            HeaderCode = await reader
                .ReadRarVIntByteAsync(cancellationToken: cancellationToken)
                .ConfigureAwait(false);
            HeaderFlags = await reader
                .ReadRarVIntUInt16Async(2, cancellationToken)
                .ConfigureAwait(false);

            if (HasHeaderFlag(HeaderFlagsV5.HAS_EXTRA))
            {
                ExtraSize = await reader
                    .ReadRarVIntUInt32Async(cancellationToken: cancellationToken)
                    .ConfigureAwait(false);
            }
            if (HasHeaderFlag(HeaderFlagsV5.HAS_DATA))
            {
                AdditionalDataSize = (long)
                    await reader
                        .ReadRarVIntAsync(cancellationToken: cancellationToken)
                        .ConfigureAwait(false);
            }
        }
        else
        {
            reader.Mark();
            HeaderCrc = await reader.ReadUInt16Async(cancellationToken).ConfigureAwait(false);
            reader.ResetCrc();
            HeaderCode = await reader.ReadByteAsync(cancellationToken).ConfigureAwait(false);
            HeaderFlags = await reader.ReadUInt16Async(cancellationToken).ConfigureAwait(false);
            HeaderSize = await reader.ReadUInt16Async(cancellationToken).ConfigureAwait(false);
            if (HasHeaderFlag(HeaderFlagsV4.HAS_DATA))
            {
                AdditionalDataSize = await reader
                    .ReadUInt32Async(cancellationToken)
                    .ConfigureAwait(false);
            }
        }
    }

    internal static async ValueTask<T> CreateChildAsync<T>(
        RarHeader header,
        AsyncRarCrcBinaryReader reader,
        HeaderType headerType,
        CancellationToken cancellationToken = default
    )
        where T : RarHeader, new()
    {
        var child = new T() { ArchiveEncoding = header.ArchiveEncoding };
        child._headerType = headerType;
        child._isRar5 = header.IsRar5;
        child.HeaderCrc = header.HeaderCrc;
        child.HeaderCode = header.HeaderCode;
        child.HeaderFlags = header.HeaderFlags;
        child.HeaderSize = header.HeaderSize;
        child.ExtraSize = header.ExtraSize;
        child.AdditionalDataSize = header.AdditionalDataSize;
        await child.ReadFinishAsync(reader, cancellationToken).ConfigureAwait(false);
        var processedCrc = reader.GetCrc32();

        var n = child.RemainingHeaderBytesAsync(reader);
        if (n > 0)
        {
            await reader.ReadBytesAsync(n, cancellationToken).ConfigureAwait(false);
        }

        child.VerifyHeaderCrc(child.CommentInHeader ? processedCrc : reader.GetCrc32());
        return child;
    }

    internal async ValueTask<long> SkipHeaderAsync(
        AsyncMarkingBinaryReader reader,
        CancellationToken cancellationToken = default
    )
    {
        var n = RemainingHeaderBytesAsync(reader);
        if (n > 0)
        {
            await reader.ReadBytesAsync(n, cancellationToken).ConfigureAwait(false);
        }
        return AdditionalDataSize;
    }
}
