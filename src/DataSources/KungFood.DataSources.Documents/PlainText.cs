using System.Text;

namespace KungFood.DataSources.Documents;

internal static class PlainText
{
    // Postgres cannot keep a NUL in jsonb text, and no other control character belongs in a recipe.
    public static string Clean(string text)
    {
        var clean = new StringBuilder(text.Length);
        foreach (var c in text)
        {
            switch (c)
            {
                case '\r':
                    break;
                case '\n' or '\t':
                    clean.Append(c);
                    break;
                case ' ':
                    clean.Append(' ');
                    break;
                case 'ﬀ':
                    clean.Append("ff");
                    break;
                case 'ﬁ':
                    clean.Append("fi");
                    break;
                case 'ﬂ':
                    clean.Append("fl");
                    break;
                case 'ﬃ':
                    clean.Append("ffi");
                    break;
                case 'ﬄ':
                    clean.Append("ffl");
                    break;
                default:
                    if (!char.IsControl(c))
                        clean.Append(c);
                    break;
            }
        }

        return clean.ToString();
    }
}
