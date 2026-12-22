using KungFood.Contracts;

namespace KungFood.Web.Imports;

/// <summary>Whether members may import from Google Drive, and the Picker's settings if so.</summary>
public sealed record DriveImportAvailability(DrivePickerSettings? Picker);
