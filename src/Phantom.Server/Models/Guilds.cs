using System.Buffers.Binary;

namespace Phantom.Server.Models;

public enum GuildAdmission { Open, Approval, Closed }
public enum GuildRole { Member, Officer, Leader }

public sealed record GuildSummary(Guid Id, string Name, GuildAdmission Admission, int MemberCount);
public sealed record GuildMember(ulong UserId, GuildRole Role, DateTimeOffset JoinedAt, DateTime? MailSentAt = null);
public sealed record GuildApplication(ulong UserId, DateTimeOffset RequestedAt);
public sealed record GuildDetails(GuildSummary Guild, GuildMember[] Members, GuildApplication[] Applications,
    long Number, int Emblem, string Locale, string Notice, string Description, int JoinLevel);

internal sealed record GuildChatMessage(string Id, ulong Sender, string Text, long CreatedAt, bool Deleted = false);
internal sealed record GuildLogEntry(long Sequence, string Key, string Player, long CreatedAt);

internal sealed class GuildRecord
{
    public Guid Id { get; init; }
    public string Name { get; set; } = "";
    public int Emblem { get; set; }
    public string Locale { get; set; } = "";
    public string Notice { get; set; } = "";
    public string Description { get; set; } = "";
    public int JoinLevel { get; set; }
    public List<GuildChatMessage> Chat { get; init; } = [];
    public List<GuildLogEntry> Logs { get; init; } = [];
    public GuildAdmission Admission { get; set; }
    public Dictionary<ulong, GuildMember> Members { get; init; } = [];
    public Dictionary<ulong, GuildApplication> Applications { get; init; } = [];

    public GuildSummary Summary() => new(Id, Name, Admission, Members.Count);

    public static long GetNumber(Guid id) => BinaryPrimitives.ReadInt64LittleEndian(id.ToByteArray()) & long.MaxValue;

    public GuildDetails Details(bool includeApplications) =>
        new(Summary(), Members.Values.OrderByDescending(member => member.Role)
            .ThenBy(member => member.JoinedAt).ToArray(),
            includeApplications ? Applications.Values.OrderBy(request => request.RequestedAt).ToArray() : [],
            GetNumber(Id), Emblem, Locale, Notice, Description, JoinLevel);
}

internal sealed record GuildResult<T>(int Status, T? Value = default, string? Error = null);
