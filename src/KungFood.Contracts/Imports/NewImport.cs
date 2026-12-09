namespace KungFood.Contracts;

/// <summary>A web page or a recipe's text to import. Give exactly one of <c>url</c> and <c>text</c>.</summary>
/// <param name="Url">The page's address: an absolute <c>http</c> or <c>https</c> address with no user name or password, up to 2048 characters.</param>
/// <param name="Text">The recipe as pasted: not blank, up to 100,000 characters. Line endings are made <c>\n</c>; the text is otherwise kept as pasted.</param>
public sealed record NewImport(string? Url, string? Text = null);
