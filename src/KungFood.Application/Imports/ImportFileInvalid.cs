using FluentResults;

namespace KungFood.Application.Imports;

public sealed class ImportFileInvalid(ImportFileReason reason)
    : Error("the uploaded file is empty or is not a PDF or a Word .docx file")
{
    public ImportFileReason Reason { get; } = reason;
}
