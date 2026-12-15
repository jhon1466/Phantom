using Phantom.Server.Database;
using Phantom.Server.Models;

namespace Phantom.Server.Services;

internal static partial class GuildService
{
    private static readonly TimeSpan MailCooldown = TimeSpan.FromHours(24);

    public static GuildResult<DateTime> SendMail(long number, ulong actor, string title, string content)
    {
        if (string.IsNullOrWhiteSpace(title) || !ValidText(title, 8))
            return Fail<DateTime>(400, "invalid_title");
        if (string.IsNullOrWhiteSpace(content) || !ValidText(content, 30))
            return Fail<DateTime>(400, "invalid_content");

        var pending = new List<(User User, NetUserMailData Mail)>();
        return Change<DateTime>((db, guilds) =>
        {
            var guild = ByNumber(guilds, number);
            if (ManagementError(guild, actor) is { } error)
                return Fail<DateTime>(403, error);
            var member = guild!.Members[actor];
            string senderName = db.Users.Find(actor)?.Nickname ?? "";
            var now = DateTime.UtcNow;
            if (member.MailSentAt is { } previous && now - previous < MailCooldown)
                return new(409, previous, "cooldown");

            foreach (var userId in guild.Members.Keys)
            {
                var recipient = JsonDb.GetUser(userId);
                if (recipient is null)
                    continue;

                int mailId;
                do
                {
                    mailId = User.GenerateMsn();
                } while (recipient.MailDatas.ContainsKey(mailId));

                pending.Add((recipient, new()
                {
                    Msn = mailId,
                    Sender = 99,
                    Nickname = senderName,
                    Title = new() { IsPlain = true, Str = title },
                    Text = new() { IsPlain = true, Str = content },
                    CreatedAt = now.Ticks,
                    State = 1,
                    Type = member.Role == GuildRole.Leader ? 8 : 9,
                    Period = 30
                }));
            }

            guild.Members[actor] = member with { MailSentAt = now };
            return Ok(now);
        }, db =>
        {
            var added = new List<(User User, long MailId, BadgeModel? Badge, long PreviousBadgeSeq)>();
            try
            {
                foreach (var (recipient, mail) in pending)
                {
                    recipient.MailDatas.Add(mail.Msn, mail);
                    var previousSeq = recipient.LastBadgeSeq;
                    var badge = recipient.AddBadge(BadgeContents.Mailbox, mail.Msn.ToString());
                    added.Add((recipient, mail.Msn, badge, previousSeq));
                }
                JsonDb.SaveGuildState(db);
            }
            catch
            {
                foreach (var (recipient, mailId, badge, previousSeq) in added)
                {
                    recipient.MailDatas.Remove(mailId);
                    if (badge is not null)
                        recipient.Badges.Remove(badge);
                    recipient.LastBadgeSeq = previousSeq;
                }
                throw;
            }
        });
    }
}
