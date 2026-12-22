namespace KungFood.Domain.Imports;

/// <summary>Why a page's photo was not kept. It never fails the import; the sentence a person reads is made at the edge.</summary>
public enum ImportImageFailure
{
    /// <summary>The image address is not an absolute or relative http or https address (a <c>data:</c> address, say).</summary>
    NotAnAddress,

    /// <summary>The address, or one it redirects to, is private, loopback, link-local or otherwise not public.</summary>
    BlockedAddress,

    /// <summary>Only on imports from before robots.txt was ignored ([ADR 0162](../../../doc/decisions/0162-an-import-ignores-robots-txt.md)).</summary>
    NotAllowedByRobots,

    /// <summary>The photo is larger than the size limit, or has more pixels than may be decoded.</summary>
    TooLarge,

    /// <summary>The fetch did not finish within the time limit.</summary>
    TimedOut,

    /// <summary>The site could not be reached, or redirected too many times.</summary>
    Unreachable,

    /// <summary>The site answered with a status other than success.</summary>
    BadStatus,

    /// <summary>The answer is not a picture, or is damaged.</summary>
    NotAnImage,

    /// <summary>A picture, but in a format recipe photos do not take, or with a feature the decoder does not handle.</summary>
    Unsupported,

    /// <summary>The picture is shorter than <see cref="ImportImageRules.MinEdge"/> pixels on its longest edge: an icon or a tracker, not a photo.</summary>
    TooSmall,

    /// <summary>The copy could not be stored just now.</summary>
    Unavailable,

    /// <summary>The household is at its storage quota, so the photo was not copied.</summary>
    StorageFull,
}
