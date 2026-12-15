namespace Phantom.Server.Models;

public enum GuildAdmission { Open, Approval, Closed }
public enum GuildRole { Member, Officer, Leader }

public sealed record GuildSummary(Guid Id, string Name, GuildAdmission Admission, int MemberCount);
public sealed record GuildMember(ulong UserId, GuildRole Role, DateTimeOffset JoinedAt);
public sealed record GuildApplication(ulong UserId, DateTimeOffset RequestedAt);
public sealed record GuildDetails(GuildSummary Guild, GuildMember[] Members, GuildApplication[] Applications);

internal sealed class GuildRecord
{
    public Guid Id { get; init; }
    public string Name { get; init; } = "";
    public GuildAdmission Admission { get; set; }
    public Dictionary<ulong, GuildMember> Members { get; init; } = [];
    public Dictionary<ulong, GuildApplication> Applications { get; init; } = [];

    public GuildSummary Summary() => new(Id, Name, Admission, Members.Count);

    public GuildDetails Details(bool includeApplications) =>
        new(Summary(), Members.Values.OrderByDescending(member => member.Role)
            .ThenBy(member => member.JoinedAt).ToArray(),
            includeApplications ? Applications.Values.OrderBy(request => request.RequestedAt).ToArray() : []);
}

internal sealed record GuildResult<T>(int Status, T? Value = default, string? Error = null);
