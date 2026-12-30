using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;

namespace BurstProfile;

internal static class Program
{
    private const string Usage = """
        Switches the active profile of a ROCCAT Burst Pro mouse.

        burstprofile              List all profiles (* = active)
        burstprofile <slot>       Switch to a slot, e.g. 2
        burstprofile <name>       Switch to a profile by name
        burstprofile next | prev  Switch to the next or previous slot
        burstprofile get          Print the active profile
        """;

    private static int Main(string[] args)
    {
        try
        {
            Run(string.Join(" ", args).Trim());
            return 0;
        }
        catch (Exception e) when (e is ArgumentException or InvalidDataException or InvalidOperationException
                                    or IOException or UnauthorizedAccessException or Win32Exception)
        {
            Console.Error.WriteLine($"Error: {e.Message}");
            return 1;
        }
    }

    private static void Run(string command)
    {
        string keyword = command.ToUpperInvariant();
        if (keyword is "HELP" or "--HELP" or "-H" or "/?")
        {
            Console.WriteLine(Usage);
            return;
        }

        IReadOnlyList<Profile> profiles = SwarmSettings.LoadProfiles();
        using var mouse = Mouse.Open();
        int active = mouse.ReadActiveSlot(profiles.Count);

        switch (keyword)
        {
            case "" or "LIST":
                foreach (Profile profile in profiles)
                {
                    Console.WriteLine($"{(profile.Slot == active ? '*' : ' ')} {profile}");
                }

                break;
            case "GET":
                Console.WriteLine(profiles[active]);
                break;
            case "NEXT":
                Switch(mouse, active, profiles[(active + 1) % profiles.Count]);
                break;
            case "PREV":
                Switch(mouse, active, profiles[(active + profiles.Count - 1) % profiles.Count]);
                break;
            default:
                Switch(mouse, active, Find(profiles, command));
                break;
        }
    }

    private static void Switch(Mouse mouse, int active, Profile target)
    {
        if (target.Slot != active)
        {
            mouse.Apply(target);
        }

        Console.WriteLine(target);
    }

    private static Profile Find(IReadOnlyList<Profile> profiles, string text)
    {
        if (int.TryParse(text, out int number))
        {
            return number >= 1 && number <= profiles.Count
                ? profiles[number - 1]
                : throw new ArgumentException($"Slot must be between 1 and {profiles.Count}.");
        }

        Profile[] matches = [.. profiles.Where(p => p.Name.Equals(text, StringComparison.OrdinalIgnoreCase))];
        return matches.Length switch
        {
            1 => matches[0],
            0 => throw new ArgumentException($"There is no profile named '{text}'."),
            _ => throw new ArgumentException($"Several profiles are named '{text}', use the slot number instead."),
        };
    }
}
