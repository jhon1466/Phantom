namespace Phantom.Server.LobbyServer.Event.Minigame.MPD;

[GameRequest("/event/minigame/mpd/finish")]
public class FinishMpd : LobbyMessage
{
    protected override async Task HandleAsync()
    {
        var req = await ReadData<ReqFinishMpd>();
        var response = MpdService.Finish(GetUser(), req);
        await WriteDataAsync(response);
    }
}
