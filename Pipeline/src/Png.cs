using System.IO.Compression;

namespace PixelPipeline;

/// <summary>
/// PNG の読み書き（外部のパッケージを使わないため自前）。
/// 読み：8ビットのグレー・RGB・パレット・グレー＋α・RGBA、インターレースなし。書き：RGB（全部不透明のとき）か RGBA。
/// </summary>
public static class Png
{
    static readonly byte[] Signature = { 137, 80, 78, 71, 13, 10, 26, 10 };

    public static Img Load(string path)
    {
        var data = File.ReadAllBytes(path);
        for (int i = 0; i < 8; i++)
            if (data[i] != Signature[i]) throw new InvalidDataException("PNG ではありません: " + path);

        int pos = 8, width = 0, height = 0, depth = 0, colorType = 0, interlace = 0;
        byte[] palette = null, trns = null;
        using var idat = new MemoryStream();
        while (pos < data.Length)
        {
            int len = ReadInt(data, pos);
            string type = System.Text.Encoding.ASCII.GetString(data, pos + 4, 4);
            int body = pos + 8;
            switch (type)
            {
                case "IHDR":
                    width = ReadInt(data, body);
                    height = ReadInt(data, body + 4);
                    depth = data[body + 8];
                    colorType = data[body + 9];
                    interlace = data[body + 12];
                    break;
                case "PLTE": palette = data[body..(body + len)]; break;
                case "tRNS": trns = data[body..(body + len)]; break;
                case "IDAT": idat.Write(data, body, len); break;
            }
            pos = body + len + 4;
            if (type == "IEND") break;
        }
        if (depth != 8) throw new NotSupportedException("8ビット以外の PNG は読めません: " + path);
        if (interlace != 0) throw new NotSupportedException("インターレースの PNG は読めません: " + path);

        int channels = colorType switch { 0 => 1, 2 => 3, 3 => 1, 4 => 2, 6 => 4, _ => throw new NotSupportedException("色の形式 " + colorType) };
        int stride = width * channels;
        var raw = new byte[(stride + 1) * height];
        idat.Position = 0;
        using (var z = new ZLibStream(idat, CompressionMode.Decompress))
        {
            int read = 0;
            while (read < raw.Length)
            {
                int n = z.Read(raw, read, raw.Length - read);
                if (n <= 0) throw new InvalidDataException("画像のデータが足りません: " + path);
                read += n;
            }
        }

        var cur = new byte[stride];
        var prev = new byte[stride];
        var img = new Img(width, height);
        for (int y = 0; y < height; y++)
        {
            int filter = raw[y * (stride + 1)];
            Buffer.BlockCopy(raw, y * (stride + 1) + 1, cur, 0, stride);
            Unfilter(filter, cur, prev, channels);
            for (int x = 0; x < width; x++)
            {
                int o = (y * width + x) * 4;
                int s = x * channels;
                switch (colorType)
                {
                    case 0: img.P[o] = img.P[o + 1] = img.P[o + 2] = cur[s]; img.P[o + 3] = 255; break;
                    case 2: img.P[o] = cur[s]; img.P[o + 1] = cur[s + 1]; img.P[o + 2] = cur[s + 2]; img.P[o + 3] = 255; break;
                    case 3:
                        int idx = cur[s];
                        img.P[o] = palette[idx * 3]; img.P[o + 1] = palette[idx * 3 + 1]; img.P[o + 2] = palette[idx * 3 + 2];
                        img.P[o + 3] = trns != null && idx < trns.Length ? trns[idx] : (byte)255;
                        break;
                    case 4: img.P[o] = img.P[o + 1] = img.P[o + 2] = cur[s]; img.P[o + 3] = cur[s + 1]; break;
                    case 6: img.P[o] = cur[s]; img.P[o + 1] = cur[s + 1]; img.P[o + 2] = cur[s + 2]; img.P[o + 3] = cur[s + 3]; break;
                }
            }
            (cur, prev) = (prev, cur);
        }
        return img;
    }

    static void Unfilter(int filter, byte[] cur, byte[] prev, int bpp)
    {
        for (int i = 0; i < cur.Length; i++)
        {
            int a = i >= bpp ? cur[i - bpp] : 0;
            int b = prev[i];
            int c = i >= bpp ? prev[i - bpp] : 0;
            int add = filter switch
            {
                0 => 0,
                1 => a,
                2 => b,
                3 => (a + b) >> 1,
                4 => Paeth(a, b, c),
                _ => throw new InvalidDataException("不明なフィルター " + filter),
            };
            cur[i] = (byte)(cur[i] + add);
        }
    }

    static int Paeth(int a, int b, int c)
    {
        int p = a + b - c;
        int pa = Math.Abs(p - a), pb = Math.Abs(p - b), pc = Math.Abs(p - c);
        if (pa <= pb && pa <= pc) return a;
        return pb <= pc ? b : c;
    }

    public static void Save(Img img, string path)
    {
        bool opaque = true;
        for (int i = 3; i < img.P.Length; i += 4)
            if (img.P[i] != 255) { opaque = false; break; }
        int channels = opaque ? 3 : 4;
        int stride = img.W * channels;

        var raw = new byte[(stride + 1) * img.H];
        var line = new byte[stride];
        var prev = new byte[stride];
        var candidate = new byte[stride];
        for (int y = 0; y < img.H; y++)
        {
            for (int x = 0; x < img.W; x++)
                for (int c = 0; c < channels; c++)
                    line[x * channels + c] = img.P[(y * img.W + x) * 4 + c];

            // フィルターは 0（なし）と 4（Paeth）のうち、値の絶対和が小さいほう
            long sumNone = 0, sumPaeth = 0;
            for (int i = 0; i < stride; i++)
            {
                int a = i >= channels ? line[i - channels] : 0;
                int c = i >= channels ? prev[i - channels] : 0;
                candidate[i] = (byte)(line[i] - Paeth(a, prev[i], c));
                sumNone += line[i] < 128 ? line[i] : 256 - line[i];
                sumPaeth += candidate[i] < 128 ? candidate[i] : 256 - candidate[i];
            }
            int row = y * (stride + 1);
            if (sumPaeth < sumNone)
            {
                raw[row] = 4;
                Buffer.BlockCopy(candidate, 0, raw, row + 1, stride);
            }
            else
            {
                raw[row] = 0;
                Buffer.BlockCopy(line, 0, raw, row + 1, stride);
            }
            (line, prev) = (prev, line);
        }

        using var compressed = new MemoryStream();
        using (var z = new ZLibStream(compressed, CompressionLevel.SmallestSize, true)) z.Write(raw, 0, raw.Length);

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        using var fs = File.Create(path);
        fs.Write(Signature);
        var ihdr = new byte[13];
        WriteInt(ihdr, 0, img.W);
        WriteInt(ihdr, 4, img.H);
        ihdr[8] = 8;
        ihdr[9] = (byte)(opaque ? 2 : 6);
        WriteChunk(fs, "IHDR", ihdr);
        WriteChunk(fs, "IDAT", compressed.ToArray());
        WriteChunk(fs, "IEND", Array.Empty<byte>());
    }

    static void WriteChunk(Stream s, string type, byte[] body)
    {
        var head = new byte[8];
        WriteInt(head, 0, body.Length);
        System.Text.Encoding.ASCII.GetBytes(type, 0, 4, head, 4);
        s.Write(head);
        s.Write(body);
        uint crc = Crc32(head.AsSpan(4, 4), 0xFFFFFFFFu);
        crc = Crc32(body, crc) ^ 0xFFFFFFFFu;
        var tail = new byte[4];
        WriteInt(tail, 0, (int)crc);
        s.Write(tail);
    }

    static uint[] _crcTable;

    static uint Crc32(ReadOnlySpan<byte> bytes, uint crc)
    {
        if (_crcTable == null)
        {
            _crcTable = new uint[256];
            for (uint n = 0; n < 256; n++)
            {
                uint c = n;
                for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
                _crcTable[n] = c;
            }
        }
        foreach (byte b in bytes) crc = _crcTable[(crc ^ b) & 0xFF] ^ (crc >> 8);
        return crc;
    }

    static int ReadInt(byte[] d, int p) => (d[p] << 24) | (d[p + 1] << 16) | (d[p + 2] << 8) | d[p + 3];

    static void WriteInt(byte[] d, int p, int v)
    {
        d[p] = (byte)(v >> 24);
        d[p + 1] = (byte)(v >> 16);
        d[p + 2] = (byte)(v >> 8);
        d[p + 3] = (byte)v;
    }
}
