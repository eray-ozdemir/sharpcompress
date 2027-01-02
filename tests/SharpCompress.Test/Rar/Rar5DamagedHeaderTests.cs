using System.IO;
using System.Linq;
using System.Threading.Tasks;
using SharpCompress.Archives;
using SharpCompress.Archives.Rar;
using SharpCompress.Common;
using SharpCompress.Readers;
using SharpCompress.Test.Mocks;
using Xunit;

namespace SharpCompress.Test.Rar;

/// <summary>
/// A damaged RAR5 header must be reported. Ending the archive there would hide the entries after it.
/// </summary>
public class Rar5DamagedHeaderTests : TestBase
{
    // One bit in the encrypted header of the second or the third file. It makes the size field of the
    // decrypted header longer than allowed.
    [Theory]
    [InlineData(270, 0x02)]
    [InlineData(398, 0x01)]
    public async Task Rar5_Damaged_Encrypted_Header_Throws(int position, byte bit)
    {
        var data = ReadArchive("Rar5.solid.encrypted_headers.rar");
        Assert.Equal(3, CountArchiveEntries(data));
        data[position] ^= bit;

        Assert.Throws<InvalidFormatException>(() => CountArchiveEntries(data));
        Assert.Throws<InvalidFormatException>(() => CountReaderEntries(data));
        await Assert.ThrowsAsync<InvalidFormatException>(() => CountArchiveEntriesAsync(data));
        await Assert.ThrowsAsync<InvalidFormatException>(() => CountReaderEntriesAsync(data));
    }

    [Fact]
    public async Task Rar5_Without_End_Header_Has_All_Entries()
    {
        var data = ReadArchive("Rar5.none.rar");
        var expected = CountArchiveEntries(data);
        data = data.Take(data.Length - 8).ToArray();

        Assert.Equal(expected, CountArchiveEntries(data));
        Assert.Equal(expected, CountReaderEntries(data));
        Assert.Equal(expected, await CountArchiveEntriesAsync(data));
        Assert.Equal(expected, await CountReaderEntriesAsync(data));
    }

    private static readonly ReaderOptions _options = ReaderOptions.ForEncryptedArchive("test");

    private static byte[] ReadArchive(string name) =>
        File.ReadAllBytes(Path.Combine(TEST_ARCHIVES_PATH, name));

    private static int CountArchiveEntries(byte[] data)
    {
        using var archive = RarArchive.OpenArchive(new MemoryStream(data), _options);
        return archive.Entries.Count();
    }

    private static int CountReaderEntries(byte[] data)
    {
        using var reader = ReaderFactory.OpenReader(new MemoryStream(data), _options);
        var count = 0;
        while (reader.MoveToNextEntry())
        {
            count++;
        }
        return count;
    }

    private static async Task<int> CountArchiveEntriesAsync(byte[] data)
    {
        await using var archive = await RarArchive.OpenAsyncArchive(
            new AsyncOnlyStream(new MemoryStream(data)),
            _options
        );
        var count = 0;
        await foreach (var _ in archive.EntriesAsync)
        {
            count++;
        }
        return count;
    }

    private static async Task<int> CountReaderEntriesAsync(byte[] data)
    {
        await using var reader = await ReaderFactory.OpenAsyncReader(
            new AsyncOnlyStream(new MemoryStream(data)),
            _options
        );
        var count = 0;
        while (await reader.MoveToNextEntryAsync())
        {
            count++;
        }
        return count;
    }
}
