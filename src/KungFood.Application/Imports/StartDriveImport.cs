using System.Text;
using KungFood.Domain.Households;

namespace KungFood.Application.Imports;

/// <summary>Reads the Google Drive file <paramref name="FileId"/> with the member's <paramref name="AccessToken"/> and records an import of it, exactly as <see cref="StartFileImport"/> does for an uploaded file. The token is used for this read only.</summary>
public sealed record StartDriveImport(Caller Caller, string AccessToken, string FileId)
    : IHouseholdScoped
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("FileId = ").Append(FileId);
        return true;
    }
}
