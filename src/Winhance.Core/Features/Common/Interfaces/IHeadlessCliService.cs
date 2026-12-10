namespace Winhance.Core.Features.Common.Interfaces;

public sealed record HeadlessAutounattendRequest(
    string OutputPath,
    string? ConfigPath = null,
    IReadOnlyList<string>? SystemScripts = null,
    IReadOnlyList<string>? UserScripts = null,
    IReadOnlyList<string>? SettingOverrides = null,
    int? TargetBuild = null,
    bool Validate = false,
    string? AutounattendConfigPath = null);

public interface IHeadlessCliService
{
    Task<int> GenerateAutounattendAsync(
        HeadlessAutounattendRequest request,
        TextWriter output,
        TextWriter error,
        CancellationToken ct = default);

    Task<int> ApplyConfigAsync(
        string configPath,
        TextWriter output,
        TextWriter error,
        CancellationToken ct = default);
}
