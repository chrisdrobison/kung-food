namespace KungFood.Domain.Imports;

/// <summary>Why a page was not fetched or read. The sentence a person reads is made at the edge.</summary>
public enum ImportFailure
{
    /// <summary>The address, or one it redirects to, is private, loopback, link-local or otherwise not public.</summary>
    BlockedAddress,

    /// <summary>The site's robots.txt disallowed the page. Kept for old imports.</summary>
    NotAllowedByRobots,

    /// <summary>The page is larger than the size limit.</summary>
    TooLarge,

    /// <summary>The response is not HTML.</summary>
    NotAWebPage,

    /// <summary>The fetch did not finish within the time limit.</summary>
    TimedOut,

    /// <summary>The site could not be reached, or redirected too many times.</summary>
    Unreachable,

    /// <summary>The site answered with a status other than success.</summary>
    BadStatus,

    /// <summary>The page was fetched but its structured data holds no recipe the reader can use.</summary>
    NothingReadable,

    /// <summary>The uploaded PDF has no text layer: it is a scan or a photo.</summary>
    NoTextLayer,

    /// <summary>The uploaded file is damaged or is not the kind of file it says.</summary>
    Unreadable,

    /// <summary>The uploaded file needs a password to open.</summary>
    PasswordProtected,

    /// <summary>The uploaded file has more pages or more text than can be imported.</summary>
    TooLong,

    /// <summary>The file is a scan or a photo and no AI model could read it: none is set up, it is unavailable, this month's allowance is spent, or its answer was unusable.</summary>
    NeedsModel,

    /// <summary>A scanned PDF has more pages than a model is asked to read in one call.</summary>
    TooManyPages,

    /// <summary>A Word file with no text holds more pictures than a model is asked to read in one call.</summary>
    TooManyImages,

    /// <summary>The text holds more recipes than can be offered for a choice at once (<see cref="ImportRules.MaxFoundRecipes"/>).</summary>
    TooManyRecipes,

    /// <summary>The household's own model key could not be used to read a scan or a photo.</summary>
    ModelKeyNotUsable,
}
