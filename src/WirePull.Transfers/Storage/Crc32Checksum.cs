namespace WirePull.Transfers.Storage;

/// <summary>
///     Zero-dependency IEEE 802.3 CRC32 calculator used to verify integrity of <c>.wirepull.state</c> sidecar files.
/// </summary>
internal static class Crc32Checksum
{
    /// <summary>Precomputed 256-entry IEEE 802.3 CRC32 lookup table.</summary>
    private static readonly uint[] Table = BuildTable();

    /// <summary>Computes the IEEE CRC32 checksum over <paramref name="data"/>.</summary>
    /// <param name="data">Input byte span.</param>
    /// <returns>32-bit CRC checksum.</returns>
    public static uint Compute(ReadOnlySpan<byte> data)
    {
        uint crc = 0xFFFF_FFFFu;
        for (int i = 0; i < data.Length; i++)
        {
            crc = Table[(crc ^ data[i]) & 0xFFu] ^ (crc >> 8);
        }

        return ~crc;
    }

    /// <summary>Generates the standard polynomial <c>0xEDB88320</c> CRC32 lookup table.</summary>
    /// <returns>256-entry lookup table.</returns>
    private static uint[] BuildTable()
    {
        uint[] table = new uint[256];
        for (uint i = 0; i < 256; i++)
        {
            uint entry = i;
            for (int bit = 0; bit < 8; bit++)
            {
                entry = (entry & 1u) != 0u ? (entry >> 1) ^ 0xEDB8_8320u : entry >> 1;
            }

            table[i] = entry;
        }

        return table;
    }
}
