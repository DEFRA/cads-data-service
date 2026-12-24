using System.Text;
using System.Text.RegularExpressions;

namespace Cads.Cds.BuildingBlocks.Core.Text;

public static class StringPatternMatcher
{
    private static readonly TimeSpan s_matchTimeout = TimeSpan.FromMilliseconds(500);

    public static Func<string, bool>? Create(string pattern, string? mode)
    {
        switch (mode)
        {
            case null or "" or "contains":
                return value => value.Contains(pattern, StringComparison.OrdinalIgnoreCase);
            case "glob":
                return ToPredicate(new Regex(GlobToRegexSource(pattern), RegexOptions.IgnoreCase, s_matchTimeout));
            case "regex":
                try
                {
                    return ToPredicate(new Regex(pattern, RegexOptions.IgnoreCase, s_matchTimeout));
                }
                catch (ArgumentException)
                {
                    return null;
                }
            default:
                return null;
        }
    }

    private static Func<string, bool> ToPredicate(Regex regex) =>
        value =>
        {
            try
            {
                return regex.IsMatch(value);
            }
            catch (RegexMatchTimeoutException)
            {
                return false;
            }
        };

    private static string GlobToRegexSource(string glob)
    {
        var source = new StringBuilder("^");

        foreach (var character in glob)
        {
            source.Append(character switch
            {
                '*' => ".*",
                '?' => ".",
                _ => Regex.Escape(character.ToString())
            });
        }

        return source.Append('$').ToString();
    }
}
