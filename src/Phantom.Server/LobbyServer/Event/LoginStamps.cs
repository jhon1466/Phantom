using Phantom.Server.Data;
using Phantom.Server.Database;
using Phantom.Server.Utils;

namespace Phantom.Server.LobbyServer.Event;

internal static class LoginStamps
{
    internal static IGrouping<int, LoginEventRecord>[] GetDays(int eventId) =>
        GameData.Instance.LoginEventTable.Values
            .Where(entry => entry.EventId == eventId && entry.Day > 0)
            .GroupBy(entry => entry.Day)
            .OrderBy(day => day.Key)
            .ToArray();

    // Call while holding the user lock. Days stores claims, while LastDay and LastDate store attendance.
    internal static (LoginEventData State, bool Changed) UpdateAttendance(
        User user, int eventId, IGrouping<int, LoginEventRecord>[] stamps, DateTime now)
    {
        if (!user.LoginEventInfo.TryGetValue(eventId, out var state))
        {
            state = new LoginEventData();
            user.LoginEventInfo.Add(eventId, state);
        }

        bool hasAttendance = state.LastDate > 0;
        // Old saves could contain the last table day from a read alone. Preserve only
        // progress backed by a recorded claim when there is no saved attendance.
        int previousDay = hasAttendance ? state.LastDay : stamps
            .Where(day => state.Days.Contains(day.Key))
            .Select(day => day.Key)
            .LastOrDefault();

        int nextDay = previousDay;
        bool newResetDay = !hasAttendance ||
            User.GetDailyMissionDay(new DateTime(state.LastDate, DateTimeKind.Utc)) < User.GetDailyMissionDay(now);

        if (newResetDay && (hasAttendance || previousDay == 0))
            nextDay = stamps.FirstOrDefault(day => day.Key > previousDay)?.Key ?? previousDay;

        if (!newResetDay && nextDay == state.LastDay)
            return (state, false);

        state.LastDay = nextDay;
        state.LastDate = now.Ticks;
        return (state, true);
    }

    internal static int GetAvailableDay(User user, LoginEventData state, IGrouping<int, LoginEventRecord>[] stamps) =>
        user.CompleteLoginStampAttendance ? stamps[^1].Key : state.LastDay;

    internal static NetRewardData Claim(User user, int eventId, int? requestedDay = null)
    {
        var stamps = GetDays(eventId);
        if (stamps.Length == 0)
            return new NetRewardData();

        lock (user)
        {
            var (state, changed) = UpdateAttendance(user, eventId, stamps, DateTime.UtcNow);
            int availableDay = GetAvailableDay(user, state, stamps);
            var claimable = stamps
                .Where(day => day.Key <= availableDay && !state.Days.Contains(day.Key))
                .Where(day => requestedDay == null || day.Key == requestedDay)
                .ToArray();

            var reward = new NetRewardData();
            if (claimable.Length > 0)
            {
                // Resolve every reward before applying any inventory changes.
                var records = claimable.SelectMany(day => day)
                    .Select(entry => GameData.Instance.GetRewardTableEntry(entry.RewardId)
                        ?? throw new InvalidOperationException($"Unknown login reward {entry.RewardId}"))
                    .ToArray();

                reward = RewardUtils.RegisterRewardsForUser(user, new RewardRecord
                {
                    UserExp = records.Sum(record => record.UserExp),
                    Rewards = records.SelectMany(record => record.Rewards ?? []).ToArray()
                });

                state.Days.AddRange(claimable.Select(day => day.Key));
                state.LastDay = Math.Max(state.LastDay, claimable[^1].Key);
                changed = true;
            }

            if (changed)
                JsonDb.Save();

            return reward;
        }
    }
}
