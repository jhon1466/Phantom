namespace Phantom.Server.LobbyServer.Guild;

[GameRequest("/guild/unionraid/get")]
public class GetUnionRaidStatus : LobbyMessage
{
    protected override async Task HandleAsync()
    {
        await ReadData<ReqGetUnionRaidData>();
        GetUser();

        // The lobby loads this status for guild members even when no raid is available.
        await WriteDataAsync(new ResGetUnionRaidData
        {
            Data = new NetUnionRaidData
            {
                UnionRaidState = UnionRaidState.Disable,
                PeriodData = new(),
                UnionRaidJoinData = new(),
                // Select the damage result explicitly. An unset result is invalid
                // even when the raid is disabled and no damage was recorded.
                CurrentStatus = new() { LastBossTotalDamage = 0 },
                UnionRaidRanking = new()
            },
            BanPeriod = new()
        });
    }
}
