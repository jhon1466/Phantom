using Phantom.Server.Models;
using Phantom.Server.Services;

namespace Phantom.Server.LobbyServer.Guild;

[GameRequest("/guild/create")]
public class CreateGuild : LobbyMessage
{
    protected override async Task HandleAsync()
    {
        var request = await ReadData<ReqCreateGuild>();
        var player = GetUser();
        var result = GuildService.Create(player.ID, request.Name, GuildAdmission.Open, request.Emblem, request.Locale);

        var response = new ResCreateGuild();
        if (result.Value is { } created)
        {
            var founder = created.Members.Single();
            response.Guild = new NetGuildData
            {
                Gsn = created.Number,
                Name = created.Guild.Name,
                Emblem = created.Emblem,
                Locale = created.Locale,
                JoinType = (int)created.Guild.Admission,
                Grade = 1
            };
            response.Members.Add(new NetGuildMemberData
            {
                Usn = checked((long)player.ID),
                Type = (int)founder.Role,
                JoinedAt = founder.JoinedAt.UtcTicks,
                Nickname = player.Nickname ?? "",
                Lv = player.userPointData.UserLevel,
                Server = 1001,
                Icon = player.ProfileIconId,
                IconPrism = player.ProfileIconIsPrism,
                Frame = player.ProfileFrame,
                LastActionAt = player.LastLogin.Ticks
            });
        }
        else
        {
            response.Result = result.Error switch
            {
                "name_taken" => CreateGuildResult.ExistName,
                "already_in_guild" => CreateGuildResult.AlreadyJoin,
                _ => CreateGuildResult.Inappropriate
            };
        }

        await WriteDataAsync(response);
    }
}
