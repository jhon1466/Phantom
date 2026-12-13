using Phantom.Server.Data;
using Phantom.Server.Database;
using Phantom.Server.LobbyServer.Event.Mission;
using Phantom.Server.Utils;

namespace Phantom.Server.LobbyServer.TriggerController;

[GameRequest("/trigger/sync")]
public class TriggerSync : LobbyMessage
{
    // Keep the daily workaround separate from Alice Diary and real Arena activity.
    private const int RookieArenaDailyMissionId = 10018;
    private const Trigger RookieArenaDailyCredit = (Trigger)(-RookieArenaDailyMissionId);

    protected override async Task HandleAsync()
    {
        ReqSyncTrigger req = await ReadData<ReqSyncTrigger>();
        User user = GetUser();
        AliceDiaryProgress.Sync(user, GameContext);
        SyncRookieArenaDailyMission(user);

        // This request is responsible for fetching a log for
        // daily, weekly, challenge mission completion.
        // This endpoint also returns the entire "history" for the account when 
        // Seq = 0, which the client does when it is started for the first time, or when 
        // the "Clear Cache" option is invoked. 
        // When Seq = 0, the server limits the responses to 2000 items,
        // and HasRemainData is set to true.
        // TODO: Is it necessary to store the entire account history each time a stage
        // is cleared, why does the official server do this?

        ResSyncTrigger response = new();
        Logging.WriteLine($"[TriggerSync] User {user.ID} requested trigger sync from seq {req.Seq}", LogType.Debug);

        long maxId = GameContext.Triggers
            .Where(x => x.UserId == user.ID)
            .Select(x => (long?)x.Id)
            .Max() ?? 0;

        long effectiveSeq = req.Seq;
        bool needsUtcHistorySync = !user.SyncedUtcTriggerHistory;
        if (effectiveSeq > maxId || (needsUtcHistorySync && effectiveSeq > 0))
        {
            Logging.WriteLine($"[TriggerSync] Restarting from seq 0 for user {user.ID} (client seq {req.Seq}, max seq {maxId}, UTC history sync: {needsUtcHistorySync})", LogType.Info);
            response.Restart = true;
            effectiveSeq = 0;
        }

        // Look for triggers past that amount in ascending ID order
        TriggerModelNew[] newTriggers = [.. GameContext.Triggers
            .Where(x => x.Id > effectiveSeq && x.UserId == user.ID)
            .OrderBy(x => x.Id)];

        // Return triggers (paged up to 2000)
        int triggerCount = 0;
        foreach (TriggerModelNew item in newTriggers)
        {
            var trigger = item.ToNet();
            if (item.Type == AliceDiaryProgress.RookieArenaDiaryCredit)
            {
                if (!AliceDiaryProgress.AutoCompleteRookieArenaMissions)
                    continue;

                // The client uses the shared Arena counter to render diary progress.
                trigger.Trigger = (int)Trigger.RookieArenaPlayCount;
            }
            else if (item.Type == RookieArenaDailyCredit)
            {
                trigger.Trigger = (int)Trigger.RookieArenaPlayCount;
            }

            triggerCount++;
            response.Triggers.Add(trigger);

            if (triggerCount >= 2000)
            {
                response.HasRemainData = true;
                break;
            }
        }
        await WriteDataAsync(response);

        if (needsUtcHistorySync)
        {
            lock (user)
            {
                if (!user.SyncedUtcTriggerHistory)
                {
                    user.SyncedUtcTriggerHistory = true;
                    JsonDb.Save();
                }
            }
        }
    }

    private void SyncRookieArenaDailyMission(User user)
    {
        if (!GameData.Instance.TriggerTable.TryGetValue(RookieArenaDailyMissionId, out var mission) ||
            mission.HandlerType != HandlerType.MissionDaily ||
            mission.Trigger != Trigger.RookieArenaPlayCount ||
            mission.ConditionValue <= 0)
            return;

        int resetHour = JsonDb.Instance.ResetHourUtcTime;
        DateTime now = DateTime.UtcNow;
        DateTime dayStart = now.AddHours(-resetHour).Date.AddHours(resetHour);
        long dayStartTicks = TriggerModelNew.GetStoredTimestamp(dayStart);

        lock (user)
        {
            bool creditedToday = GameContext.Triggers.Any(trigger =>
                trigger.UserId == user.ID && trigger.Type == RookieArenaDailyCredit &&
                trigger.CreatedAt >= dayStartTicks);
            if (!creditedToday)
                user.AddTrigger(RookieArenaDailyCredit, mission.ConditionValue, mission.ConditionId);
        }
    }
}

