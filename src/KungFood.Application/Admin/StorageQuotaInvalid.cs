using FluentResults;

namespace KungFood.Application.Admin;

public sealed class StorageQuotaInvalid()
    : Error("a storage quota is from 1 MB to 1,048,576 MB, in whole megabytes");
