namespace KungFood.DataSources.PageFetcher;

/// <summary>The rules of a robots.txt that apply to one crawler: the group naming its product token, else the <c>*</c> group.</summary>
internal sealed class RobotsRules
{
    private readonly List<(bool Allow, string Pattern)> _rules;

    private RobotsRules(List<(bool Allow, string Pattern)> rules) => _rules = rules;

    public static RobotsRules Parse(string text, string productToken)
    {
        var groups = new List<(List<string> Agents, List<(bool Allow, string Pattern)> Rules)>();
        var collectingAgents = false;

        foreach (var raw in text.Split('\n'))
        {
            var line = raw.Split('#')[0].Trim();
            var colon = line.IndexOf(':');
            if (colon <= 0)
                continue;

            var field = line[..colon].Trim();
            var value = line[(colon + 1)..].Trim();
            if (field.Equals("user-agent", StringComparison.OrdinalIgnoreCase))
            {
                if (!collectingAgents)
                    groups.Add(([], []));
                groups[^1].Agents.Add(value);
                collectingAgents = true;
            }
            else if (groups.Count > 0 && IsRule(field))
            {
                collectingAgents = false;
                if (value.Length > 0)
                    groups[^1]
                        .Rules.Add(
                            (field.Equals("allow", StringComparison.OrdinalIgnoreCase), value)
                        );
            }
        }

        var named = groups.Where(g =>
            g.Agents.Any(a => a.Equals(productToken, StringComparison.OrdinalIgnoreCase))
        );
        var chosen = named.Any() ? named : groups.Where(g => g.Agents.Contains("*"));
        return new RobotsRules([.. chosen.SelectMany(g => g.Rules)]);
    }

    /// <summary>Whether the path and query may be fetched: the longest matching rule wins, and allow wins a tie.</summary>
    public bool Allows(string pathAndQuery)
    {
        var verdict = true;
        var length = -1;
        foreach (var (allow, pattern) in _rules)
        {
            if (!Matches(pattern, pathAndQuery) || pattern.Length < length)
                continue;
            if (pattern.Length > length || allow)
                verdict = allow;
            length = pattern.Length;
        }

        return verdict;
    }

    private static bool IsRule(string field) =>
        field.Equals("allow", StringComparison.OrdinalIgnoreCase)
        || field.Equals("disallow", StringComparison.OrdinalIgnoreCase);

    // A rule matches the start of the path; * stands for any run of characters and a final $ ends the match.
    private static bool Matches(string pattern, string text)
    {
        if (pattern.EndsWith('$'))
            pattern = pattern[..^1];
        else
            pattern += "*";

        int p = 0,
            s = 0,
            star = -1,
            mark = 0;
        while (s < text.Length)
        {
            if (p < pattern.Length && pattern[p] == '*')
            {
                star = p++;
                mark = s;
            }
            else if (p < pattern.Length && pattern[p] == text[s])
            {
                p++;
                s++;
            }
            else if (star >= 0)
            {
                p = star + 1;
                s = ++mark;
            }
            else
                return false;
        }

        while (p < pattern.Length && pattern[p] == '*')
            p++;
        return p == pattern.Length;
    }
}
