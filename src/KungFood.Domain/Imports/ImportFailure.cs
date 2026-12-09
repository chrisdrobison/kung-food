namespace KungFood.Domain.Imports;

/// <summary>Why a page was not fetched or read. The sentence a person reads is made at the edge.</summary>
public enum ImportFailure
{
    /// <summary>The address, or one it redirects to, is private, loopback, link-local or otherwise not public.</summary>
    BlockedAddress,

    /// <summary>The site's robots.txt disallows the path for this fetcher.</summary>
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
}
