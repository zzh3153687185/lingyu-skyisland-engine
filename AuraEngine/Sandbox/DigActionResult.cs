using System.Diagnostics.CodeAnalysis;

namespace AuraEngine.Sandbox;

public readonly struct DigActionResult
{
    public bool Success { get; init; }
    public float Intensity { get; init; }
    public float DelayFr { get; init; }
    public string? ErrorInfo { get; init; }
}