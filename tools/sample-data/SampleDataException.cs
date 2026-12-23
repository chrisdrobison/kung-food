namespace KungFood.SampleData;

/// <summary>A reason to stop the run, worded for the person who started it.</summary>
public sealed class SampleDataException(string message) : Exception(message);
