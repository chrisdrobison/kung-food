using FluentResults;

namespace KungFood.Application.Imports;

public sealed class ImportSourceAmbiguous() : Error("give a web address or pasted text, not both");
