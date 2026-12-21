namespace HubPessoal.Application.Schedule;

public static class RoutineNaming
{
    private const int MaxLength = 80;

    public static string NextName(string currentName, IEnumerable<string> existingNames)
    {
        var taken = new HashSet<string>(existingNames, StringComparer.OrdinalIgnoreCase);
        var name = currentName.Trim();

        if (EndsWithLetterWord(name))
        {
            var prefix = name[..^1];
            for (var letter = (char)(name[^1] + 1); letter <= 'Z'; letter++)
            {
                var candidate = prefix + letter;
                if (!taken.Contains(candidate))
                {
                    return candidate;
                }
            }
        }

        for (var number = 2; ; number++)
        {
            var suffix = $" {number}";
            var baseName = name.Length + suffix.Length > MaxLength ? name[..(MaxLength - suffix.Length)] : name;
            var candidate = baseName + suffix;
            if (!taken.Contains(candidate))
            {
                return candidate;
            }
        }
    }

    private static bool EndsWithLetterWord(string name) =>
        name.Length > 0
        && char.IsAsciiLetterUpper(name[^1])
        && (name.Length == 1 || name[^2] == ' ');
}
