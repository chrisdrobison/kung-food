using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>Why a page was not fetched or read. Clients branch on this, never on the message.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ImportFailureCode
{
    /// <summary>The address, or one it redirects to, is private, loopback, link-local or otherwise not public, or not on the default port.</summary>
    BlockedAddress,

    /// <summary>The site's robots.txt disallowed the page. Trying again fetches it.</summary>
    NotAllowedByRobots,

    /// <summary>The page is larger than the size limit.</summary>
    TooLarge,

    /// <summary>The response is not a web page.</summary>
    NotAWebPage,

    /// <summary>The fetch did not finish in time.</summary>
    TimedOut,

    /// <summary>The site could not be reached, or redirected too many times.</summary>
    Unreachable,

    /// <summary>The site answered with a status other than success.</summary>
    BadStatus,

    /// <summary>The page was fetched but publishes no recipe in structured data that could be read. Its snapshot is kept.</summary>
    NothingReadable,

    /// <summary>The uploaded PDF has no text layer: it is a scan or a photo.</summary>
    NoTextLayer,

    /// <summary>The uploaded file is damaged or is not the kind of file it says.</summary>
    Unreadable,

    /// <summary>The uploaded file needs a password to open.</summary>
    PasswordProtected,

    /// <summary>The uploaded file has more pages or more text than can be imported.</summary>
    TooLong,

    /// <summary>The file is a scan or a photo and no AI model could read it.</summary>
    NeedsModel,

    /// <summary>A scanned PDF has more pages than can be read.</summary>
    TooManyPages,

    /// <summary>A Word file with no text holds more pictures than can be read.</summary>
    TooManyImages,

    /// <summary>The text holds more recipes than can be offered for a choice at once: 50 in a document, 500 in a Paprika file.</summary>
    TooManyRecipes,

    /// <summary>The household's own AI key could not be used, so the file was not read.</summary>
    ModelKeyNotUsable,
}
