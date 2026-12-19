using System.Diagnostics.CodeAnalysis;

namespace KungFood.Domain.Imports;

/// <summary>Either the file read from Google Drive or the reason it was not.</summary>
public sealed record DriveFileOutcome
{
    private DriveFileOutcome(DriveFile? file, DriveFailure? failure)
    {
        File = file;
        Failure = failure;
    }

    public DriveFile? File { get; }

    public DriveFailure? Failure { get; }

    [MemberNotNullWhen(true, nameof(Failure))]
    [MemberNotNullWhen(false, nameof(File))]
    public bool IsFailed => Failure is not null;

    public static DriveFileOutcome Read(DriveFile file) => new(file, null);

    public static DriveFileOutcome Failed(DriveFailure failure) => new(null, failure);
}
