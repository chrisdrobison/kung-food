namespace KungFood.DataSources.YtDlp;

/// <summary>How one run of the program ended, filled in as it goes so that a run that is stopped still says why.</summary>
internal sealed class YtDlpRun
{
    public int? ExitCode { get; set; }

    public string LastError { get; set; } = "";
}
