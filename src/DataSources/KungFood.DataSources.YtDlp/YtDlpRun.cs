namespace KungFood.DataSources.YtDlp;

/// <summary>Records how one run of the program ended. It is filled in during the run, so a run that is stopped still has its last error.</summary>
internal sealed class YtDlpRun
{
    public int? ExitCode { get; set; }

    public string LastError { get; set; } = "";
}
