using System;
using System.IO;
using System.Text;
using SkeuoPlayer.Core.Model;
namespace SkeuoPlayer.Core.Metadata
{
    public static class MetadataReader
    {
        private static Encoding _gbkEncoding;
        private static Encoding GetGbkEncoding()
        {
            if (_gbkEncoding != null) return _gbkEncoding;
            try { _gbkEncoding = Encoding.GetEncoding(936); }
            catch { _gbkEncoding = Encoding.UTF8; }
            return _gbkEncoding;
        }
        private static bool TryUtf8(byte[] bytes, int offset, int count, out string result)
        {
            result = null;
            if (bytes == null || count <= 0 || offset < 0 || offset + count > bytes.Length) return false;
            try
            {
                var utf8Strict = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
                result = utf8Strict.GetString(bytes, offset, count);
                return true;
            }
            catch
            {
                return false;
            }
        }
        private static string DecodeId3Latin(byte[] bytes, int offset, int count)
        {
            if (bytes == null || count <= 0 || offset < 0 || offset + count > bytes.Length) return null;
            if (TryUtf8(bytes, offset, count, out string utf8Str))
                return utf8Str;
            try
            {
                string gbkStr = GetGbkEncoding().GetString(bytes, offset, count);
                if (!string.IsNullOrEmpty(gbkStr))
                    return gbkStr;
            }
            catch { }
            try { return Encoding.GetEncoding(28591).GetString(bytes, offset, count); }
            catch { return Encoding.UTF8.GetString(bytes, offset, count); }
        }
        public static TrackInfo Read(string path)
        {
            var t = new TrackInfo { FilePath = path, FileName = Path.GetFileName(path) ?? string.Empty, Title = Path.GetFileNameWithoutExtension(path) };
            try
            {
                var info = new FileInfo(path);
                if (info.Exists) t.FileSizeBytes = info.Length;
            }
            catch { }
            try
            {
                switch (Path.GetExtension(path).ToLowerInvariant())
                {
                    case ".mp3":  ReadId3v2(path, t); break;
                    case ".flac": ReadFlacMeta(path, t); break;
                    case ".wav":  ReadWavInfo(path, t); break;
                    case ".m4a":
                    case ".mp4":
                    case ".aac":  ReadMp4Meta(path, t); break;
                }
                ReadId3v1Tail(path, t);
            }
            catch { }
            if (string.IsNullOrWhiteSpace(t.Title))
                t.Title = Path.GetFileNameWithoutExtension(path);
            return t;
        }
        private static void ReadId3v1Tail(string path, TrackInfo t)
        {
            try
            {
                var info = new FileInfo(path);
                if (info.Length < 128) return;
                using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                fs.Position = info.Length - 128;
                var tail = new byte[128];
                int got = fs.Read(tail, 0, 128);
                if (got < 128) return;
                if (tail[0] != 'T' || tail[1] != 'A' || tail[2] != 'G') return;
                if (string.IsNullOrWhiteSpace(t.Title))
                    t.Title = (DecodeId3Latin(tail, 3, 30) ?? string.Empty).Trim('\0', ' ');
                if (string.IsNullOrWhiteSpace(t.Artist))
                    t.Artist = (DecodeId3Latin(tail, 33, 30) ?? string.Empty).Trim('\0', ' ');
                if (string.IsNullOrWhiteSpace(t.Album))
                    t.Album = (DecodeId3Latin(tail, 63, 30) ?? string.Empty).Trim('\0', ' ');
                if (t.Year <= 0) t.Year = ParseYear(DecodeId3Latin(tail, 93, 4));
            }
            catch { }
        }
        private static void ReadMp4Meta(string path, TrackInfo t)
        {
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            ScanMp4Atoms(fs, 0, fs.Length, t);
        }
        private static void ScanMp4Atoms(FileStream fs, long start, long end, TrackInfo t)
        {
            var hdr = new byte[8];
            fs.Position = start;
            while (fs.Position + 8 <= end)
            {
                long atomStart = fs.Position;
                if (fs.Read(hdr, 0, 8) < 8) break;
                long size = ((long)hdr[0] << 24) | ((long)hdr[1] << 16) | ((long)hdr[2] << 8) | hdr[3];
                string type = Encoding.ASCII.GetString(hdr, 4, 4);
                int headerSize = 8;
                if (size == 1)
                {
                    if (fs.Position + 8 > end) break;
                    var ext = new byte[8];
                    if (fs.Read(ext, 0, 8) < 8) break;
                    size = ((long)ext[0] << 56) | ((long)ext[1] << 48) | ((long)ext[2] << 40) | ((long)ext[3] << 32)
                         | ((long)ext[4] << 24) | ((long)ext[5] << 16) | ((long)ext[6] << 8) | ext[7];
                    headerSize = 16;
                }
                else if (size == 0)
                {
                    size = end - atomStart;
                }
                if (size < headerSize || atomStart + size > end) break;
                long payloadStart = atomStart + headerSize;
                long payloadEnd = atomStart + size;
                if (type == "moov" || type == "udta" || type == "meta" || type == "ilst")
                {
                    long childStart = payloadStart;
                    if (type == "meta" && payloadStart + 4 <= payloadEnd)
                        childStart += 4;
                    long savedPos = fs.Position;
                    ScanMp4Atoms(fs, childStart, payloadEnd, t);
                    fs.Position = savedPos;
                }
                else if (type == "\u00A9nam" || type == "\u00A9ART" || type == "ART" || type == "\u00A9alb" || type == "\u00A9day" || type == "covr"
                      || type == "\u00A9gen" || type == "\u00A9trk" || type == "\u00A9dcp" || type == "\u00A9wrt" || type == "aART")
                {
                    long len = payloadEnd - payloadStart;
                    if (len > 0 && len <= 16 * 1024 * 1024)
                    {
                        var data = new byte[(int)len];
                        int got = fs.Read(data, 0, data.Length);
                        if (got == data.Length)
                            ParseMp4ItemData(type, data, t);
                    }
                }
                fs.Position = payloadEnd;
            }
        }
        private static void ParseMp4ItemData(string itemType, byte[] raw, TrackInfo t)
        {
            int p = 0;
            while (p + 8 <= raw.Length)
            {
                int boxSize = (raw[p] << 24) | (raw[p + 1] << 16) | (raw[p + 2] << 8) | raw[p + 3];
                string boxType = Encoding.ASCII.GetString(raw, p + 4, 4);
                if (boxSize < 8 || p + boxSize > raw.Length) break;
                if (boxType == "data" && boxSize >= 16)
                {
                    int valStart = p + 16;
                    int valLen = boxSize - 16;
                    if (valLen > 0)
                    {
                        if (itemType == "covr" && t.CoverBytes == null)
                        {
                            var imgBuf = new byte[valLen];
                            Buffer.BlockCopy(raw, valStart, imgBuf, 0, valLen);
                            t.CoverBytes = imgBuf;
                        }
                        else
                        {
                            string str = Encoding.UTF8.GetString(raw, valStart, valLen).TrimEnd('\0', ' ');
                            if (!string.IsNullOrWhiteSpace(str))
                            {
                                if (itemType == "\u00A9nam") t.Title = str;
                                else if (itemType == "\u00A9ART" || itemType == "ART") t.Artist = str;
                                else if (itemType == "aART") t.AlbumArtist = str;
                                else if (itemType == "\u00A9alb") t.Album = str;
                                else if (itemType == "\u00A9day") t.Year = ParseYear(str);
                                else if (itemType == "\u00A9gen") t.Genre = str;
                                else if (itemType == "\u00A9wrt") t.Composer = str;
                                else if (itemType == "\u00A9trk")
                                {
                                    ParseTrackDisc(str, out int trkN, out _);
                                    if (trkN > 0) t.TrackNumber = trkN;
                                }
                                else if (itemType == "\u00A9dcp")
                                {
                                    ParseTrackDisc(str, out _, out int discN);
                                    if (discN > 0) t.DiscNumber = discN;
                                }
                            }
                        }
                    }
                }
                p += boxSize;
            }
        }
        private static void ReadId3v2(string path, TrackInfo t)
        {
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            var head = new byte[10];
            if (fs.Read(head, 0, 10) < 10) return;
            if (head[0] != 'I' || head[1] != 'D' || head[2] != '3') return;
            int major = head[3];
            if (major < 2 || major > 4) return;
            bool hasExt = (head[5] & 0x40) != 0;
            int tagSize = ((head[6] & 0x7f) << 21) | ((head[7] & 0x7f) << 14)
                        | ((head[8] & 0x7f) << 7) | (head[9] & 0x7f);
            if (tagSize <= 0 || tagSize > 64 * 1024 * 1024) return;
            var body = new byte[tagSize];
            int read = 0;
            while (read < tagSize)
            {
                int n = fs.Read(body, read, tagSize - read);
                if (n <= 0) break;
                read += n;
            }
            int pos = 0;
            if (hasExt)
            {
                if (major == 3 && read >= 4)
                    pos = 4 + ((body[0] << 24) | (body[1] << 16) | (body[2] << 8) | body[3]);
                else if (major == 4 && read >= 4)
                    pos = ((body[0] & 0x7f) << 21) | ((body[1] & 0x7f) << 14)
                        | ((body[2] & 0x7f) << 7) | (body[3] & 0x7f);
            }
            int idLen = major == 2 ? 3 : 4;
            int hdrLen = major == 2 ? 6 : 10;
            while (pos >= 0 && pos + hdrLen <= read)
            {
                if (body[pos] == 0) break;
                string id = Encoding.ASCII.GetString(body, pos, idLen);
                if (id.Length < idLen || !IsFrameId(id)) break;
                int fsize;
                if (major == 2) fsize = (body[pos + 3] << 16) | (body[pos + 4] << 8) | body[pos + 5];
                else if (major == 3) fsize = (body[pos + 4] << 24) | (body[pos + 5] << 16) | (body[pos + 6] << 8) | body[pos + 7];
                else fsize = ((body[pos + 4] & 0x7f) << 21) | ((body[pos + 5] & 0x7f) << 14)
                           | ((body[pos + 6] & 0x7f) << 7) | (body[pos + 7] & 0x7f);
                int dataStart = pos + hdrLen;
                if (fsize <= 0 || dataStart + fsize > read) break;
                string key = id.TrimEnd('\0');
                if (key == "TIT2" || key == "TT2") t.Title = ReadId3Text(body, dataStart, fsize);
                else if (key == "TPE1" || key == "TP1") t.Artist = ReadId3Text(body, dataStart, fsize);
                else if (key == "TALB" || key == "TAL") t.Album  = ReadId3Text(body, dataStart, fsize);
                else if (key == "TYER" || key == "TYE" || key == "TDRC")
                    t.Year = ParseYear(ReadId3Text(body, dataStart, fsize));
                else if (key == "TCON" || key == "TCO") t.Genre = CleanId3Text(ReadId3Text(body, dataStart, fsize));
                else if (key == "TPE2" || key == "TP2") t.AlbumArtist = CleanId3Text(ReadId3Text(body, dataStart, fsize));
                else if (key == "TCOM" || key == "TCM") t.Composer = CleanId3Text(ReadId3Text(body, dataStart, fsize));
                else if (key == "TRCK" || key == "TRK")
                {
                    ParseTrackDisc(ReadId3Text(body, dataStart, fsize), out int trk, out int disc);
                    if (trk > 0) t.TrackNumber = trk;
                    if (disc > 0) t.DiscNumber = disc;
                }
                else if (key == "TPOS" || key == "TPA")
                {
                    ParseTrackDisc(ReadId3Text(body, dataStart, fsize), out _, out int disc);
                    if (disc > 0) t.DiscNumber = disc;
                }
                else if (key == "APIC" || key == "PIC")
                    t.CoverBytes = ReadId3Picture(body, dataStart, fsize, major == 2);
                pos = dataStart + fsize;
            }
        }
        private static bool IsFrameId(string id)
        {
            foreach (char c in id) if (!char.IsLetterOrDigit(c)) return false;
            return true;
        }
        private static int ParseYear(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return 0;
            string s = text.Trim();
            for (int i = 0; i + 4 <= s.Length; i++)
            {
                if (!char.IsDigit(s[i]) || !char.IsDigit(s[i + 1])
                    || !char.IsDigit(s[i + 2]) || !char.IsDigit(s[i + 3])) continue;
                int y = (s[i] - '0') * 1000 + (s[i + 1] - '0') * 100 + (s[i + 2] - '0') * 10 + (s[i + 3] - '0');
                if (y >= 1900 && y <= 2999) return y;
            }
            return 0;
        }
        private static string CleanId3Text(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return string.Empty;
            return text.Trim().Trim('\0', ' ');
        }
        private static void ParseTrackDisc(string raw, out int track, out int disc)
        {
            track = 0;
            disc = 0;
            if (string.IsNullOrWhiteSpace(raw)) return;
            string s = raw.Trim();
            int slash = s.IndexOf('/');
            string trkPart = slash >= 0 ? s.Substring(0, slash) : s;
            string discPart = slash >= 0 ? s.Substring(slash + 1) : string.Empty;
            if (int.TryParse(trkPart.Trim(), out int trk) && trk > 0) track = trk;
            if (discPart.Length > 0 && int.TryParse(discPart.Trim(), out int d) && d > 0) disc = d;
        }
        private static string ReadId3Text(byte[] d, int off, int len)
        {
            if (len <= 1 || off < 0 || off + len > d.Length) return null;
            byte enc = d[off];
            int start = off + 1;
            int n = len - (start - off);
            if (n <= 0) return null;
            string s;
            switch (enc)
            {
                case 0:
                    s = DecodeId3Latin(d, start, n);
                    break;
                case 1:
                    {
                        Encoding e = Encoding.Unicode;
                        if (n >= 2 && d[start] == 0xFF && d[start + 1] == 0xFE) { start += 2; n -= 2; }
                        else if (n >= 2 && d[start] == 0xFE && d[start + 1] == 0xFF) { e = Encoding.BigEndianUnicode; start += 2; n -= 2; }
                        s = n > 0 ? e.GetString(d, start, n) : null;
                        break;
                    }
                case 2:
                    s = Encoding.BigEndianUnicode.GetString(d, start, n);
                    break;
                default:
                    s = Encoding.UTF8.GetString(d, start, n);
                    break;
            }
            if (s == null) return null;
            s = s.TrimEnd('\0', ' ');
            return string.IsNullOrWhiteSpace(s) ? null : s;
        }
        private static byte[] ReadId3Picture(byte[] d, int off, int len, bool isV22)
        {
            if (len <= 4 || off < 0 || off + len > d.Length) return null;
            byte enc = d[off];
            int p = off + 1, end = off + len;
            if (isV22) p += 3;
            else
            {
                while (p < end && d[p] != 0) p++;
                p++;
            }
            if (p >= end) return null;
            p++;
            if (enc == 1 || enc == 2)
            {
                while (p + 1 < end && !(d[p] == 0 && d[p + 1] == 0)) p += 2;
                p += 2;
            }
            else
            {
                while (p < end && d[p] != 0) p++;
                p++;
            }
            if (p >= end) return null;
            int size = end - p;
            if (size <= 0) return null;
            var buf = new byte[size];
            Buffer.BlockCopy(d, p, buf, 0, size);
            return buf;
        }
        private static void ReadFlacMeta(string path, TrackInfo t)
        {
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            var magic = new byte[4];
            if (fs.Read(magic, 0, 4) < 4) return;
            if (magic[0] != 'f' || magic[1] != 'L' || magic[2] != 'a' || magic[3] != 'C') return;
            var hdr = new byte[4];
            while (true)
            {
                if (fs.Read(hdr, 0, 4) < 4) break;
                bool last = (hdr[0] & 0x80) != 0;
                int type = hdr[0] & 0x7f;
                int size = (hdr[1] << 16) | (hdr[2] << 8) | hdr[3];
                if (size < 0 || size > 32 * 1024 * 1024) break;
                var body = new byte[size];
                int got = 0;
                while (got < size)
                {
                    int n = fs.Read(body, got, size - got);
                    if (n <= 0) break;
                    got += n;
                }
                if (got < size) break;
                if (type == 0) ParseFlacStreamInfo(body, t);
                else if (type == 4) ParseVorbisComment(body, t);
                else if (type == 6) ParseFlacPicture(body, t);
                if (last) break;
            }
        }
        private static void ParseFlacStreamInfo(byte[] d, TrackInfo t)
        {
            if (d == null || d.Length < 18) return;
            int sr = (d[10] << 12) | (d[11] << 4) | ((d[12] >> 4) & 0x0F);
            int ch = ((d[12] >> 1) & 0x07) + 1;
            int bps = (((d[12] & 0x01) << 4) | ((d[13] >> 4) & 0x0F)) + 1;
            if (sr > 0) t.SourceSampleRate = sr;
            if (ch > 0) t.SourceChannels = ch;
            if (bps > 0) t.SourceBitsPerSample = bps;
        }
        private static void ParseVorbisComment(byte[] d, TrackInfo t)
        {
            try
            {
                if (d.Length < 8) return;
                int p = 0;
                int vendorLen = BitConverter.ToInt32(d, p); p += 4;
                if (vendorLen < 0 || p + vendorLen > d.Length) return;
                p += vendorLen;
                if (p + 4 > d.Length) return;
                int count = BitConverter.ToInt32(d, p); p += 4;
                if (count < 0 || count > 100000) return;
                for (int i = 0; i < count && p + 4 <= d.Length; i++)
                {
                    int len = BitConverter.ToInt32(d, p); p += 4;
                    if (len < 0 || p + len > d.Length) return;
                    string entry = Encoding.UTF8.GetString(d, p, len);
                    p += len;
                    int eq = entry.IndexOf('=');
                    if (eq <= 0) continue;
                    string key = entry.Substring(0, eq).ToUpperInvariant();
                    string val = entry.Substring(eq + 1).Trim();
                    if (val.Length == 0) continue;
                    if (key == "TITLE"  && string.IsNullOrWhiteSpace(t.Title))  t.Title  = val;
                    else if (key == "ARTIST" && string.IsNullOrWhiteSpace(t.Artist)) t.Artist = val;
                    else if (key == "ALBUM"  && string.IsNullOrWhiteSpace(t.Album))  t.Album  = val;
                    else if (key == "DATE" || key == "YEAR") t.Year = ParseYear(val);
                    else if (key == "GENRE" && string.IsNullOrWhiteSpace(t.Genre)) t.Genre = val;
                    else if (key == "COMPOSER" && string.IsNullOrWhiteSpace(t.Composer)) t.Composer = val;
                    else if (key == "ALBUMARTIST" || key == "ALBUM ARTIST")
                    {
                        if (string.IsNullOrWhiteSpace(t.AlbumArtist)) t.AlbumArtist = val;
                    }
                    else if (key == "TRACKNUMBER")
                    {
                        ParseTrackDisc(val, out int trk, out _);
                        if (trk > 0) t.TrackNumber = trk;
                    }
                    else if (key == "DISCNUMBER")
                    {
                        ParseTrackDisc(val, out _, out int disc);
                        if (disc > 0) t.DiscNumber = disc;
                    }
                }
            }
            catch { }
        }
        private static void ParseFlacPicture(byte[] d, TrackInfo t)
        {
            try
            {
                if (d.Length < 32) return;
                int p = 0;
                int picType = (d[p] << 24) | (d[p + 1] << 16) | (d[p + 2] << 8) | d[p + 3]; p += 4;
                int mimeLen = (d[p] << 24) | (d[p + 1] << 16) | (d[p + 2] << 8) | d[p + 3]; p += 4;
                if (mimeLen < 0 || p + mimeLen > d.Length) return;
                p += mimeLen;
                if (p + 4 > d.Length) return;
                int descLen = (d[p] << 24) | (d[p + 1] << 16) | (d[p + 2] << 8) | d[p + 3]; p += 4;
                if (descLen < 0 || p + descLen > d.Length) return;
                p += descLen + 16;
                if (p + 4 > d.Length) return;
                int dataLen = (d[p] << 24) | (d[p + 1] << 16) | (d[p + 2] << 8) | d[p + 3]; p += 4;
                if (dataLen <= 0 || p + dataLen > d.Length) return;
                if (t.CoverBytes == null || picType == 3)
                {
                    var buf = new byte[dataLen];
                    Buffer.BlockCopy(d, p, buf, 0, dataLen);
                    t.CoverBytes = buf;
                }
            }
            catch { }
        }
        private static void ReadWavInfo(string path, TrackInfo t)
        {
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            var buf = new byte[12];
            if (fs.Read(buf, 0, 12) < 12) return;
            if (Encoding.ASCII.GetString(buf, 0, 4) != "RIFF") return;
            if (Encoding.ASCII.GetString(buf, 8, 4) != "WAVE") return;
            var chunk = new byte[8];
            while (fs.Position + 8 <= fs.Length)
            {
                if (fs.Read(chunk, 0, 8) < 8) break;
                string id = Encoding.ASCII.GetString(chunk, 0, 4);
                uint rawSize = BitConverter.ToUInt32(chunk, 4);
                if (rawSize > (uint)(fs.Length - fs.Position)) break;
                int size = (int)rawSize;
                long padded = (long)size + (size & 1);
                long chunkEnd = fs.Position + padded;
                if (chunkEnd > fs.Length) break;
                if (id == "fmt " && size >= 16)
                {
                    var fmtBuf = new byte[Math.Min(size, 40)];
                    int fmtGot = fs.Read(fmtBuf, 0, fmtBuf.Length);
                    if (fmtGot >= 16)
                    {
                        ushort wFormatTag = BitConverter.ToUInt16(fmtBuf, 0);
                        int ch = BitConverter.ToUInt16(fmtBuf, 2);
                        int sr = BitConverter.ToInt32(fmtBuf, 4);
                        int bps = BitConverter.ToUInt16(fmtBuf, 14);
                        if (wFormatTag == 0xFFFE && fmtGot >= 26)
                            bps = BitConverter.ToUInt16(fmtBuf, 24);
                        if (sr > 0) t.SourceSampleRate = sr;
                        if (ch > 0) t.SourceChannels = ch;
                        if (bps > 0) t.SourceBitsPerSample = bps;
                    }
                }
                else if (id == "LIST" && size > 4)
                {
                    int toRead = Math.Min(size, 1 << 20);
                    var list = new byte[toRead];
                    int got = fs.Read(list, 0, toRead);
                    if (got >= 12 && Encoding.ASCII.GetString(list, 0, 4) == "INFO")
                    {
                        int p = 4;
                        while (p + 8 <= got)
                        {
                            string sub = Encoding.ASCII.GetString(list, p, 4);
                            uint subRaw = BitConverter.ToUInt32(list, p + 4);
                            p += 8;
                            if (subRaw > (uint)(got - p)) break;
                            int subSize = (int)subRaw;
                            string val = DecodeId3Latin(list, p, subSize)?.TrimEnd('\0', ' ');
                            if (!string.IsNullOrWhiteSpace(val))
                            {
                                if (sub == "INAM") t.Title = val;
                                else if (sub == "IART") t.Artist = val;
                                else if (sub == "ICRD") t.Year = ParseYear(val);
                            }
                            p += subSize + (subSize & 1);
                        }
                    }
                }
                fs.Position = chunkEnd;
            }
        }
    }
}
