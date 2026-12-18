namespace KungFood.DataSources.GoogleDrive;

/// <summary>Importing files from Google Drive. Leave <c>ApiKey</c> and <c>AppId</c> out and the site offers no Drive source.</summary>
public sealed class GoogleDriveOptions
{
    public const string Section = "GoogleDrive";

    public const string DefaultApiBase = "https://www.googleapis.com";

    /// <summary>The Picker's developer key, created in the same Google Cloud project as the sign-in client and restricted there by HTTP referrer and to the Picker API. It is public: the browser sends it to Google. Set together with <c>AppId</c>, or not at all.</summary>
    public string? ApiKey { get; init; }

    /// <summary>The Google Cloud project number. The Picker needs it so the files a member picks are granted to this app under the <c>drive.file</c> scope. Set together with <c>ApiKey</c>, or not at all.</summary>
    public string? AppId { get; init; }

    /// <summary>Where Drive's API is. Only for pointing the server at a stand-in; leave it out to use Google. It must be https, except an http address on a loopback host.</summary>
    public string ApiBase { get; init; } = DefaultApiBase;
}
