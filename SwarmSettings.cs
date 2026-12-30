using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace BurstProfile;

/// <summary>Reads the profiles from Swarm's settings, a Qt INI file with serialized binary values.</summary>
internal static class SwarmSettings
{
    private static readonly string FilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ROCCAT", "SWARM", "setting", "2DE1");

    public static IReadOnlyList<Profile> LoadProfiles()
    {
        string[] lines = ReadLines();
        List<byte[]> names = ReadList(OpenValue(lines, "ProfileDatas"));
        List<byte[]> settings = ReadList(OpenValue(lines, "m_main_setting"));
        List<byte[]> buttons = ReadList(OpenValue(lines, "m_btn_setting"));

        Stream macroData = OpenValue(lines, "m_macro_info");
        int count = ReadInt32(macroData);
        if (count < 1 || names.Count != count || settings.Count != count || buttons.Count != count)
        {
            throw new InvalidDataException("The Swarm settings are incomplete.");
        }

        return [.. Enumerable.Range(0, count).Select(slot =>
            new Profile(slot, DecodeName(names[slot]), settings[slot], buttons[slot], ReadList(macroData)))];
    }

    private static string[] ReadLines()
    {
        if (!File.Exists(FilePath))
        {
            throw new FileNotFoundException($"Swarm settings not found: {FilePath}");
        }

        // Swarm may be running, so do not lock the file.
        using var file = new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(file, Encoding.ASCII);
        return reader.ReadToEnd().Split('\n');
    }

    /// <summary>A profile record starts with the name as zero-terminated UTF-16.</summary>
    private static string DecodeName(byte[] record) => Encoding.Unicode.GetString(record).Split('\0')[0];

    /// <summary>Finds <c>key=@ByteArray(...)</c> and decodes its content.</summary>
    private static MemoryStream OpenValue(string[] lines, string key)
    {
        string line = lines.FirstOrDefault(l => l.StartsWith(key + "=", StringComparison.Ordinal))
            ?? throw new InvalidDataException($"The Swarm settings contain no '{key}'.");
        int start = line.IndexOf('(') + 1;
        int end = line.LastIndexOf(')');
        return end >= start
            ? new MemoryStream(Unescape(line.Substring(start, end - start)))
            : throw new InvalidDataException($"The Swarm settings contain an invalid '{key}'.");
    }

    /// <summary>Reverts the escaping of QSettings: \xHH, \0 and C-style escapes.</summary>
    private static byte[] Unescape(string text)
    {
        var bytes = new List<byte>(text.Length);
        int i = 0;
        while (i < text.Length)
        {
            char c = text[i++];
            if (c != '\\' || i == text.Length)
            {
                bytes.Add((byte)c);
                continue;
            }

            c = text[i++];
            if (c == 'x')
            {
                int start = i;
                while (i < text.Length && Uri.IsHexDigit(text[i]))
                {
                    i++;
                }

                bytes.Add(byte.Parse(text.Substring(start, i - start), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                continue;
            }

            bytes.Add((byte)(c switch
            {
                '0' => '\0',
                'a' => '\a',
                'b' => '\b',
                'f' => '\f',
                'n' => '\n',
                'r' => '\r',
                't' => '\t',
                'v' => '\v',
                _ => c,
            }));
        }

        return [.. bytes];
    }

    /// <summary>Reads a serialized QList&lt;QByteArray&gt;: the count, then length and data of each item.</summary>
    private static List<byte[]> ReadList(Stream stream)
    {
        int count = ReadInt32(stream);
        var items = new List<byte[]>();
        for (int i = 0; i < count; i++)
        {
            items.Add(ReadBytes(stream, ReadInt32(stream)));
        }

        return items;
    }

    private static int ReadInt32(Stream stream)
    {
        byte[] b = ReadBytes(stream, 4);
        return (b[0] << 24) | (b[1] << 16) | (b[2] << 8) | b[3];
    }

    private static byte[] ReadBytes(Stream stream, int count)
    {
        if (count < 0 || count > stream.Length - stream.Position)
        {
            throw new InvalidDataException("The Swarm settings are truncated.");
        }

        byte[] buffer = new byte[count];
        _ = stream.Read(buffer, 0, count);
        return buffer;
    }
}
