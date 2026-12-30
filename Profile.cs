using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace BurstProfile;

/// <summary>One profile slot as stored by Swarm, including the raw reports the mouse expects.</summary>
/// <remarks>
/// Report layouts, each ending in a 16-bit little-endian sum of all preceding bytes:
/// <code>
/// 06 3F [slot] ...              DPI, lighting, etc.       (63 bytes)
/// 07 45 [slot] ...              16 buttons, 4 bytes each  (69 bytes)
/// 08 13 04 [slot] [button] ...  macro of a single button  (1043 bytes)
/// </code>
/// </remarks>
internal sealed class Profile(int slot, string name, byte[] settings, byte[] buttons, IReadOnlyList<byte[]> macros)
{
    private const int ButtonCount = 16;
    private const int FirstButtonType = 6;
    private const int ButtonSize = 4;
    private const byte MacroButton = 7;

    /// <summary>Gets the zero-based slot.</summary>
    public int Slot { get; } = slot;

    public string Name { get; } = name;

    public override string ToString() => $"{Slot + 1} {Name}".TrimEnd();

    /// <summary>Validated settings and button reports, in the order they have to be written.</summary>
    public IReadOnlyList<byte[]> GetReports() =>
    [
        Prepare(settings, 63, 0x06, 63, (byte)Slot),
        Prepare(buttons, 69, 0x07, 69, (byte)Slot),
    ];

    /// <summary>Validated macro reports, one for each button that triggers a macro.</summary>
    public IEnumerable<byte[]> GetMacroReports()
    {
        for (int button = 0; button < ButtonCount; button++)
        {
            if (buttons[FirstButtonType + (button * ButtonSize)] == MacroButton)
            {
                yield return Prepare(macros[button], 1043, 0x08, 0x13, 0x04, (byte)Slot);
            }
        }
    }

    // Swarm does not always store a correct checksum, so it is recalculated.
    private static byte[] Prepare(byte[] stored, int size, params byte[] header)
    {
        if (stored.Length != size || !stored.Take(header.Length).SequenceEqual(header))
        {
            throw new InvalidDataException("The Swarm settings have an unexpected format.");
        }

        byte[] report = (byte[])stored.Clone();
        int sum = 0;
        for (int i = 0; i < size - 2; i++)
        {
            sum += report[i];
        }

        report[size - 2] = (byte)sum;
        report[size - 1] = (byte)(sum >> 8);
        return report;
    }
}
