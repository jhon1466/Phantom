using Phantom.Server.Database;
using Phantom.Server.Utils;

namespace Phantom.Server.LobbyServer.Soloraid;

[GameRequest("/soloraid/trial/setdamage")]
public class SetDamageTrial : LobbyMessage
{
    protected override async Task HandleAsync()
    {

        var req = await ReadData<ReqSetSoloRaidTrialDamage>();
        User user = GetUser();

        ResSetSoloRaidTrialDamage response = new();

        lock (user)
        {
            try
            {
                SoloRaidHelper.SetDamageTrial(user, ref response, req);
            }
            catch (Exception ex)
            {
                response.PeriodResult = SoloRaidPeriodResult.Failure;
                Logging.WriteLine($"SetDamageTrial Error: {ex.Message}", LogType.Error);
            }

            JsonDb.Save();
        }

        await WriteDataAsync(response);
    }
}